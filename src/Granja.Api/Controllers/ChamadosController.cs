using Granja.Api.Models;
using Granja.Api.Services;
using Granja.Dominio;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Granja.Api.Controllers;

[ApiController, Route("api/chamados")]
public sealed class ChamadosController(IConsultaGranja consulta, ServicoDeAcoes acoes) : ControllerBase
{
    /// <summary>Os chamados, do mais novo para o mais velho.</summary>
    [HttpGet]
    public Task<IReadOnlyList<ChamadoVista>> Listar(Causa? causa, bool abertos = false, CancellationToken ct = default) =>
        consulta.ChamadosAsync(causa, abertos, ct);

    /// <summary>Abre um chamado em nome de quem está logado.</summary>
    [HttpPost, Authorize]
    [ProducesResponseType<ChamadoVista>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Abrir(ChamadoPedido pedido, CancellationToken ct)
    {
        var novo = new NovoChamado(pedido.Galinheiro, pedido.Causa, pedido.Titulo, pedido.Texto ?? "", pedido.Urgencia);
        var chamado = await acoes.AbrirChamadoAsync(novo, User.Identity!.Name!, ct);
        return StatusCode(StatusCodes.Status201Created, chamado);
    }

    /// <summary>Fecha o chamado contando o que foi feito.</summary>
    [HttpPost("{id:int}/resolver"), Authorize]
    public Task<ChamadoVista> Resolver(int id, ResolverPedido pedido, CancellationToken ct) =>
        acoes.ResolverChamadoAsync(id, pedido.Solucao, ct);
}
