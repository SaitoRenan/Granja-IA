using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Granja.Copiloto.Ferramentas;
using Granja.Dominio;

namespace Granja.Mcp;

/// <summary>Lê a granja pela API, em vez de abrir o banco. Assim o servidor continua sendo o único dono dos dados.</summary>
internal sealed class GranjaPorHttp(HttpClient http) : IConsultaGranja
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public Task<ResumoGranja> ResumoAsync(CancellationToken ct = default) => ObrigatorioAsync<ResumoGranja>("api/granja", ct);

    public Task<DetalheGalinheiro?> GalinheiroAsync(string codigo, int dias, CancellationToken ct = default) =>
        LerAsync<DetalheGalinheiro>($"api/galinheiros/{Uri.EscapeDataString(codigo)}?dias={dias}", ct);

    public Task<Diagnostico?> DiagnosticoAsync(string codigo, CancellationToken ct = default) =>
        LerAsync<Diagnostico>($"api/galinheiros/{Uri.EscapeDataString(codigo)}/diagnostico", ct);

    public Task<Previsao?> PrevisaoAsync(string codigo, CancellationToken ct = default) =>
        LerAsync<Previsao>($"api/galinheiros/{Uri.EscapeDataString(codigo)}/previsao", ct);

    public Task<IReadOnlyList<AlertaVista>> AlertasAsync(bool soAbertos, CancellationToken ct = default) =>
        ObrigatorioAsync<IReadOnlyList<AlertaVista>>($"api/alertas?abertos={Texto(soAbertos)}", ct);

    public Task<IReadOnlyList<ChamadoVista>> ChamadosAsync(Causa? causa, bool soAbertos, CancellationToken ct = default) =>
        ObrigatorioAsync<IReadOnlyList<ChamadoVista>>(
            $"api/chamados?abertos={Texto(soAbertos)}" + (causa is { } c ? $"&causa={Escrita.Chave(c)}" : ""), ct);

    private static string Texto(bool valor) => valor ? "true" : "false";

    private async Task<T> ObrigatorioAsync<T>(string caminho, CancellationToken ct) where T : class =>
        await LerAsync<T>(caminho, ct) ??
        throw new ErroDeFerramentaException($"O endereço {http.BaseAddress} respondeu, mas não parece ser a Granja IA. Confira a variável GRANJA_URL.");

    /// <returns>Null quando a API responde 404 (o galinheiro não existe) ou 204 (o lote é novo demais para a rede opinar).</returns>
    private async Task<T?> LerAsync<T>(string caminho, CancellationToken ct) where T : class
    {
        try
        {
            using var resposta = await http.GetAsync(caminho, ct);
            if (resposta.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.NoContent) return null;
            resposta.EnsureSuccessStatusCode();
            return await resposta.Content.ReadFromJsonAsync<T>(Json, ct);
        }
        catch (HttpRequestException erro) when (erro.StatusCode is null)
        {
            // Sem código HTTP quer dizer que ninguém atendeu: o servidor está desligado.
            throw new ErroDeFerramentaException(
                $"A Granja IA está desligada: ninguém respondeu em {http.BaseAddress}. Peça para a pessoa abrir um terminal " +
                @"na pasta do projeto, rodar ""%USERPROFILE%\.dotnet\dotnet.exe"" run --project src\Granja.Api " +
                "e perguntar de novo.");
        }
    }
}
