using Granja.Copiloto.Claude;
using Granja.Testes.Copiloto.Apoio;

namespace Granja.Testes.Copiloto;

public class ErrosDaApiTestes
{
    [Theory]
    [InlineData(401, "authentication_error", "chave", 1)]
    [InlineData(403, "permission_error", "chave", 1)]
    [InlineData(402, "billing_error", "sem crédito", 1)]
    [InlineData(404, "not_found_error", "modelo", 1)]
    [InlineData(400, "invalid_request_error", "falta de crédito", 1)]
    [InlineData(429, "rate_limit_error", "Espere um minuto", 3)] // o SDK tenta de novo duas vezes antes de desistir
    [InlineData(500, "api_error", "fora do ar", 3)]
    [InlineData(529, "overloaded_error", "sobrecarregado", 3)]
    public async Task Cada_erro_vira_uma_mensagem_que_a_pessoa_entende(int status, string tipo, string mensagem, int tentativas)
    {
        await using var c = Cenario.ComClaude();
        c.Claude.Falha(status, tipo, vezes: 5);

        var eventos = await c.PerguntarAsync("Como foi o dia?");

        Assert.Equal(["erro"], eventos.Nomes());
        Assert.Contains(mensagem, eventos.Erro());
        Assert.DoesNotContain("internal english message", eventos.Erro());
        Assert.Equal(tentativas, c.Claude.Pedidos.Count);
        Assert.Contains($"{tipo} (HTTP {status}, pedido req_teste): internal english message for (chave)", c.Log.Tudo);
        Assert.DoesNotContain(Cenario.Chave, c.Log.Tudo + eventos.Erro());
    }

    [Fact]
    public async Task Sobrecarga_que_passa_nao_chega_a_aparecer_para_a_pessoa()
    {
        await using var c = Cenario.ComClaude();
        c.Claude.Falha(529, "overloaded_error").Responde("end_turn", new Bloco.Texto("Tudo bem."));

        var eventos = await c.PerguntarAsync("Como foi o dia?");

        Assert.Equal("Tudo bem.", eventos.Texto());
        Assert.Equal("fim", eventos[^1].Nome);
    }

    [Fact]
    public async Task Erro_no_meio_da_resposta_tambem_avisa()
    {
        await using var c = Cenario.ComClaude();
        c.Claude.FalhaNoMeio("overloaded_error");

        var eventos = await c.PerguntarAsync("Como foi o dia?");

        Assert.Equal("Vou olhar", eventos.Texto());
        Assert.Contains("sobrecarregado", eventos.Erro());
        Assert.Equal("erro", eventos[^1].Nome);
    }

    [Fact]
    public async Task Sem_internet_a_mensagem_fala_de_internet()
    {
        await using var c = Cenario.ComClaude();
        await c.Claude.DisposeAsync(); // ninguém atende na porta

        var eventos = await c.PerguntarAsync("Como foi o dia?");

        Assert.Contains("internet", eventos.Erro());
        Assert.DoesNotContain(Cenario.Chave, c.Log.Tudo + eventos.Erro());
    }

    [Fact]
    public void Defeito_do_proprio_programa_nao_vira_problema_de_internet()
    {
        var defeito = new InvalidOperationException("detalhe interno");

        Assert.DoesNotContain("internet", ErroDaApi.ParaPessoa(defeito));
        Assert.DoesNotContain("detalhe interno", ErroDaApi.ParaPessoa(defeito));
        Assert.Contains("detalhe interno", ErroDaApi.ParaLog(defeito));
    }
}
