using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Granja.Copiloto.Ferramentas;
using Granja.Dominio;
using Granja.Testes.Copiloto.Apoio;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Granja.Testes.Copiloto;

/// <summary>Liga o programa de verdade em outro processo e conversa com ele como o Claude Desktop faria.</summary>
public class McpTestes
{
    [Fact]
    public async Task Oferece_as_mesmas_ferramentas_de_leitura_do_copiloto()
    {
        await using var api = new ApiFalsa();
        await using var cliente = await LigarAsync(api.Endereco);

        var ferramentas = await cliente.ListToolsAsync();

        Assert.Equal(Catalogo.Leitura.Select(f => f.Nome).Order(), ferramentas.Select(f => f.Name).Order());
        Assert.All(ferramentas, f =>
        {
            var original = Catalogo.Leitura.Single(o => o.Nome == f.Name);
            Assert.Equal(original.Descricao, f.Description);
            Assert.True(JsonElement.DeepEquals(original.Esquema, f.JsonSchema));
            Assert.True(f.ProtocolTool.Annotations?.ReadOnlyHint);
        });
    }

    [Theory]
    [InlineData("resumo_da_granja", "{}", "2.700 ovos", "/api/granja")]
    [InlineData("detalhe_do_galinheiro", """{"galinheiro":"b4","dias":30}""", "água (ml por ave): 150 | 210", "/api/galinheiros/B4?dias=30")]
    [InlineData("diagnostico_do_galinheiro", """{"galinheiro":"B4"}""", "Risco de problema: 88%", "/api/galinheiros/B4/diagnostico")]
    [InlineData("previsao_do_galinheiro", """{"galinheiro":"B4"}""", "de 69,5% a 78,8%", "/api/galinheiros/B4/previsao")]
    [InlineData("listar_alertas", """{"so_abertos":true}""", "2 alertas abertos", "/api/alertas?abertos=true")]
    [InlineData("chamados_resolvidos", """{"causa":"agua"}""", "Filtro entupido", "/api/chamados?abertos=false&causa=agua")]
    [InlineData("comparar_galinheiros", """{"galinheiros":["B4","B5"]}""", "B5 | 41", "/api/galinheiros/B5?dias=7")]
    public async Task Cada_ferramenta_le_a_api(string nome, string entrada, string trecho, string caminho)
    {
        await using var api = new ApiFalsa();
        await using var cliente = await LigarAsync(api.Endereco);

        var resposta = await ChamarAsync(cliente, nome, entrada);

        Assert.NotEqual(true, resposta.IsError);
        Assert.Contains(trecho, Texto(resposta));
        Assert.Equal(caminho, api.UltimoCaminho);
    }

    [Fact]
    public async Task Lote_novo_demais_e_diferente_de_galinheiro_que_nao_existe()
    {
        await using var api = new ApiFalsa { Granja = new GranjaNova() };
        await using var cliente = await LigarAsync(api.Endereco);

        var resposta = await ChamarAsync(cliente, "previsao_do_galinheiro", """{"galinheiro":"B5"}""");

        Assert.True(resposta.IsError);
        Assert.Contains("o lote dele é novo", Texto(resposta));
    }

    [Fact]
    public async Task Galinheiro_que_nao_existe_e_um_erro_legivel()
    {
        await using var api = new ApiFalsa();
        await using var cliente = await LigarAsync(api.Endereco);

        var resposta = await ChamarAsync(cliente, "diagnostico_do_galinheiro", """{"galinheiro":"Z9"}""");

        Assert.True(resposta.IsError);
        Assert.Equal("Não existe o galinheiro Z9. Os que existem: B5, B4, A1.", Texto(resposta));
    }

