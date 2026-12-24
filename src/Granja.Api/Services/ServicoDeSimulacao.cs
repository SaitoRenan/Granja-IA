using System.Data;
using System.Diagnostics;
using Granja.Api.Banco;
using Granja.Api.Models;
using Granja.Api.Web;
using Granja.Dominio;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Granja.Api.Services;

public sealed class OpcoesDaSimulacao
{
    public int Semente { get; set; }
    public DateOnly Inicio { get; set; }
    public int Galinheiros { get; set; } = 20;
    public int DiasDeHistoria { get; set; } = 90;
    public bool ProblemasPorConta { get; set; } = true;
}

/// <summary>
/// Faz a granja de demonstração andar. Cada dia passa pela rede neural, e o resultado é gravado junto com o lançamento.
/// </summary>
public sealed class ServicoDeSimulacao(
    GranjaContexto banco,
    GranjaNaMemoria memoria,
    Func<ConfiguracaoDaSimulacao, ISimulacao> criarSimulacao,
    IInteligencia inteligencia,
    IConsultaGranja consulta,
    IHubContext<TempoReal> tempoReal,
    IOptions<OpcoesDaSimulacao> opcoes,
    ILogger<ServicoDeSimulacao> log)
{
    /// <summary>Avançar é livre para visitantes. Sem um teto, alguém poderia encher o banco.</summary>
    public const int DiasNoMaximo = 730;

    /// <summary>
    /// Cada leitura vê o que os outros já gravaram. No nível padrão do MySQL a transação ficaria presa na foto do
    /// começo, e o MariaDB devolve um erro próprio quando a linha mudou depois dessa foto.
    /// </summary>
    private const IsolationLevel SempreOMaisNovo = IsolationLevel.ReadCommitted;

    /// <summary>Roda uma vez, quando o servidor liga: cria a granja ou refaz a que está no banco.</summary>
    public async Task LigarAsync(CancellationToken ct = default)
    {
        using var vez = await memoria.EsperarVezAsync(ct);
        await using var transacao = await banco.Database.BeginTransactionAsync(SempreOMaisNovo, ct);
        var relogio = Stopwatch.StartNew();

        var estado = await banco.Simulacao.SingleOrDefaultAsync(ct);
        if (estado is null)
        {
            estado = new() { Semente = opcoes.Value.Semente };
            banco.Simulacao.Add(estado);
            var simulacao = await CriarGranjaAsync(estado, ct);
            await transacao.CommitAsync(ct);
            memoria.Guardar(simulacao, estado.Versao);
        }
        else
        {
            await AvisarSeOProgramaMudouAsync(estado, await SimulacaoDeAgoraAsync(estado, ct), ct);
        }

        log.LogInformation("Granja pronta em {Ms} ms: {Galinheiros} galinheiros, {Dias} dias, semente {Semente}, hoje é {Hoje:yyyy-MM-dd}.",
            relogio.ElapsedMilliseconds, estado.Galinheiros, estado.DiasPassados, estado.Semente, estado.Hoje);
    }

    public Task<ResumoGranja> AvancarAsync(int dias, CancellationToken ct) => MudarAsync(async (estado, simulacao) =>
    {
        if (dias > DiasQueRestam(estado)) throw PassouDoFim(estado);
        var novos = await SimularDiasAsync(estado, simulacao, dias, ct);
        return new(simulacao, "diaAvancou", novos);
    }, ct);

    /// <summary>
    /// Recomeçar é do dono, com uma exceção: no último dia ninguém mais consegue avançar, e um visitante
    /// deixaria a demonstração parada para todos. Aí qualquer pessoa recomeça, mas sem escolher a semente.
    /// </summary>
    public Task<ResumoGranja> ReiniciarAsync(int? semente, bool dono, CancellationToken ct) => MudarAsync(async (estado, _) =>
    {
        if (!dono && DiasQueRestam(estado) > 0) throw new RegraException("Só quem entrou pode recomeçar a granja.", StatusCodes.Status401Unauthorized);

        // Primeiro o que aponta para os galinheiros, depois os galinheiros.
        await banco.Alertas.ExecuteDeleteAsync(ct);
        await banco.Chamados.ExecuteDeleteAsync(ct);
        await banco.ProblemasCausados.ExecuteDeleteAsync(ct);
        await banco.Lancamentos.ExecuteDeleteAsync(ct);
        await banco.Galinheiros.ExecuteDeleteAsync(ct);

        if (dono) estado.Semente = semente ?? estado.Semente;
        // Sem avisar os alertas da história: seriam vários de uma vez, todos de dias que já passaram.
        return new(await CriarGranjaAsync(estado, ct), "granjaRecomecou", []);
    }, ct);

    public Task CausarProblemaAsync(string galinheiro, Causa causa, double severidade, CancellationToken ct) =>
        MudarAsync(async (estado, simulacao) =>
        {
            var codigo = CodigoDeGalinheiro.Arrumar(galinheiro);
            if (!await banco.Galinheiros.AnyAsync(g => g.Codigo == codigo, ct))
                throw RegraException.Invalido("Escolha um galinheiro da lista.");
            if (DiasQueRestam(estado) == 0) throw PassouDoFim(estado);
            if (await banco.ProblemasCausados.AnyAsync(p => p.Galinheiro == codigo && p.Fim > estado.Hoje, ct))
                throw new RegraException($"O {codigo} já tem um problema pedido. Espere acabar ou escolha outro galinheiro.");

            var incidente = simulacao.CausarProblema(codigo, causa, severidade);
            banco.ProblemasCausados.Add(new()
            {
                Galinheiro = codigo,
                Causa = causa,
                Severidade = severidade,
                DepoisDeDias = estado.DiasPassados,
                Inicio = incidente.Inicio,
                Fim = incidente.Fim,
            });
            return new(simulacao, Aviso: null, []);
        }, ct);

    /// <summary>Os problemas que existiram de verdade até hoje. Serve para conferir se a rede acertou.</summary>
    public async Task<IReadOnlyList<Incidente>> GabaritoAsync(CancellationToken ct)
    {
        using var vez = await memoria.EsperarVezAsync(ct);
        var estado = await banco.Simulacao.AsNoTracking().SingleAsync(ct);
        var simulacao = await SimulacaoDeAgoraAsync(estado, ct);
        return [.. simulacao.Incidentes.Where(i => i.Inicio <= estado.Hoje).OrderByDescending(i => i.Inicio).ThenBy(i => i.Id)];
    }

    public async Task<SimulacaoVista> SituacaoAsync(CancellationToken ct)
    {
        var estado = await banco.Simulacao.AsNoTracking().SingleAsync(ct);
        var problemas = await banco.ProblemasCausados.OrderByDescending(p => p.Id)
            .Select(p => new ProblemaVista(p.Galinheiro, p.Causa, p.Severidade, p.Inicio)).ToListAsync(ct);
        return new(estado.Hoje, estado.Semente, estado.Inicio, DiasQueRestam(estado), problemas);
    }

    private static int DiasQueRestam(EstadoDaSimulacao estado) => Math.Max(0, DiasNoMaximo - estado.DiasPassados);

    private static RegraException PassouDoFim(EstadoDaSimulacao estado) => new(DiasQueRestam(estado) is > 0 and var restam
        ? $"A granja de demonstração vai até {DiasNoMaximo} dias. Só dá para avançar mais {restam}."
        : $"A granja de demonstração chegou ao fim, depois de {DiasNoMaximo} dias. Recomece a granja para continuar: agora não precisa entrar.");

    // Aviso é o nome do evento que as páginas abertas recebem, ou null se nada mudou para elas.
    private sealed record Mudanca(ISimulacao Simulacao, string? Aviso, IReadOnlyList<Alerta> AlertasNovos);

    /// <summary>
    /// O caminho de tudo o que muda a granja: um por vez, e ou grava tudo ou não grava nada.
    /// Se der errado no meio, a granja da memória é jogada fora e a próxima pessoa refaz a partir do banco.
    /// Um pedido recusado (<see cref="RegraException"/>) não conta como erro: ele tem de ser recusado antes de mexer na
    /// simulação. Refazer a história toda custa caro, e qualquer visitante conseguiria provocar isso com pedidos inválidos.
    /// </summary>
    private async Task<ResumoGranja> MudarAsync(Func<EstadoDaSimulacao, ISimulacao, Task<Mudanca>> mudar, CancellationToken ct)
    {
        using var vez = await memoria.EsperarVezAsync(ct);
        Mudanca mudanca;
        try
        {
            await using var transacao = await banco.Database.BeginTransactionAsync(SempreOMaisNovo, ct);
            var estado = await banco.Simulacao.SingleAsync(ct);
            var simulacao = await SimulacaoDeAgoraAsync(estado, ct);

            // Troca a versão antes de mexer no resto. Se outro servidor usa o mesmo banco, ele espera nesta linha
            // e depois recebe um erro de concorrência, em vez de gravar o mesmo dia de novo.
            estado.Versao = Guid.NewGuid();
            await banco.SaveChangesAsync(ct);

            mudanca = await mudar(estado, simulacao);
            await banco.SaveChangesAsync(ct);
            await transacao.CommitAsync(ct);
            memoria.Guardar(mudanca.Simulacao, estado.Versao);
        }
        catch (Exception erro) when (erro is not RegraException)
        {
            memoria.Esquecer();
            throw;
        }

        // Daqui para a frente já está gravado. O aviso sai ainda na vez desta pessoa, para os dias chegarem em ordem.
        var resumo = await consulta.ResumoAsync(CancellationToken.None);
        if (mudanca.Aviso is { } aviso) await tempoReal.Clients.All.SendAsync(aviso, resumo, CancellationToken.None);
        foreach (var alerta in mudanca.AlertasNovos.Where(a => a.FechadoEm is null))
            await tempoReal.Clients.All.SendAsync("alertaNovo", ServicoDeConsulta.Vista(alerta), CancellationToken.None);
        return resumo;
    }

    private async Task<ISimulacao> CriarGranjaAsync(EstadoDaSimulacao estado, CancellationToken ct)
    {
        estado.Inicio = opcoes.Value.Inicio;
        estado.Galinheiros = opcoes.Value.Galinheiros;
        estado.ProblemasPorConta = opcoes.Value.ProblemasPorConta;
        estado.Modelo = inteligencia.Modelo.Versao;
        estado.DiasPassados = 0;

        var simulacao = criarSimulacao(estado.Configuracao());
        banco.Galinheiros.AddRange(simulacao.Galinheiros.Select((g, ordem) => new Galinheiro
        {
            Codigo = g.Codigo,
            Bloco = g.Bloco,
            Linhagem = g.Linhagem,
            AvesAlojadas = g.AvesAlojadas,
            Nascimento = g.Nascimento,
            Entrada = g.Entrada,
            Ordem = ordem,
        }));
        await banco.SaveChangesAsync(ct);
        await SimularDiasAsync(estado, simulacao, opcoes.Value.DiasDeHistoria, ct);
        return simulacao;
    }

    /// <summary>Simula, passa cada dia pela rede e grava. Devolve os alertas que abriram.</summary>
    private async Task<List<Alerta>> SimularDiasAsync(EstadoDaSimulacao estado, ISimulacao simulacao, int dias, CancellationToken ct)
    {
        var relogio = Stopwatch.StartNew();
        var galinheiros = await banco.Galinheiros.ToDictionaryAsync(g => g.Codigo, ct);
        var abertos = await banco.Alertas.Where(a => a.FechadoEm == null).ToDictionaryAsync(a => a.Galinheiro, ct);
        var historicos = await UltimosDiasAsync(estado.Hoje, galinheiros, ct);
        var novos = new List<Alerta>();

        for (var i = 0; i < dias; i++)
        {
            var lancamentos = simulacao.AvancarDia();
            foreach (var l in lancamentos) Acrescentar(historicos[l.Galinheiro], l.Dia);
            var avaliacoes = Avaliar(historicos, galinheiros);

            foreach (var (codigo, dia) in lancamentos)
            {
                var avaliacao = avaliacoes.GetValueOrDefault(codigo);
                banco.Lancamentos.Add(Lancamento.De(galinheiros[codigo], dia, avaliacao));
                if (avaliacao is null) continue;

                abertos.TryGetValue(codigo, out var aberto);
                if (RegraDeAlerta.Aplicar(aberto, avaliacao, inteligencia.Modelo.Limiar) is { } novo)
                {
                    abertos[codigo] = novo;
                    novos.Add(novo);
                    banco.Alertas.Add(novo);
                }
                else if (aberto?.FechadoEm is not null) abertos.Remove(codigo);
            }

            estado.DiasPassados++;
            await TrocarLotesAsync(simulacao, galinheiros, historicos, abertos, estado.Hoje, ct);
            await banco.SaveChangesAsync(ct);

            // Já está gravado. O EF confere tudo o que ele acompanha a cada SaveChanges, então sem isto cada dia demoraria mais que o anterior.
            foreach (var l in banco.ChangeTracker.Entries<Lancamento>()) l.State = EntityState.Detached;
        }

        log.LogInformation("{Dias} dia(s) simulado(s) em {Ms} ms, até {Hoje:yyyy-MM-dd}. Alertas abertos: {Abertos} ({Novos} novos).",
            dias, relogio.ElapsedMilliseconds, estado.Hoje, abertos.Count, novos.Count);
        return novos;
    }

    /// <summary>Os últimos 28 dias do lote atual de cada galinheiro, que é o que a rede olha.</summary>
    private async Task<Dictionary<string, List<DiaDoGalinheiro>>> UltimosDiasAsync(
        DateOnly hoje, Dictionary<string, Galinheiro> galinheiros, CancellationToken ct)
    {
        var desde = hoje.AddDays(1 - JanelaDoModelo.Dias);
        var linhas = await banco.Lancamentos.AsNoTracking().Where(l => l.Dia >= desde).OrderBy(l => l.Dia).ToListAsync(ct);
        return galinheiros.Values.ToDictionary(
            g => g.Codigo,
            g => linhas.Where(l => l.Galinheiro == g.Codigo && l.Dia >= g.Entrada).Select(l => l.ParaDia()).ToList());
    }

    private static void Acrescentar(List<DiaDoGalinheiro> dias, DiaDoGalinheiro novo)
    {
        dias.Add(novo);
        if (dias.Count > JanelaDoModelo.Dias) dias.RemoveAt(0);
    }

    /// <summary>Com menos de 28 dias a rede não foi medida, então ela também não opina.</summary>
    private Dictionary<string, Avaliacao> Avaliar(
        Dictionary<string, List<DiaDoGalinheiro>> historicos, Dictionary<string, Galinheiro> galinheiros)
    {
        var completos = historicos.Where(h => h.Value.Count == JanelaDoModelo.Dias)
            .Select(h => new HistoricoDoGalinheiro(h.Key, galinheiros[h.Key].Linhagem, h.Value)).ToList();
        return completos.Count == 0 ? [] : inteligencia.Avaliar(completos).ToDictionary(a => a.Galinheiro);
    }

    /// <summary>Lote velho sai e entram aves novas: a história recomeça. O alerta e o problema pedido eram do lote que saiu.</summary>
    private async Task TrocarLotesAsync(
        ISimulacao simulacao, Dictionary<string, Galinheiro> galinheiros,
        Dictionary<string, List<DiaDoGalinheiro>> historicos, Dictionary<string, Alerta> abertos, DateOnly hoje, CancellationToken ct)
    {
        foreach (var ficha in simulacao.Galinheiros)
        {
            var g = galinheiros[ficha.Codigo];
            if (g.Entrada == ficha.Entrada) continue;

            (g.Linhagem, g.AvesAlojadas, g.Nascimento, g.Entrada) =
                (ficha.Linhagem, ficha.AvesAlojadas, ficha.Nascimento, ficha.Entrada);
            historicos[ficha.Codigo].Clear();
            if (abertos.Remove(ficha.Codigo, out var alerta)) alerta.FechadoEm = hoje;
            foreach (var p in await banco.ProblemasCausados.Where(p => p.Galinheiro == ficha.Codigo && p.Fim > hoje).ToListAsync(ct)) p.Fim = hoje;
        }
    }

    /// <summary>
    /// A granja da memória, se ainda é a mesma do banco. Senão refaz: a mesma semente e os mesmos pedidos, nos mesmos
    /// dias, dão exatamente a mesma granja. Nada é gravado aqui.
    /// </summary>
    private async Task<ISimulacao> SimulacaoDeAgoraAsync(EstadoDaSimulacao estado, CancellationToken ct)
    {
        if (memoria.Simulacao is { } pronta && memoria.Versao == estado.Versao) return pronta;

        var pedidos = (await banco.ProblemasCausados.AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct))
            .ToLookup(p => p.DepoisDeDias);
        var simulacao = criarSimulacao(estado.Configuracao());
        for (var dia = 0; dia <= estado.DiasPassados; dia++)
        {
            foreach (var p in pedidos[dia]) simulacao.CausarProblema(p.Galinheiro, p.Causa, p.Severidade);
            if (dia < estado.DiasPassados) simulacao.AvancarDia();
        }
        memoria.Guardar(simulacao, estado.Versao);
        return simulacao;
    }

    /// <summary>Uma versão nova pode simular ou avaliar diferente. Os dias já gravados não mudam, mas vale avisar.</summary>
    private async Task AvisarSeOProgramaMudouAsync(EstadoDaSimulacao estado, ISimulacao simulacao, CancellationToken ct)
    {
        var noBanco = await banco.Galinheiros.AsNoTracking().OrderBy(g => g.Ordem)
            .Select(g => new { g.Codigo, g.AvesAlojadas, g.Entrada }).ToListAsync(ct);
        var naMemoria = simulacao.Galinheiros.Select(g => new { g.Codigo, g.AvesAlojadas, g.Entrada });
        if (estado.Modelo != inteligencia.Modelo.Versao)
            log.LogWarning("Os riscos da história são da rede {Antiga} e a de agora é a {Nova}. Reinicie a simulação para avaliar tudo de novo.",
                estado.Modelo, inteligencia.Modelo.Versao);
        if (!noBanco.SequenceEqual(naMemoria) || simulacao.Hoje != estado.Hoje)
            log.LogWarning("O simulador mudou desde que esta granja foi criada. Reinicie a simulação para a história fazer sentido.");
    }
}
