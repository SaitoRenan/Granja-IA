using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Granja.Api.Banco;
using Granja.Copiloto;
using Granja.Dominio;
using Granja.Testes.Api.Dubles;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Granja.Testes.Api;

/// <summary>
/// O servidor inteiro ligado na memória, com o Program.cs de verdade e um banco de verdade. Por padrão a simulação, a rede
/// e o copiloto são dublês: 3 galinheiros (B1, B2 e B3) e 30 dias de história.
/// </summary>
public sealed class Servidor(BancoDeTeste banco, Dictionary<string, string>? configuracao = null) : WebApplicationFactory<Program>
{
    public static readonly DateOnly Inicio = new(2026, 1, 1);
    public const int DiasDeHistoria = 30;

    /// <summary>O último dia da história, com que a granja começa.</summary>
    public static readonly DateOnly PrimeiroHoje = Inicio.AddDays(DiasDeHistoria - 1);

    public InteligenciaFalsa Inteligencia { get; } = new();
    public CopilotoFalso Copiloto { get; } = new();
    public ConcurrentQueue<string> Logs { get; } = [];
    public string Ambiente { get; init; } = "Development";
    public bool SimuladorDeVerdade { get; init; }
    public bool RedeDeVerdade { get; init; }

    /// <summary>Quantas vezes a granja foi montada do zero. Só conta com a simulação falsa.</summary>
    public int SimulacoesCriadas => _simulacoesCriadas;
    private int _simulacoesCriadas;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Ambiente);
        var valores = new Dictionary<string, string>
        {
            ["Simulacao:Semente"] = "7",
            ["Simulacao:Inicio"] = Inicio.ToString("yyyy-MM-dd"),
            ["Simulacao:Galinheiros"] = "3",
            ["Simulacao:DiasDeHistoria"] = $"{DiasDeHistoria}",
            ["Limites:Simulacao"] = "1000",
        };
        foreach (var (chave, valor) in banco.Configuracao.Concat(configuracao ?? [])) valores[chave] = valor;
        foreach (var (chave, valor) in valores) builder.UseSetting(chave, valor);

        builder.ConfigureTestServices(s =>
        {
            if (!RedeDeVerdade) s.AddSingleton<IInteligencia>(Inteligencia);
            s.AddScoped<ICopiloto>(_ => Copiloto);
            if (!SimuladorDeVerdade) s.AddSingleton<Func<ConfiguracaoDaSimulacao, ISimulacao>>(c =>
            {
                Interlocked.Increment(ref _simulacoesCriadas);
                return new SimulacaoFalsa(c);
            });
            s.AddSingleton<ILoggerProvider>(new GuardaLogs(Logs));
        });
    }

    /// <summary>Um navegador já com o login do dono.</summary>
    public async Task<HttpClient> DonoAsync()
    {
        var cliente = CreateClient();
        var resposta = await cliente.PostAsJsonAsync("/api/entrar", new { usuario = "dono", senha = "granja-demo" });
        resposta.EnsureSuccessStatusCode();
        return cliente;
    }

    /// <summary>Mexe direto no banco, sem passar pela API.</summary>
    public async Task<T> NoBancoAsync<T>(Func<GranjaContexto, Task<T>> acao)
    {
        await using var escopo = Services.CreateAsyncScope();
        return await acao(escopo.ServiceProvider.GetRequiredService<GranjaContexto>());
    }

    private sealed class GuardaLogs(ConcurrentQueue<string> linhas) : ILoggerProvider, ILogger
    {
        public ILogger CreateLogger(string categoria) => this;
        public IDisposable? BeginScope<T>(T estado) where T : notnull => null;
        public bool IsEnabled(LogLevel nivel) => true;
        public void Log<T>(LogLevel nivel, EventId id, T estado, Exception? erro, Func<T, Exception?, string> formatar) =>
            linhas.Enqueue(formatar(estado, erro));
        public void Dispose() { }
    }
}

public static class ClienteExtensoes
{
    public static async Task<JsonNode> LerAsync(this HttpClient cliente, string rota)
    {
        var resposta = await cliente.GetAsync(rota);
        Assert.True(resposta.IsSuccessStatusCode, $"GET {rota}: {(int)resposta.StatusCode} {await resposta.Content.ReadAsStringAsync()}");
        return JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!;
    }

    public static async Task<JsonNode> CorpoAsync(this HttpResponseMessage resposta) =>
        JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!;

    public static async Task<JsonNode> AvancarAsync(this HttpClient cliente, int dias)
    {
        var resposta = await cliente.PostAsJsonAsync("/api/simulacao/avancar", new { dias });
        Assert.True(resposta.IsSuccessStatusCode, await resposta.Content.ReadAsStringAsync());
        return await resposta.CorpoAsync();
    }

    public static async Task CausarAsync(this HttpClient cliente, string galinheiro, string causa, double severidade = 0.8)
    {
        var resposta = await cliente.PostAsJsonAsync("/api/simulacao/problema", new { galinheiro, causa, severidade });
        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
    }
}
