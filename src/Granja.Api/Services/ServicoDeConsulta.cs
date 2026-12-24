using Granja.Api.Banco;
using Granja.Api.Models;
using Granja.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Granja.Api.Services;

/// <summary>Responde tudo o que se pergunta sobre a granja. O painel e o copiloto usam a mesma classe.</summary>
public sealed class ServicoDeConsulta(GranjaContexto banco, IInteligencia inteligencia) : IConsultaGranja
{
    public const int DiasNoMinimo = 7;
    public const int DiasNoMaximo = 180;

    private const int DiasDaLinha = 14;

    /// <summary>A produção de 3 dias do primeiro dia mostrado também precisa dos 2 dias antes dele.</summary>
    private const int DiasAntes = 2;

    /// <summary>A rede olha 28 dias. Os outros servem para saber o normal deste galinheiro.</summary>
    private const int DiasDoHistorico = 60;

    public async Task<ResumoGranja> ResumoAsync(CancellationToken ct = default)
    {
        var hoje = await HojeAsync(ct);
        var desde = hoje.AddDays(1 - DiasDaLinha - DiasAntes);
        var galinheiros = await banco.Galinheiros.AsNoTracking().OrderBy(g => g.Ordem).ToListAsync(ct);
        var porGalinheiro = (await banco.Lancamentos.AsNoTracking()
            .Where(l => l.Dia >= desde && l.Dia <= hoje).OrderBy(l => l.Dia).ToListAsync(ct)).ToLookup(l => l.Galinheiro);
        var comAlerta = (await banco.Alertas.Where(a => a.FechadoEm == null).Select(a => a.Galinheiro).ToListAsync(ct)).ToHashSet();

        var deHoje = porGalinheiro.SelectMany(g => g).Where(l => l.Dia == hoje).ToList();
        var semanaAnterior = porGalinheiro.SelectMany(g => g).Where(l => l.Dia < hoje && l.Dia >= hoje.AddDays(-7));
        var ovos = deHoje.Sum(l => l.Ovos ?? 0);

        return new(
            hoje,
            Aves: deHoje.Sum(l => l.AvesVivas),
            Ovos: ovos,
            Caixas: (double)ovos / Contas.OvosPorCaixa,
            Producao: ProducaoDeTodos(deHoje),
            ProducaoSemanaAnterior: ProducaoDeTodos(semanaAnterior),
            Mortas: deHoje.Sum(l => l.Mortas ?? 0),
            RacaoKg: deHoje.Sum(l => l.RacaoKg ?? 0),
            GalinheirosComRegistro: deHoje.Count(TemRegistro),
            GalinheirosTotal: galinheiros.Count,
            AlertasAbertos: comAlerta.Count,
            Galinheiros: [.. galinheiros.Select(g => NaLista(g, [.. porGalinheiro[g.Codigo]], comAlerta.Contains(g.Codigo)))]);
    }

    public async Task<DetalheGalinheiro?> GalinheiroAsync(string codigo, int dias, CancellationToken ct = default)
    {
        if (await AcharAsync(codigo, ct) is not { } g) return null;
        dias = Math.Clamp(dias, DiasNoMinimo, DiasNoMaximo);

        // A linha de 14 dias sai da mesma busca, por isso ela nunca traz menos do que isso.
        var linhas = await UltimosAsync(g, Math.Max(dias, DiasDaLinha) + DiasAntes, ct);
        var temAlerta = await banco.Alertas.AnyAsync(a => a.Galinheiro == g.Codigo && a.FechadoEm == null, ct);
        var vistas = Vistas(linhas);
        return new(NaLista(g, linhas, temAlerta), [.. vistas.TakeLast(dias)]);
    }

    public async Task<Diagnostico?> DiagnosticoAsync(string codigo, CancellationToken ct = default) =>
        await HistoricoAsync(codigo, ct) is { } h ? inteligencia.Diagnosticar(h) : null;

    public async Task<Previsao?> PrevisaoAsync(string codigo, CancellationToken ct = default) =>
        await HistoricoAsync(codigo, ct) is { } h ? inteligencia.Prever(h) : null;

    public async Task<IReadOnlyList<AlertaVista>> AlertasAsync(bool soAbertos, CancellationToken ct = default) =>
        [.. (await banco.Alertas.AsNoTracking().Where(a => !soAbertos || a.FechadoEm == null)
            .OrderByDescending(a => a.AbertoEm).ThenByDescending(a => a.Id).ToListAsync(ct)).Select(Vista)];

