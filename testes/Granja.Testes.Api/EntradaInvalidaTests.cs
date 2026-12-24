using System.Net.Http.Json;
using System.Text;

namespace Granja.Testes.Api;

public class EntradaInvalidaTests
{
    private static readonly string LetrasDemais = new('a', 2001);

    /// <summary>Rota, corpo, e o campo que a resposta tem de apontar.</summary>
    public static TheoryData<string, string, string> Pedidos => new()
    {
        { "/api/simulacao/avancar", "{}", "dias" },
        { "/api/simulacao/avancar", """{"dias":0}""", "dias" },
        { "/api/simulacao/avancar", """{"dias":31}""", "dias" },
        { "/api/simulacao/avancar", """{"dias":"muitos"}""", "dias" },
        { "/api/simulacao/avancar", """{"dias":""", "dias" },
        { "/api/simulacao/avancar", "", "" },
        { "/api/simulacao/problema", """{"galinheiro":"B1","causa":"praga","severidade":0.5}""", "causa" },
        { "/api/simulacao/problema", """{"galinheiro":"B1","causa":1,"severidade":0.5}""", "causa" },
        { "/api/simulacao/problema", """{"galinheiro":"B1","causa":"normal","severidade":0.5}""", "causa" },
        { "/api/simulacao/problema", """{"galinheiro":"B1","severidade":0.5}""", "causa" },
        { "/api/simulacao/problema", """{"galinheiro":"B1","causa":"agua","severidade":1.5}""", "severidade" },
        { "/api/simulacao/problema", """{"galinheiro":"B1","causa":"agua"}""", "severidade" },
        { "/api/simulacao/problema", """{"causa":"agua","severidade":0.5}""", "galinheiro" },
        { "/api/entrar", """{"usuario":"dono"}""", "senha" },
        { "/api/entrar", """{"usuario":" ","senha":"x"}""", "usuario" },
        { "/api/chamados", """{"galinheiro":"B1","urgencia":1}""", "titulo" },
        { "/api/chamados", """{"galinheiro":"B1","titulo":"x","urgencia":4}""", "urgencia" },
        { "/api/chamados", """{"galinheiro":"B1","titulo":"x"}""", "urgencia" },
        { "/api/chamados/1/resolver", """{"solucao":"  "}""", "solucao" },
        { "/api/alertas/1/retorno", "{}", "confirmado" },
        { "/api/alertas/1/retorno", """{"confirmado":true,"causaReal":"normal"}""", "causaReal" },
        { "/api/alertas/1/retorno", """{"confirmado":false,"causaReal":"agua"}""", "causaReal" },
        { "/api/copiloto", """{"mensagens":[]}""", "mensagens" },
        { "/api/copiloto", """{"mensagens":[null]}""", "mensagens" },
        { "/api/copiloto", """{"mensagens":[{"papel":"sistema","texto":"oi"}]}""", "mensagens[0].papel" },
        { "/api/copiloto", """{"mensagens":[{"papel":"copiloto","texto":"oi"}]}""", "mensagens" },
        { "/api/copiloto", $$"""{"mensagens":[{"papel":"pessoa","texto":"{{LetrasDemais}}"}]}""", "mensagens[0].texto" },
        { "/api/copiloto", $$"""{"mensagens":[{{string.Join(',', Enumerable.Repeat("""{"papel":"pessoa","texto":"oi"}""", 21))}}]}""", "mensagens" },
    };

    [Fact]
    public async Task Cada_pedido_errado_da_400_e_aponta_o_campo_em_portugues()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using var servidor = new Servidor(banco, new() { ["Limites:Copiloto"] = "1000", ["Limites:Entrar"] = "1000" });
        var dono = await servidor.DonoAsync();

        foreach (var linha in Pedidos)
        {
            var (rota, corpo, campo) = ((string)linha[0], (string)linha[1], (string)linha[2]);
            var resposta = await dono.PostAsync(rota, new StringContent(corpo, Encoding.UTF8, "application/json"));
            var texto = await resposta.Content.ReadAsStringAsync();
            Assert.True(resposta.StatusCode == HttpStatusCode.BadRequest, $"{rota} {corpo}: {(int)resposta.StatusCode} {texto}");
            Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);

            var problema = await resposta.CorpoAsync();
            Assert.Equal("Confira os dados.", (string?)problema["title"]);
            var erros = problema["errors"]!.AsObject();
            Assert.True(erros.ContainsKey(campo), $"{rota} {corpo}: faltou \"{campo}\" em {texto}");
            Assert.DoesNotContain(" field ", texto);
            Assert.DoesNotContain("could not", texto);
            Assert.False(string.IsNullOrWhiteSpace((string?)problema["detail"]));
        }
    }

    [Fact]
    public async Task Endereco_errado_e_galinheiro_que_nao_existe()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using var servidor = new Servidor(banco);
        var dono = await servidor.DonoAsync();

        await Conferir(dono.GetAsync("/api/galinheiros/Z9"), 404, "Esse galinheiro não existe.");
        await Conferir(dono.GetAsync("/api/galinheiros/Z9/diagnostico"), 404, "Esse galinheiro não existe.");
        await Conferir(dono.GetAsync("/api/galinheiros/Z9/previsao"), 404, "Esse galinheiro não existe.");
        await Conferir(dono.GetAsync("/api/galinheiros/B1?dias=6"), 400, "Peça de 7 a 180 dias.");
        await Conferir(dono.GetAsync("/api/galinheiros/B1?dias=181"), 400, "Peça de 7 a 180 dias.");
        await Conferir(dono.GetAsync("/api/galinheiros/B1?dias=dez"), 400, "Valor inválido.");
        await Conferir(dono.GetAsync("/api/chamados?causa=praga"), 400, "Valor inválido.");
        await Conferir(dono.GetAsync("/api/nada"), 404, null);
        await Conferir(dono.GetAsync("/api/entrar"), 405, null);
        await Conferir(dono.PostAsJsonAsync("/api/alertas/999/retorno", new { confirmado = false }), 404, "Esse alerta não existe.");
        await Conferir(dono.PostAsJsonAsync("/api/chamados/999/resolver", new { solucao = "x" }), 404, "Esse chamado não existe.");
        await Conferir(dono.PostAsJsonAsync("/api/chamados", new { galinheiro = "Z9", titulo = "x", urgencia = 1 }), 400, "Escolha um galinheiro da lista.");
        await Conferir(dono.PostAsJsonAsync("/api/simulacao/problema", new { galinheiro = "Z9", causa = "agua", severidade = 0.5 }), 400, "Escolha um galinheiro da lista.");
        await Conferir(dono.PostAsync("/api/simulacao/avancar", new StringContent("dias=1", Encoding.UTF8, "application/x-www-form-urlencoded")), 415, null);

        static async Task Conferir(Task<HttpResponseMessage> pedido, int status, string? detalhe)
        {
            var resposta = await pedido;
            Assert.Equal(status, (int)resposta.StatusCode);
            var problema = await resposta.CorpoAsync();
            Assert.Equal(status, (int)problema["status"]!);
            Assert.Equal(Granja.Api.Web.Erros.Titulo(status), (string?)problema["title"]);
            Assert.Equal(detalhe, (string?)problema["detail"]);
        }
    }
}
