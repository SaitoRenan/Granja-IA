using System.Text.Json;
using Granja.Api.Models;
using Granja.Api.Web;
using Granja.Copiloto;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Granja.Api.Controllers;

[ApiController, Route("api/copiloto")]
public sealed class CopilotoController(
    ICopiloto copiloto, IOptions<JsonOptions> json, ILogger<CopilotoController> log) : ControllerBase
{
    /// <summary>Se o copiloto está ligado e se usa o Claude ou o modo local.</summary>
    [HttpGet]
    public SituacaoDoCopiloto Situacao() => copiloto.Situacao;

    /// <summary>Responde aos poucos, em eventos SSE: texto, ferramenta, resultado, proposta, fim e erro.</summary>
    [HttpPost, Authorize, EnableRateLimiting(Limites.Copiloto), RequestSizeLimit(256 * 1024)]
    [Produces("text/event-stream")]
    public async Task Responder(CopilotoPedido pedido, CancellationToken ct)
    {
        var mensagens = pedido.Mensagens.ConvertAll(m => new MensagemDoCopiloto(m.Papel, m.Texto));
        Response.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no"; // o nginx seguraria tudo para mandar de uma vez

        try
        {
            // "ct" é cancelado quando a pessoa fecha a página, e o copiloto para de gastar.
            await foreach (var evento in copiloto.ResponderAsync(mensagens, ct))
                await EscreverAsync(evento, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            log.LogInformation("A pessoa saiu antes de a resposta terminar.");
        }
        catch (Exception erro)
        {
            // O status 200 já foi, então o erro precisa ir como um evento.
            log.LogError(erro, "O copiloto falhou no meio da resposta.");
            await EscreverAsync(EventoDoCopiloto.Erro("O copiloto falhou. Tente de novo."), ct);
        }
    }

    /// <summary>Um evento SSE são duas linhas de texto e uma linha em branco. O JSON nunca tem quebra de linha dentro.</summary>
    private async Task EscreverAsync(EventoDoCopiloto evento, CancellationToken ct)
    {
        var dados = JsonSerializer.Serialize(evento.Dados, evento.Dados.GetType(), json.Value.JsonSerializerOptions);
        await Response.WriteAsync($"event: {evento.Nome}\ndata: {dados}\n\n", ct);
        await Response.Body.FlushAsync(ct);
    }
}