    public async Task<IReadOnlyList<ChamadoVista>> ChamadosAsync(Causa? causa, bool soAbertos, CancellationToken ct = default) =>
        [.. (await banco.Chamados.AsNoTracking()
            .Where(c => (causa == null || c.Causa == causa) && (!soAbertos || c.ResolvidoEm == null))
            .OrderByDescending(c => c.Id).ToListAsync(ct)).Select(Vista)];

    public static AlertaVista Vista(Alerta a) => new(
        a.Id, a.Galinheiro, a.AbertoEm, a.FechadoEm, a.Risco, a.Causa, a.Texto,
        a.Confirmado is { } confirmado && a.RetornoEm is { } quando
            ? new(confirmado, a.CausaReal, a.Observacao, a.RetornoDe ?? "", quando) : null);

    public static ChamadoVista Vista(Chamado c) => new(
        c.Id, c.Galinheiro, c.Causa, c.Titulo, c.Texto, c.Urgencia, c.AbertoEm, c.AbertoPor, c.ResolvidoEm, c.Solucao);

    private async Task<DateOnly> HojeAsync(CancellationToken ct) =>
        (await banco.Simulacao.AsNoTracking().SingleAsync(ct)).Hoje;

    private async Task<Galinheiro?> AcharAsync(string codigo, CancellationToken ct)
    {
        var arrumado = CodigoDeGalinheiro.Arrumar(codigo);
        return await banco.Galinheiros.AsNoTracking().SingleOrDefaultAsync(g => g.Codigo == arrumado, ct);
    }

    private async Task<List<Lancamento>> UltimosAsync(Galinheiro g, int dias, CancellationToken ct)
    {
        var desde = (await HojeAsync(ct)).AddDays(1 - dias);
        return await banco.Lancamentos.AsNoTracking()
            .Where(l => l.Galinheiro == g.Codigo && l.Dia >= desde).OrderBy(l => l.Dia).ToListAsync(ct);
    }

    private async Task<HistoricoDoGalinheiro?> HistoricoAsync(string codigo, CancellationToken ct)
    {
        if (await AcharAsync(codigo, ct) is not { } g) return null;
        var linhas = await UltimosAsync(g, DiasDoHistorico, ct);

        // Só o lote atual: as aves que já saíram não dizem nada sobre as novas. Com menos de 28 dias a rede não foi
        // medida, então ela não opina. É a mesma regra de quando o dia é gravado, para as telas nunca se contradizerem.
        var doLote = linhas.Where(l => l.Dia >= g.Entrada).Select(l => l.ParaDia()).ToList();
        return doLote.Count < JanelaDoModelo.Dias ? null : new(g.Codigo, g.Linhagem, doLote);
    }

    private static GalinheiroNaLista NaLista(Galinheiro g, List<Lancamento> linhas, bool temAlerta)
    {
        var hoje = linhas[^1];
        var dias = Vistas(linhas);
        // No dia da troca de lote, a última opinião da rede ainda é sobre as aves que saíram.
        var doLoteAtual = hoje.Dia >= g.Entrada;
        return new(
            g.Codigo, g.Bloco, g.Linhagem, hoje.Semana, hoje.AvesVivas, dias[^1].Producao3d, hoje.Esperado,
            doLoteAtual ? hoje.Risco : null, doLoteAtual ? hoje.CausaProvavel ?? Causa.Normal : Causa.Normal, temAlerta,
            [.. dias.TakeLast(DiasDaLinha).Select(d => d.Producao3d)]);
    }

    private static List<DiaVista> Vistas(List<Lancamento> linhas)
    {
        var dias = linhas.ConvertAll(l => l.ParaDia());
        return [.. dias.Select((d, i) => new DiaVista(
            d.Dia, d.AvesVivas, d.Ovos, d.Sujos, d.Mortas, d.RacaoKg, d.AguaL, d.Tmax, d.Tmin,
            Contas.Producao(d), Contas.Producao3d(dias, i), linhas[i].Esperado,
            Contas.GramasPorAve(d), Contas.MlPorAve(d), linhas[i].Risco, linhas[i].CausaProvavel))];
    }

    /// <summary>Todos os ovos sobre todas as aves, só dos galinheiros que lançaram ovos no dia.</summary>
    private static double? ProducaoDeTodos(IEnumerable<Lancamento> linhas)
    {
        var comOvos = linhas.Where(l => l.Ovos is not null).ToList();
        var aves = comOvos.Sum(l => l.AvesVivas);
        return aves > 0 ? 100.0 * comOvos.Sum(l => l.Ovos!.Value) / aves : null;
    }

    private static bool TemRegistro(Lancamento l) =>
        l.Ovos is not null || l.Mortas is not null || l.RacaoKg is not null || l.AguaL is not null;
}
