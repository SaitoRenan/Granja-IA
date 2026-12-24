using Granja.Api.Models;
using Granja.Api.Services;
using Granja.Api.Web;
using Granja.Dominio;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;

namespace Granja.Api.Controllers;

// A granja é inventada, então quem visita pode mexer nela: avançar os dias e causar um problema para ver a rede reagir.
// Ver o gabarito é só do dono. Recomeçar também, menos no último dia: o serviço decide.
[ApiController, Route("api/simulacao")]
public sealed class SimulacaoController(ServicoDeSimulacao simulacao) : ControllerBase
{
    /// <summary>Em que dia a granja está e quais problemas foram pedidos na tela.</summary>
    [HttpGet]
    public Task<SimulacaoVista> Situacao(CancellationToken ct) => simulacao.SituacaoAsync(ct);

    /// <summary>Simula de 1 a 30 dias e devolve a granja como ficou.</summary>
    [HttpPost("avancar"), EnableRateLimiting(Limites.Simulacao)]
    public Task<ResumoGranja> Avancar(AvancarPedido pedido, CancellationToken ct) => simulacao.AvancarAsync(pedido.Dias, ct);

    /// <summary>Faz um problema começar no próximo dia simulado.</summary>
    [HttpPost("problema"), EnableRateLimiting(Limites.Simulacao)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CausarProblema(ProblemaPedido pedido, CancellationToken ct)
    {
        await simulacao.CausarProblemaAsync(pedido.Galinheiro, pedido.Causa!.Value, pedido.Severidade!.Value, ct);
        return NoContent();
    }

    /// <summary>
    /// Apaga tudo e recomeça. Sem semente, volta ao começo da mesma granja. Só para quem entrou, a não ser que a granja
    /// tenha chegado ao último dia.
    /// </summary>
    [HttpPost("reiniciar"), EnableRateLimiting(Limites.Simulacao)]
    public Task<ResumoGranja> Reiniciar(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ReiniciarPedido? pedido, CancellationToken ct) =>
        simulacao.ReiniciarAsync(pedido?.Semente, dono: User.Identity?.IsAuthenticated == true, ct);

    /// <summary>Os problemas que existiram de verdade, para conferir a rede.</summary>
    [HttpGet("gabarito"), Authorize]
    public Task<IReadOnlyList<Incidente>> Gabarito(CancellationToken ct) => simulacao.GabaritoAsync(ct);
}
