using System.Text.Json;
using Granja.Api.Services;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace Granja.Api.Web;

/// <summary>Todo erro sai no mesmo formato (ProblemDetails), em português, com um <c>detail</c> pronto para mostrar.</summary>
public static class Erros
{
    public static string Titulo(int status) => status switch
    {
        400 => "Confira os dados.",
        401 => "Entre para continuar.",
        403 => "Pedido recusado.",
        404 => "Não encontrado.",
        405 => "Essa rota não aceita esse tipo de pedido.",
        409 => "Não dá para fazer isso agora.",
        413 => "O pedido é grande demais.",
        415 => "Envie os dados em JSON.",
        429 => "Muitos pedidos seguidos. Espere um pouco.",
        >= 500 => "O servidor falhou. Tente de novo.",
        _ => "O pedido não deu certo.",
    };

    /// <summary>Entrada inválida: uma mensagem por campo, com o nome do campo como está no JSON.</summary>
    public static IActionResult EntradaInvalida(ActionContext contexto)
    {
        var erros = contexto.ModelState.Where(e => e.Value!.ValidationState == ModelValidationState.Invalid)
            .ToDictionary(e => NomeDoCampo(e.Key), e => e.Value!.Errors
                // Mensagem vazia é a do leitor de JSON: letra onde vai número, causa que não existe, chave faltando.
                .Select(x => x.ErrorMessage.Length > 0 ? x.ErrorMessage : "Valor inválido.").ToArray());

        var fabrica = contexto.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problema = fabrica.CreateProblemDetails(contexto.HttpContext, StatusCodes.Status400BadRequest);
        problema.Detail = erros.Values.SelectMany(m => m).FirstOrDefault();
        problema.Extensions["errors"] = erros;
        return new BadRequestObjectResult(problema) { ContentTypes = { "application/problem+json" } };
    }

    /// <summary>"$.causa" e "Mensagens[0].Texto" viram "causa" e "mensagens[0].texto".</summary>
    private static string NomeDoCampo(string chave) =>
        string.Join('.', chave.Split('.').Where(p => p != "$").Select(JsonNamingPolicy.CamelCase.ConvertName));
}

/// <summary>Recebe qualquer exceção que escapou e decide o que a pessoa vai ler.</summary>
public sealed class TratadorDeErros(IProblemDetailsService problemas, ILogger<TratadorDeErros> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception erro, CancellationToken ct)
    {
        // A pessoa fechou a página no meio. Não há para quem responder, e não é uma falha.
        if (http.RequestAborted.IsCancellationRequested) return true;

        var (status, texto) = erro switch
        {
            RegraException r => (r.Status, r.Message),
            DbUpdateConcurrencyException => (409, "A granja mudou enquanto você clicava. Tente de novo."),
            BadHttpRequestException b => (b.StatusCode, null),
            _ => (500, null),
        };
        if (status >= 500) log.LogError(erro, "Falha em {Metodo} {Caminho}", http.Request.Method, http.Request.Path);

        http.Response.StatusCode = status;
        return await problemas.TryWriteAsync(new()
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails { Status = status, Detail = texto },
        });
    }
}
