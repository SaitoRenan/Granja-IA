using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Granja.Testes.Copiloto.Apoio;

/// <summary>O que o Claude falso devolve dentro de uma resposta.</summary>
internal abstract record Bloco
{
    public sealed record Texto(string Conteudo) : Bloco;
    public sealed record Pensamento(string Assinatura) : Bloco;
    public sealed record Ferramenta(string Id, string Nome, object Entrada) : Bloco;
}

/// <summary>
/// Um servidor no lugar da API do Claude. Responde o que o teste combinou, na ordem, no formato de streaming da
/// documentação, e guarda o que recebeu. Nenhum teste fala com a API de verdade.
/// </summary>
internal sealed class ClaudeFalso : ServidorHttp
{
    private readonly ConcurrentQueue<Func<HttpListenerResponse, Task>> combinadas = new();
    private readonly TaskCompletionSource desistiu = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>O corpo de cada pedido.</summary>
    public ConcurrentQueue<JsonElement> Pedidos { get; } = new();

    /// <summary>Cabeçalhos do último pedido, para conferir a chave.</summary>
    public string UltimosCabecalhos { get; private set; } = "";

    /// <summary>Termina quando o cliente fecha a conexão no meio da resposta.</summary>
    public Task ClienteDesistiu => desistiu.Task;

    public ClaudeFalso Responde(string parada, params Bloco[] blocos) => Combinar(async resposta =>
    {
        await ComecarAsync(resposta);
        for (var i = 0; i < blocos.Length; i++)
            foreach (var (nome, dados) in Eventos(i, blocos[i])) await EscreverAsync(resposta, nome, dados);
        await EscreverAsync(resposta, "message_delta", new
        {
            type = "message_delta", delta = new { stop_reason = parada, stop_sequence = (string?)null }, usage = new { output_tokens = 50 },
        });
        await EscreverAsync(resposta, "message_stop", new { type = "message_stop" });
        resposta.Close();
    });

    /// <summary>Um erro antes de a resposta começar, com o código HTTP. O texto repete a chave, para provar que ela não vaza.</summary>
    public ClaudeFalso Falha(int status, string tipo, int vezes = 1)
    {
        for (var i = 0; i < vezes; i++)
            Combinar(async resposta =>
            {
                resposta.StatusCode = status;
                resposta.ContentType = "application/json";
                resposta.Headers["request-id"] = "req_teste";
                await resposta.OutputStream.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(
                    new { type = "error", error = new { type = tipo, message = $"internal english message for {Cenario.Chave}" } }));
                resposta.Close();
            });
        return this;
    }

    /// <summary>Um erro no meio: o código 200 já foi, então ele vem como evento.</summary>
    public ClaudeFalso FalhaNoMeio(string tipo) => Combinar(async resposta =>
    {
        await ComecarAsync(resposta);
        foreach (var (nome, dados) in Eventos(0, new Bloco.Texto("Vou olhar"))) await EscreverAsync(resposta, nome, dados);
        await EscreverAsync(resposta, "error", new { type = "error", error = new { type = tipo, message = "Overloaded" } });
        resposta.Close();
    });

    /// <summary>Começa a responder e nunca termina, até o cliente desistir.</summary>
    public ClaudeFalso NuncaTermina() => Combinar(async resposta =>
    {
        try
        {
            await ComecarAsync(resposta);
            await EscreverAsync(resposta, "content_block_start", new { type = "content_block_start", index = 0, content_block = new { type = "text", text = "" } });
            await EscreverAsync(resposta, "content_block_delta", new { type = "content_block_delta", index = 0, delta = new { type = "text_delta", text = "Olhando" } });
            while (true)
            {
                await EscreverAsync(resposta, "ping", new { type = "ping" });
                await Task.Delay(20);
            }
        }
        catch (Exception erro) when (erro is HttpListenerException or IOException or ObjectDisposedException)
        {
            desistiu.TrySetResult();
        }
    });

    protected override async Task ResponderAsync(HttpListenerContext contexto)
    {
        UltimosCabecalhos = contexto.Request.Headers.ToString() ?? "";
        Pedidos.Enqueue((await JsonDocument.ParseAsync(contexto.Request.InputStream)).RootElement);
        if (combinadas.TryDequeue(out var responder)) await responder(contexto.Response);
        else { contexto.Response.StatusCode = 418; contexto.Response.Close(); } // o teste não combinou resposta para este pedido
    }

    private ClaudeFalso Combinar(Func<HttpListenerResponse, Task> resposta)
    {
        combinadas.Enqueue(resposta);
        return this;
    }

    private static Task ComecarAsync(HttpListenerResponse resposta)
    {
        resposta.ContentType = "text/event-stream; charset=utf-8";
        resposta.SendChunked = true;
        return EscreverAsync(resposta, "message_start", new
        {
            type = "message_start",
            message = new
            {
                id = "msg_teste", type = "message", role = "assistant", model = "claude-teste", content = Array.Empty<object>(),
                stop_reason = (string?)null, stop_sequence = (string?)null,
                usage = new { input_tokens = 100, cache_creation_input_tokens = 20, cache_read_input_tokens = 3000, output_tokens = 1 },
            },
        });
    }

    private static IEnumerable<(string Nome, object Dados)> Eventos(int i, Bloco bloco)
    {
        object inicio = bloco switch
        {
            Bloco.Texto => new { type = "text", text = "" },
            Bloco.Pensamento => new { type = "thinking", thinking = "", signature = "" },
            Bloco.Ferramenta f => new { type = "tool_use", id = f.Id, name = f.Nome, input = new { } },
            _ => throw new NotSupportedException(),
        };
        yield return ("content_block_start", new { type = "content_block_start", index = i, content_block = inicio });

        // Os pedaços são pequenos de propósito: o JSON da ferramenta chega cortado em qualquer lugar.
        IEnumerable<object> pedacos = bloco switch
        {
            Bloco.Texto t => t.Conteudo.Chunk(9).Select(p => (object)new { type = "text_delta", text = new string(p) }),
            Bloco.Pensamento p => [new { type = "signature_delta", signature = p.Assinatura }],
            Bloco.Ferramenta f => JsonSerializer.Serialize(f.Entrada).Chunk(7).Select(p => (object)new { type = "input_json_delta", partial_json = new string(p) }),
            _ => [],
        };
        foreach (var delta in pedacos) yield return ("content_block_delta", new { type = "content_block_delta", index = i, delta });
        yield return ("content_block_stop", new { type = "content_block_stop", index = i });
    }

    private static async Task EscreverAsync(HttpListenerResponse resposta, string nome, object dados)
    {
        await resposta.OutputStream.WriteAsync(Encoding.UTF8.GetBytes($"event: {nome}\ndata: {JsonSerializer.Serialize(dados)}\n\n"));
        await resposta.OutputStream.FlushAsync();
    }
}
