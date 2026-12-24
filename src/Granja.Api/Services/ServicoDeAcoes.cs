using Granja.Api.Banco;
using Granja.Api.Models;
using Granja.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Granja.Api.Services;

/// <summary>O que o dono grava: chamados e o retorno dos alertas. O copiloto não recebe esta classe.</summary>
public sealed class ServicoDeAcoes(GranjaContexto banco, ILogger<ServicoDeAcoes> log) : IAcoesGranja
{
    public async Task<ChamadoVista> AbrirChamadoAsync(NovoChamado novo, string autor, CancellationToken ct = default)
    {
        var codigo = CodigoDeGalinheiro.Arrumar(novo.Galinheiro);
        if (!await banco.Galinheiros.AnyAsync(g => g.Codigo == codigo, ct))
            throw RegraException.Invalido("Escolha um galinheiro da lista.");

        var chamado = new Chamado
        {
            Galinheiro = codigo,
            Causa = novo.Causa,
            Titulo = novo.Titulo.Trim(),
            Texto = novo.Texto.Trim(),
            Urgencia = novo.Urgencia,
            AbertoEm = await HojeAsync(ct),
            AbertoPor = autor,
        };
        banco.Chamados.Add(chamado);
        await banco.SaveChangesAsync(ct);
        log.LogInformation("Chamado {Id} aberto no {Galinheiro}.", chamado.Id, codigo);
        return ServicoDeConsulta.Vista(chamado);
    }

    public async Task<ChamadoVista> ResolverChamadoAsync(int id, string solucao, CancellationToken ct)
    {
        // A condição "ainda aberto" vai no próprio UPDATE. Se duas pessoas resolvem juntas, só uma consegue.
        var hoje = await HojeAsync(ct);
        var mudou = await banco.Chamados.Where(c => c.Id == id && c.ResolvidoEm == null)
            .ExecuteUpdateAsync(u => u.SetProperty(c => c.ResolvidoEm, hoje).SetProperty(c => c.Solucao, solucao.Trim()), ct);

        var chamado = await banco.Chamados.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct)
            ?? throw RegraException.NaoEncontrado("Esse chamado não existe.");
        if (mudou == 0) throw new RegraException("Esse chamado já foi resolvido.");
        log.LogInformation("Chamado {Id} resolvido.", id);
        return ServicoDeConsulta.Vista(chamado);
    }

    /// <summary>Guarda o que a pessoa achou no galinheiro. Dá para mandar de novo e corrigir: vale o último.</summary>
    public async Task<AlertaVista> ResponderAlertaAsync(int id, RetornoPedido retorno, string autor, CancellationToken ct)
    {
        var alerta = await banco.Alertas.SingleOrDefaultAsync(a => a.Id == id, ct)
            ?? throw RegraException.NaoEncontrado("Esse alerta não existe.");
        alerta.Confirmado = retorno.Confirmado;
        alerta.CausaReal = retorno.CausaReal;
        alerta.Observacao = string.IsNullOrWhiteSpace(retorno.Observacao) ? null : retorno.Observacao.Trim();
        alerta.RetornoDe = autor;
        alerta.RetornoEm = DateTime.UtcNow;
        await banco.SaveChangesAsync(ct);
        log.LogInformation("Alerta {Id} respondido: {Resposta}.", id, retorno.Confirmado == true ? "confirmado" : "alarme falso");
        return ServicoDeConsulta.Vista(alerta);
    }

    private async Task<DateOnly> HojeAsync(CancellationToken ct) =>
        (await banco.Simulacao.AsNoTracking().SingleAsync(ct)).Hoje;
}
