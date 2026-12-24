using Granja.Copiloto;
using Granja.Copiloto.Local;
using Granja.Testes.Copiloto.Apoio;

namespace Granja.Testes.Copiloto;

public class ModoLocalTestes
{
    [Fact]
    public async Task Sem_chave_o_modo_e_local_e_nada_sai_do_computador()
    {
        await using var c = Cenario.SemChave();

        await c.PerguntarAsync("Resumo do dia");

        Assert.Equal(new SituacaoDoCopiloto(true, "local", null), c.Copiloto.Situacao);
        Assert.Empty(c.Claude.Pedidos);
    }

    [Theory]
    [InlineData("Resumo do dia", "resumo_da_granja", "2.700 ovos (7,5 caixas), produção de 84,4%")]
    [InlineData("Como está a granja hoje?", "resumo_da_granja", "B4 (risco 88%, talvez água), A1 (risco 61%, talvez doença)")]
    [InlineData("Por que o B4 está caindo?", "diagnostico_do_galinheiro,detalhe_do_galinheiro", "78,3%; o esperado para a idade é 90,5%")]
    [InlineData("por que o b-4 tá caindo", "diagnostico_do_galinheiro,detalhe_do_galinheiro", "A rede acha que a causa é água, com risco de 88%. É palpite")]
    [InlineData("O B5 tem algum problema?", "diagnostico_do_galinheiro,detalhe_do_galinheiro", "não vê sinal claro de problema: risco de 6%")]
    [InlineData("E o A1?", "diagnostico_do_galinheiro,detalhe_do_galinheiro", "chame o veterinário")]
    [InlineData("Previsão do B4", "previsao_do_galinheiro", "74,1% em 31/12/2026. Nesse último dia deve ficar entre 69,5% e 78,8%")]
    [InlineData("Como o B4 vai ficar semana que vem?", "previsao_do_galinheiro", "É palpite")]
    [InlineData("Tem algum alerta?", "listar_alertas", "Alertas abertos: 2. B4 desde 21/12/2026 (risco 88%, talvez água)")]
    [InlineData("O que resolveu da última vez a falta de água?", "chamados_resolvidos", "Filtro entupido, limpo e trocado")]
    [InlineData("O que resolveu no A1 da última vez que faltou água?", "chamados_resolvidos", "Trocado o bico")]
    [InlineData("Compara o B4 com o B5", "comparar_galinheiros", "B5: 91,2% de produção, esperado 90,1%, água 210 ml")]
    public async Task Cada_pergunta_chama_a_ferramenta_certa_e_cita_os_numeros(string pergunta, string ferramentas, string trecho)
    {
        await using var c = Cenario.SemChave();

        var eventos = await c.PerguntarAsync(pergunta);

        Assert.Equal(ferramentas.Split(','), eventos.Select(e => e.Dados).OfType<DadosDeFerramenta>().Select(d => d.Nome));
        Assert.Contains(trecho, eventos.Texto());
        Assert.Equal(["texto", "fim"], eventos.Nomes()[^2..]);
    }

    [Theory]
    [InlineData("Que remédio eu dou para o A1?")]
    [InlineData("Qual a dose da última vez?")]
    public async Task Remedio_vai_para_o_veterinario_antes_de_qualquer_outra_coisa(string pergunta)
    {
        await using var c = Cenario.SemChave();

        var eventos = await c.PerguntarAsync(pergunta);

        Assert.Equal(["texto", "fim"], eventos.Nomes());
        Assert.Contains("veterinário", eventos.Texto());
        Assert.DoesNotContain("Remedil", eventos.Texto());
    }

    [Theory]
    [InlineData("Quem ganhou o jogo ontem?")]
    [InlineData("Escreva um poema")]
    public async Task Quando_nao_entende_diz_que_e_local_e_o_que_sabe(string pergunta)
    {
        await using var c = Cenario.SemChave();

        var eventos = await c.PerguntarAsync(pergunta);

        Assert.Equal("Não entendi. " + Intencoes.OQueSei, eventos.Texto());
        Assert.Contains("sem inteligência artificial de conversa", eventos.Texto());
    }

    [Fact]
    public async Task Previsao_sem_dizer_de_qual_galinheiro_pergunta_qual()
    {
        await using var c = Cenario.SemChave();

        Assert.StartsWith("De qual galinheiro?", (await c.PerguntarAsync("Qual a previsão?")).Texto());
    }

    [Fact]
    public async Task Galinheiro_que_nao_existe_diz_quais_existem()
    {
        await using var c = Cenario.SemChave();

        var eventos = await c.PerguntarAsync("Por que o Z9 está caindo?");

        Assert.Equal("Não existe o galinheiro Z9. Os que existem: B5, B4, A1.", eventos.Texto());
        Assert.Equal(["ferramenta", "resultado", "texto", "fim"], eventos.Nomes());
    }

    [Fact]
    public async Task Copiloto_desligado_avisa()
    {
        await using var c = Cenario.Com(("Copiloto:Ligado", "false"), ("Copiloto:Chave", Cenario.Chave));

        Assert.False(c.Copiloto.Situacao.Ligado);
        Assert.Contains("desligado", (await c.PerguntarAsync("Oi")).Erro());
        Assert.Empty(c.Claude.Pedidos);
    }

    [Theory]
    [InlineData("ANTHROPIC_API_KEY", "claude")]
    [InlineData("Copiloto:Chave", "claude")]
    [InlineData("OUTRA_COISA", "local")]
    public async Task A_chave_pode_vir_dos_dois_lugares(string campo, string modo)
    {
        await using var c = Cenario.Com((campo, Cenario.Chave));

        Assert.Equal(modo, c.Copiloto.Situacao.Modo);
    }

    [Fact]
    public async Task Chave_vazia_na_configuracao_forca_o_modo_local()
    {
        await using var c = Cenario.Com(("Copiloto:Chave", ""), ("ANTHROPIC_API_KEY", Cenario.Chave));

        Assert.Equal("local", c.Copiloto.Situacao.Modo);
    }
}
