using Granja.Api.Models;
using Granja.Api.Services;
using Granja.Dominio;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Granja.Api.Controllers;

[ApiController, Route("api/alertas")]
public sealed class AlertasController(IConsultaGranja consulta, ServicoDeAcoes acoes) : ControllerBase
{
    /// <summary>Os alertas da rede, do mais novo para o mais velho.</summary>
    [HttpGet]
    public Task<IReadOnlyList<AlertaVista>> Listar(bool abertos = false, CancellationToken ct = default) =>
        consulta.AlertasAsync(abertos, ct);

    /// <summary>A pessoa foi olhar e conta o que achou. É com isso que a rede pode ser treinada de novo.</summary>
    [HttpPost("{id:int}/retorno"), Authorize]
    public Task<AlertaVista> Responder(int id, RetornoPedido pedido, CancellationToken ct) =>
        acoes.ResponderAlertaAsync(id, pedido, User.Identity!.Name!, ct);
}
