namespace Granja.Api.Web;

public static class Seguranca
{
    /// <summary>O navegador só carrega arquivos deste site. Um texto malicioso num chamado não consegue rodar script.</summary>
    private const string Politica =
        "default-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>A página de documentação (Scalar) traz um script embutido no HTML. A exceção vale só para ela.</summary>
    private const string PoliticaDaDocumentacao =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; "
        + "font-src 'self' data:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    public static void UseCabecalhosDeSeguranca(this IApplicationBuilder app) => app.Use((http, proximo) =>
    {
        // Só na hora de enviar: quando há uma exceção, o ASP.NET limpa os cabeçalhos que já estavam postos.
        http.Response.OnStarting(() =>
        {
            var h = http.Response.Headers;
            h.ContentSecurityPolicy = http.Request.Path.StartsWithSegments("/docs") ? PoliticaDaDocumentacao : Politica;
            h.XContentTypeOptions = "nosniff";
            h.XFrameOptions = "DENY";
            h["Referrer-Policy"] = "same-origin";
            return Task.CompletedTask;
        });
        return proximo(http);
    });

    /// <summary>
    /// Recusa pedido que muda dados quando ele vem de outro site. O cookie com SameSite=Strict já não vai junto nesse
    /// caso, mas avançar a simulação não pede login, e outra porta do mesmo computador conta como "mesmo site".
    /// </summary>
    public static void UseSomenteDesteSite(this IApplicationBuilder app) => app.Use((http, proximo) =>
    {
        var soLe = HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method) || HttpMethods.IsOptions(http.Request.Method);
        if (soLe || VemDesteSite(http.Request)) return proximo(http);
        http.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    });

    private static bool VemDesteSite(HttpRequest pedido)
    {
        // Todo navegador atual manda Sec-Fetch-Site, e a página não consegue mudar o valor.
        var origemDoPedido = pedido.Headers["Sec-Fetch-Site"].ToString();
        if (origemDoPedido.Length > 0) return origemDoPedido is "same-origin" or "none";

        // Navegador antigo manda só Origin. Sem nenhum dos dois não é um navegador (curl, testes), e aí não há cookie para roubar.
        var origem = pedido.Headers.Origin.ToString();
        return origem.Length == 0
            || (Uri.TryCreate(origem, UriKind.Absolute, out var endereco) && endereco.Authority == pedido.Host.Value);
    }
}
