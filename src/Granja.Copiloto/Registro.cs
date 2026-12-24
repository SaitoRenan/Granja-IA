using System.Runtime.CompilerServices;
using Anthropic;
using Anthropic.Core;
using Granja.Copiloto.Claude;
using Granja.Copiloto.Ferramentas;
using Granja.Copiloto.Local;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Granja.Copiloto;

public static class Registro
{
    /// <summary>
    /// Escolhe o copiloto pela configuração: com chave usa o Claude, sem chave usa o modo local. Os três podem ser
    /// singleton porque nenhum guarda <c>IConsultaGranja</c>: cada chamada de ferramenta abre o próprio escopo.
    /// </summary>
    public static IServiceCollection AddCopiloto(this IServiceCollection servicos, IConfiguration configuracao)
    {
        var opcoes = OpcoesDoCopiloto.Ler(configuracao);
        servicos.AddSingleton<CaixaDeFerramentas>();
        if (!opcoes.Ligado) return servicos.AddSingleton<ICopiloto, CopilotoDesligado>();
        if (opcoes.Chave is null) return servicos.AddSingleton<ICopiloto, CopilotoLocal>();

        return servicos.AddSingleton<ICopiloto>(s => new CopilotoClaude(
            CriarCliente(opcoes), opcoes, s.GetRequiredService<CaixaDeFerramentas>(),
            s.GetRequiredService<ILogger<CopilotoClaude>>()));
    }

    /// <summary>O SDK já tenta de novo sozinho (2 vezes) quando a API responde 429, 529 ou outro erro passageiro.</summary>
    internal static AnthropicClient CriarCliente(OpcoesDoCopiloto opcoes) => new()
    {
        ApiKey = opcoes.Chave,
        BaseUrl = opcoes.Endereco ?? EnvironmentUrl.Production,
        Timeout = TimeSpan.FromMinutes(2),
        StreamIdleTimeout = TimeSpan.FromMinutes(1),
    };
}

/// <summary>Quando <c>Copiloto:Ligado</c> é false.</summary>
internal sealed class CopilotoDesligado : ICopiloto
{
    public SituacaoDoCopiloto Situacao => new(false, "local", null);

    public async IAsyncEnumerable<EventoDoCopiloto> ResponderAsync(
        IReadOnlyList<MensagemDoCopiloto> mensagens, [EnumeratorCancellation] CancellationToken ct = default)
    {
        await Task.CompletedTask;
        yield return EventoDoCopiloto.Erro("O copiloto está desligado na configuração do servidor.");
    }
}