    [Fact]
    public async Task Com_a_api_desligada_explica_como_ligar()
    {
        await using var cliente = await LigarAsync($"http://localhost:{ServidorHttp.PortaLivre()}");

        var resposta = await ChamarAsync(cliente, "resumo_da_granja", "{}");

        Assert.True(resposta.IsError);
        Assert.Contains("A Granja IA está desligada", Texto(resposta));
        Assert.Contains(@"""%USERPROFILE%\.dotnet\dotnet.exe"" run --project src\Granja.Api", Texto(resposta));
    }

    /// <summary>Uma linha de log na saída padrão quebra a conversa com programas menos tolerantes que o cliente do SDK.</summary>
    [Fact]
    public async Task Na_saida_padrao_so_passa_o_protocolo_e_o_log_vai_para_a_saida_de_erro()
    {
        await using var api = new ApiFalsa();
        using var processo = Process.Start(new ProcessStartInfo(Dotnet(), [Programa()])
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, Environment = { ["GRANJA_URL"] = api.Endereco },
        })!;
        var log = processo.StandardError.ReadToEndAsync();
        var linhas = new List<string>();

        await PedirAsync("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"teste","version":"1"}}}""");
        await PedirAsync("""{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"resumo_da_granja","arguments":{}}}""");
        processo.StandardInput.Close(); // é assim que o Claude Desktop manda o programa terminar
        linhas.AddRange((await processo.StandardOutput.ReadToEndAsync()).Split('\n', StringSplitOptions.RemoveEmptyEntries));
        await processo.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));

        Assert.All(linhas, l => Assert.Equal("2.0", JsonElement.Parse(l).GetProperty("jsonrpc").GetString()));
        Assert.Contains("2.700 ovos", linhas[^1]);
        Assert.Contains("Application started", await log);

        async Task PedirAsync(string pedido)
        {
            await processo.StandardInput.WriteLineAsync(pedido);
            await processo.StandardInput.FlushAsync();
            linhas.Add((await processo.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(20)))!);
        }
    }

    private static async Task<McpClient> LigarAsync(string api) => await McpClient.CreateAsync(new StdioClientTransport(new()
    {
        Name = "granja-ia",
        Command = Dotnet(),
        Arguments = [Programa()],
        EnvironmentVariables = new Dictionary<string, string?> { ["GRANJA_URL"] = api },
    }));

    private static string Programa() => Path.Combine(AppContext.BaseDirectory, "Granja.Mcp.dll");

    /// <summary>O mesmo dotnet que está rodando este teste: três pastas acima de shared/Microsoft.NETCore.App/10.0.x.</summary>
    private static string Dotnet() => Path.GetFullPath(Path.Combine(
        RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));

    private static ValueTask<CallToolResult> ChamarAsync(McpClient cliente, string nome, string entrada) =>
        cliente.CallToolAsync(nome, JsonSerializer.Deserialize<Dictionary<string, object?>>(entrada));

    private static string Texto(CallToolResult resposta) => resposta.Content.OfType<TextContentBlock>().Single().Text;

    /// <summary>As rotas de leitura da API, com o mesmo formato de JSON.</summary>
    private sealed class ApiFalsa : ServidorHttp
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        };

        public GranjaDeExemplo Granja { get; init; } = new();

        public string UltimoCaminho { get; private set; } = "";

        protected override async Task ResponderAsync(HttpListenerContext contexto)
        {
            var (pedido, resposta) = (contexto.Request, contexto.Response);
            UltimoCaminho = pedido.RawUrl!;
            var partes = pedido.Url!.AbsolutePath.Trim('/').Split('/');
            object? corpo = partes switch
            {
                ["api", "granja"] => await Granja.ResumoAsync(),
                ["api", "galinheiros", var codigo] => await Granja.GalinheiroAsync(codigo, int.Parse(pedido.QueryString["dias"]!)),
                ["api", "galinheiros", var codigo, "diagnostico"] => await Granja.DiagnosticoAsync(codigo),
                ["api", "galinheiros", var codigo, "previsao"] => await Granja.PrevisaoAsync(codigo),
                ["api", "alertas"] => await Granja.AlertasAsync(pedido.QueryString["abertos"] == "true"),
                ["api", "chamados"] => await Granja.ChamadosAsync(
                    Enum.TryParse<Causa>(pedido.QueryString["causa"], ignoreCase: true, out var c) ? c : null, pedido.QueryString["abertos"] == "true"),
                _ => null,
            };
            var loteNovo = partes is ["api", "galinheiros", var qual, "diagnostico" or "previsao"] && await Granja.GalinheiroAsync(qual, 7) is not null;
            resposta.StatusCode = corpo is not null ? 200 : loteNovo ? 204 : 404;
            resposta.ContentType = "application/json";
            if (corpo is not null) await JsonSerializer.SerializeAsync(resposta.OutputStream, corpo, corpo.GetType(), Json);
            resposta.Close();
        }
    }
}
