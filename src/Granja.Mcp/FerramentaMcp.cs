using System.Text.Json;
using Granja.Copiloto.Ferramentas;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Granja.Mcp;

/// <summary>Mostra uma ferramenta do copiloto no formato do MCP. Nome, descrição e esquema são os mesmos.</summary>
internal sealed class FerramentaMcp(Ferramenta ferramenta) : McpServerTool
{
    public override Tool ProtocolTool { get; } = new()
    {
        Name = ferramenta.Nome,
        Description = ferramenta.Descricao,
        InputSchema = ferramenta.Esquema,
        Annotations = new ToolAnnotations { ReadOnlyHint = true },
    };

    public override IReadOnlyList<object> Metadata => [];

    public override async ValueTask<CallToolResult> InvokeAsync(
        RequestContext<CallToolRequestParams> pedido, CancellationToken ct = default)
    {
        var caixa = pedido.Services!.GetRequiredService<CaixaDeFerramentas>();
        var entrada = pedido.Params?.Arguments?.ToDictionary() ?? new Dictionary<string, JsonElement>();
        var resposta = await caixa.ExecutarAsync(Catalogo.Leitura, ferramenta.Nome, entrada, ct);
        return new CallToolResult { Content = [new TextContentBlock { Text = resposta.Texto }], IsError = resposta.Erro };
    }
}
