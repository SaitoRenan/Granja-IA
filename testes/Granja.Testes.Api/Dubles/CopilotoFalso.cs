using System.Runtime.CompilerServices;
using Granja.Copiloto;

namespace Granja.Testes.Api.Dubles;

/// <summary>Manda os eventos que o teste escolher e guarda o que recebeu.</summary>
public sealed class CopilotoFalso : ICopiloto
{
    public SituacaoDoCopiloto Situacao { get; } = new(true, "local", null);

    public List<EventoDoCopiloto> Eventos { get; } = [EventoDoCopiloto.Texto("Oi."), EventoDoCopiloto.Fim()];
    public Exception? FalharNoFim { get; set; }
    public bool NuncaTerminar { get; set; }

    public IReadOnlyList<MensagemDoCopiloto> Recebidas { get; private set; } = [];

    /// <summary>Fica pronta quando os eventos acabaram e só um cancelamento faz ele parar.</summary>
    public TaskCompletionSource Pensando { get; } = new();

    /// <summary>Fica pronta quando a API para de ler a resposta, seja porque acabou ou porque a pessoa saiu.</summary>
    public TaskCompletionSource Parou { get; } = new();

    public async IAsyncEnumerable<EventoDoCopiloto> ResponderAsync(
        IReadOnlyList<MensagemDoCopiloto> mensagens, [EnumeratorCancellation] CancellationToken ct = default)
    {
        Recebidas = mensagens;
        try
        {
            foreach (var evento in Eventos)
            {
                await Task.Yield();
                yield return evento;
            }
            if (FalharNoFim is not null) throw FalharNoFim;
            if (!NuncaTerminar) yield break;
            Pensando.TrySetResult();
            await Task.Delay(Timeout.Infinite, ct);
        }
        finally
        {
            Parou.TrySetResult();
        }
    }
}
