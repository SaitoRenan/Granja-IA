using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Anthropic;
using Anthropic.Helpers;
using Anthropic.Models.Messages;
using Granja.Copiloto.Ferramentas;
using Granja.Dominio;
using Microsoft.Extensions.Logging;

namespace Granja.Copiloto.Claude;

/// <summary>
/// O laço de ferramentas: manda a conversa, o modelo pede ferramentas, o programa roda e devolve o resultado, e assim
/// até sair a resposta. Tem limite de voltas e de tokens, porque quem decide a próxima volta é o modelo.
/// </summary>
internal sealed class CopilotoClaude(
    AnthropicClient claude, OpcoesDoCopiloto opcoes, CaixaDeFerramentas caixa, ILogger<CopilotoClaude> log,
    Action<UsoDeTokens>? aoGastar = null) : ICopiloto
{
    private static readonly IReadOnlyList<ToolUnion> Ferramentas = [.. Catalogo.DoCopiloto.Select(ParaApi)];

    public SituacaoDoCopiloto Situacao => new(true, "claude", opcoes.Modelo);

    /// <summary>
    /// Um método com <c>yield</c> não pode devolver evento de dentro de um <c>catch</c>. Por isso o trabalho roda à
    /// parte e escreve em um canal, e aqui só se lê o canal. Se quem lê desistir, o trabalho é cancelado também.
    /// </summary>
    public async IAsyncEnumerable<EventoDoCopiloto> ResponderAsync(
        IReadOnlyList<MensagemDoCopiloto> mensagens, [EnumeratorCancellation] CancellationToken ct = default)
    {
        using var parar = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var canal = Channel.CreateUnbounded<EventoDoCopiloto>();
        var trabalho = TrabalharAsync(mensagens, canal.Writer, parar.Token);
        try
        {
            await foreach (var evento in canal.Reader.ReadAllAsync(parar.Token)) yield return evento;
        }
        finally
        {
            await parar.CancelAsync();
            await trabalho;
        }
    }

    private async Task TrabalharAsync(
        IReadOnlyList<MensagemDoCopiloto> recebidas, ChannelWriter<EventoDoCopiloto> saida, CancellationToken ct)
    {
        try
        {
            var (mensagens, erro) = Conversa.Preparar(recebidas);
            erro ??= await ConversarAsync([.. mensagens.Select(ParaApi)], saida, ct);
            saida.TryWrite(erro is null ? EventoDoCopiloto.Fim() : EventoDoCopiloto.Erro(erro));
            saida.Complete();
        }
        catch (Exception) when (ct.IsCancellationRequested)
        {
            saida.Complete(new OperationCanceledException(ct));
        }
        catch (Exception falha)
        {
            // O texto do erro vem de fora. Se um dia ele repetir a chave, ela não chega no log.
            log.LogWarning("O copiloto parou: {Erro}", ErroDaApi.ParaLog(falha).Replace(opcoes.Chave!, "(chave)"));
            saida.TryWrite(EventoDoCopiloto.Erro(ErroDaApi.ParaPessoa(falha)));
            saida.Complete();
        }
    }

    /// <returns>Null se terminou bem, ou a mensagem de erro para a pessoa.</returns>
    private async Task<string?> ConversarAsync(List<MessageParam> conversa, ChannelWriter<EventoDoCopiloto> saida, CancellationToken ct)
    {
        var tokensEscritos = 0L;
        var jaEscreveu = false;
        for (var volta = 1; volta <= opcoes.MaximoDeVoltas; volta++)
        {
            var pedido = MontarPedido(conversa, opcoes.MaximoDeTokens - tokensEscritos, ultima: volta == opcoes.MaximoDeVoltas);
            var (resposta, escreveu) = await ReceberAsync(pedido, saida, jaEscreveu, ct);
            jaEscreveu |= escreveu;
            tokensEscritos += resposta.Usage.OutputTokens;
            AnotarGasto(volta, resposta.Usage);

            // Só "tool_use" garante que as chamadas chegaram inteiras. Em qualquer outra parada, nenhuma roda.
            if (resposta.StopReason?.Raw() != "tool_use") return ErroDaParada(resposta.StopReason?.Raw());
            if (tokensEscritos >= opcoes.MaximoDeTokens) return ErroDaParada("max_tokens");

            // A resposta volta inteira e sem mudança: a API confere a assinatura do que o modelo pensou.
            conversa.Add(new AssistantMessageParam { Content = resposta.Content.Select(b => new ContentBlockParam(b.Json)).ToList() });
            conversa.Add(new UserMessageParam { Content = await RodarFerramentasAsync(resposta, saida, ct) });
        }
        return "A pergunta precisou de passos demais. Tente perguntar de um galinheiro por vez.";
    }

    private MessageCreateParams MontarPedido(List<MessageParam> conversa, long tokens, bool ultima) => new()
    {
        Model = opcoes.Modelo,
        MaxTokens = tokens,
        OutputConfig = new OutputConfig { Effort = opcoes.Esforco },
        // Dois pontos de cache. O primeiro guarda ferramentas e instrução, iguais em toda pergunta. O segundo
        // (automático) guarda a conversa, que é reenviada inteira a cada volta.
        System = new List<TextBlockParam> { new() { Text = Instrucoes.DoSistema, CacheControl = new CacheControlEphemeral() } },
        CacheControl = new CacheControlEphemeral(),
        Tools = [.. Ferramentas],
        // Na última volta o modelo perde as ferramentas e é obrigado a responder com o que já leu.
        ToolChoice = ultima ? new ToolChoiceNone() : new ToolChoiceAuto(),
        Messages = [.. conversa],
    };

    /// <summary>Entrega o texto conforme chega e devolve a resposta montada no fim.</summary>
    private async Task<(Message Resposta, bool Escreveu)> ReceberAsync(
        MessageCreateParams pedido, ChannelWriter<EventoDoCopiloto> saida, bool jaEscreveu, CancellationToken ct)
    {
        var montador = new MessageContentAggregator();
        var escreveu = false;
        await foreach (var evento in claude.Messages.CreateStreaming(pedido, ct).CollectAsync(montador).WithCancellation(ct))
        {
            if (!evento.TryPickContentBlockDelta(out var delta) || !delta.Delta.TryPickText(out var texto)) continue;
            // O texto de antes e o de depois das ferramentas são parágrafos diferentes.
            if (jaEscreveu && !escreveu) saida.TryWrite(EventoDoCopiloto.Texto("\n\n"));
            saida.TryWrite(EventoDoCopiloto.Texto(texto.Text));
            escreveu = true;
        }
        return (montador.Message(), escreveu);
    }

    /// <summary>Roda ao mesmo tempo tudo o que o modelo pediu junto e devolve os resultados em uma mensagem só.</summary>
    private async Task<List<ContentBlockParam>> RodarFerramentasAsync(
        Message resposta, ChannelWriter<EventoDoCopiloto> saida, CancellationToken ct)
    {
        var chamadas = resposta.Content.Select(b => b.Value).OfType<ToolUseBlock>().ToList();
        foreach (var c in chamadas) saida.TryWrite(EventoDoCopiloto.Ferramenta(c.Name, c.Input));

        var respostas = await Task.WhenAll(chamadas.Select(c => caixa.ExecutarAsync(Catalogo.DoCopiloto, c.Name, c.Input, ct)));

        var resultados = new List<ContentBlockParam>();
        foreach (var (chamada, r) in chamadas.Zip(respostas))
        {
            saida.TryWrite(EventoDoCopiloto.Resultado(chamada.Name, r.Resumo));
            if (r.Dados is NovoChamado proposta) saida.TryWrite(EventoDoCopiloto.Proposta(proposta));
            resultados.Add(new ToolResultBlockParam { ToolUseID = chamada.ID, Content = r.Texto, IsError = r.Erro });
        }
        return resultados;
    }

    private static string? ErroDaParada(string? motivo) => motivo switch
    {
        "end_turn" or "stop_sequence" => null,
        "max_tokens" or "model_context_window_exceeded" =>
            "A resposta ficou grande demais e foi cortada. Tente uma pergunta mais curta.",
        "refusal" =>
            "O filtro de segurança do Claude parou esta resposta. Desconsidere o que apareceu e tente perguntar de outro jeito.",
        _ => "A resposta veio incompleta. Desconsidere o que apareceu e pergunte de novo.",
    };

    private void AnotarGasto(int volta, Usage uso)
    {
        var gasto = new UsoDeTokens(uso.InputTokens, uso.CacheCreationInputTokens ?? 0, uso.CacheReadInputTokens ?? 0, uso.OutputTokens);
        log.LogInformation("Copiloto, volta {Volta}: {Uso}", volta, gasto);
        aoGastar?.Invoke(gasto);
    }

    private static MessageParam ParaApi(MensagemDoCopiloto m) => m.Papel == MensagemDoCopiloto.Pessoa
        ? new UserMessageParam { Content = m.Texto }
        : new AssistantMessageParam { Content = m.Texto };

    private static ToolUnion ParaApi(Ferramenta f) => new(new Tool
    {
        Name = f.Nome,
        Description = f.Descricao,
        Strict = true,
        InputSchema = new InputSchema(f.Esquema.EnumerateObject().ToDictionary(p => p.Name, p => p.Value)),
    });
}

/// <summary>Quanto uma volta gastou. Ler do cache é muito mais barato que ler de novo, por isso vem separado.</summary>
public sealed record UsoDeTokens(long Entrada, long GravadosNoCache, long LidosDoCache, long Saida);
