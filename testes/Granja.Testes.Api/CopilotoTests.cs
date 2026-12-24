using System.Net.Http.Json;
using Granja.Copiloto;
using Granja.Dominio;

namespace Granja.Testes.Api;

public class CopilotoTests
{
    [Fact]
    public async Task Eventos_chegam_em_ordem_no_formato_combinado()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using var servidor = new Servidor(banco);
        var dono = await servidor.DonoAsync();
        servidor.Copiloto.Eventos.Clear();
        servidor.Copiloto.Eventos.AddRange([
            EventoDoCopiloto.Ferramenta("ver_galinheiro", new { codigo = "B1" }),
            EventoDoCopiloto.Resultado("ver_galinheiro", "30 dias"),
            EventoDoCopiloto.Texto("Linha 1\nLinha 2"),
            EventoDoCopiloto.Proposta(new NovoChamado("B1", Causa.Agua, "Ver a linha", "Água caiu", 2)),
            EventoDoCopiloto.Fim(),
        ]);

        var resposta = await Perguntar(dono, "Por que o B1 caiu?");

        Assert.Equal("text/event-stream", resposta.Content.Headers.ContentType?.MediaType);
        Assert.Equal(
            """
            event: ferramenta
            data: {"nome":"ver_galinheiro","entrada":{"codigo":"B1"}}

            event: resultado
            data: {"nome":"ver_galinheiro","resumo":"30 dias"}

            event: texto
            data: {"t":"Linha 1\nLinha 2"}

            event: proposta
            data: {"galinheiro":"B1","causa":"agua","titulo":"Ver a linha","texto":"\u00C1gua caiu","urgencia":2}

            event: fim
            data: {}


            """.ReplaceLineEndings("\n"), await resposta.Content.ReadAsStringAsync());
        Assert.Equal(new MensagemDoCopiloto("pessoa", "Por que o B1 caiu?"), Assert.Single(servidor.Copiloto.Recebidas));
    }

    [Fact]
    public async Task Falha_no_meio_vira_evento_de_erro_sem_mostrar_detalhes()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using var servidor = new Servidor(banco);
        var dono = await servidor.DonoAsync();
        servidor.Copiloto.FalharNoFim = new InvalidOperationException("segredo interno");

        var texto = await (await Perguntar(dono, "oi")).Content.ReadAsStringAsync();

        Assert.EndsWith("event: erro\ndata: {\"mensagem\":\"O copiloto falhou. Tente de novo.\"}\n\n", texto);
        Assert.DoesNotContain("segredo", texto);
    }

    [Fact]
    public async Task Fechar_a_pagina_para_o_copiloto()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using var servidor = new Servidor(banco);
        var dono = await servidor.DonoAsync();
        servidor.Copiloto.NuncaTerminar = true;

        using (var resposta = await Perguntar(dono, "oi"))
        await using (var corpo = await resposta.Content.ReadAsStreamAsync())
        {
            using var leitor = new StreamReader(corpo);
            Assert.Equal("event: texto", await leitor.ReadLineAsync()); // o começo chega antes do fim da resposta
            await servidor.Copiloto.Pensando.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.False(servidor.Copiloto.Parou.Task.IsCompleted);
        }

        // Este copiloto só para se for cancelado.
        await servidor.Copiloto.Parou.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private static Task<HttpResponseMessage> Perguntar(HttpClient cliente, string texto)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, "/api/copiloto")
        {
            Content = JsonContent.Create(new { mensagens = new[] { new { papel = "pessoa", texto } } }),
        };
        return cliente.SendAsync(pedido, HttpCompletionOption.ResponseHeadersRead);
    }
}
