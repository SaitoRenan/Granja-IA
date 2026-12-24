using System.Runtime.CompilerServices;
using System.Text.Json;
using Granja.Copiloto.Ferramentas;

namespace Granja.Copiloto.Local;

/// <summary>
/// O copiloto sem chave da API. Reconhece poucas perguntas por palavra, chama as mesmas ferramentas e responde com
/// frases prontas. Quando não entende, diz o que sabe responder em vez de improvisar.
/// </summary>
internal sealed class CopilotoLocal(CaixaDeFerramentas caixa) : ICopiloto
{
    public SituacaoDoCopiloto Situacao => new(true, "local", null);

    public async IAsyncEnumerable<EventoDoCopiloto> ResponderAsync(
        IReadOnlyList<MensagemDoCopiloto> recebidas, [EnumeratorCancellation] CancellationToken ct = default)
    {
        var (mensagens, erro) = Conversa.Preparar(recebidas);
        if (erro is not null)
        {
            yield return EventoDoCopiloto.Erro(erro);
            yield break;
        }

        var plano = Intencoes.Planejar(mensagens[^1].Texto);
        var lidas = new List<RespostaDaFerramenta>();
        foreach (var (nome, campos) in plano.Chamadas)
        {
            var entrada = campos.ToDictionary(c => c.Key, c => JsonSerializer.SerializeToElement(c.Value));
            yield return EventoDoCopiloto.Ferramenta(nome, entrada);
            var resposta = await caixa.ExecutarAsync(Catalogo.Leitura, nome, entrada, ct);
            yield return EventoDoCopiloto.Resultado(nome, resposta.Resumo);
            lidas.Add(resposta);
            if (resposta.Erro) break;
        }

        // O erro de uma ferramenta já é uma frase para a pessoa, como "Não existe o galinheiro Z9".
        yield return EventoDoCopiloto.Texto(lidas.Find(r => r.Erro)?.Texto ?? plano.Frase(lidas));
        yield return EventoDoCopiloto.Fim();
    }
}
