using System.Collections.Concurrent;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Granja.Copiloto;
using Granja.Dominio;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Granja.Testes.Copiloto.Apoio;

/// <summary>Monta o copiloto do mesmo jeito que o servidor monta: por <c>AddCopiloto</c> e configuração.</summary>
internal sealed class Cenario : IAsyncDisposable
{
    /// <summary>Uma chave inventada. Os testes conferem que ela não aparece em lugar nenhum.</summary>
    public const string Chave = "chave-inventada-para-teste";

    /// <summary>O mesmo formato que a API usa ao mandar os eventos para a tela.</summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly ServiceProvider servicos;
    private int conexoes;

    private Cenario(GranjaDeExemplo granja, Dictionary<string, string?> configuracao)
    {
        // Sempre o servidor falso, em todo teste: assim nenhum consegue falar com a API de verdade.
        configuracao["Copiloto:Endereco"] = Claude.Endereco;

        // A API registra IConsultaGranja por requisição. Com ValidateScopes, guardar uma num singleton daria erro.
        servicos = new ServiceCollection()
            .AddLogging(l => l.SetMinimumLevel(LogLevel.Trace).AddProvider(Log))
            .AddScoped<IConsultaGranja>(_ => { Interlocked.Increment(ref conexoes); return granja; })
            .AddCopiloto(new ConfigurationBuilder().AddInMemoryCollection(configuracao).Build())
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    public ClaudeFalso Claude { get; } = new();
    public LogGuardado Log { get; } = new();

    /// <summary>Quantos escopos pediram a granja. Na API de verdade, cada um tem a própria conexão com o banco.</summary>
    public int Conexoes => conexoes;

    public ICopiloto Copiloto => servicos.GetRequiredService<ICopiloto>();

    public static Cenario ComClaude(GranjaDeExemplo? granja = null, params (string Campo, string Valor)[] extras)
    {
        var claude = new Dictionary<string, string?> { ["Copiloto:Chave"] = Chave };
        foreach (var (campo, valor) in extras) claude["Copiloto:" + campo] = valor;
        return new Cenario(granja ?? new GranjaDeExemplo(), claude);
    }

    public static Cenario SemChave() => new(new GranjaDeExemplo(), []);

    public static Cenario Com(params (string Campo, string Valor)[] configuracao) =>
        new(new GranjaDeExemplo(), configuracao.ToDictionary(c => c.Campo, c => (string?)c.Valor));

    public Task<List<EventoDoCopiloto>> PerguntarAsync(string pergunta, CancellationToken ct = default) =>
        ConversarAsync([new(MensagemDoCopiloto.Pessoa, pergunta)], ct);

    public async Task<List<EventoDoCopiloto>> ConversarAsync(IReadOnlyList<MensagemDoCopiloto> mensagens, CancellationToken ct = default)
    {
        var eventos = new List<EventoDoCopiloto>();
        await foreach (var evento in Copiloto.ResponderAsync(mensagens, ct)) eventos.Add(evento);
        return eventos;
    }

    public async ValueTask DisposeAsync()
    {
        await servicos.DisposeAsync();
        await Claude.DisposeAsync();
    }

    public static string EmJson(EventoDoCopiloto evento) => JsonSerializer.Serialize(evento.Dados, evento.Dados.GetType(), Json);
}

internal static class Eventos
{
    public static string Texto(this IEnumerable<EventoDoCopiloto> eventos) =>
        string.Concat(eventos.Select(e => e.Dados).OfType<DadosDeTexto>().Select(d => d.T));

    public static string? Erro(this IEnumerable<EventoDoCopiloto> eventos) =>
        eventos.Select(e => e.Dados).OfType<DadosDeErro>().SingleOrDefault()?.Mensagem;

    public static string[] Nomes(this IEnumerable<EventoDoCopiloto> eventos) => [.. eventos.Select(e => e.Nome)];
}

/// <summary>Guarda tudo o que foi para o log, com a exceção inteira, para procurar o que não devia estar lá.</summary>
internal sealed class LogGuardado : ILoggerProvider, ILogger
{
    private readonly ConcurrentQueue<string> linhas = new();

    public string Tudo => string.Join("\n", linhas);

    public ILogger CreateLogger(string categoria) => this;
    public IDisposable? BeginScope<TState>(TState estado) where TState : notnull => null;
    public bool IsEnabled(LogLevel nivel) => true;
    public void Dispose() { }

    public void Log<TState>(LogLevel nivel, EventId id, TState estado, Exception? erro, Func<TState, Exception?, string> formatar) =>
        linhas.Enqueue($"{nivel}: {formatar(estado, erro)} {erro}");
}
