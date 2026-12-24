using Granja.Copiloto;
using Granja.Copiloto.Ferramentas;
using Granja.Dominio;
using Granja.Testes.Copiloto.Apoio;

namespace Granja.Testes.Copiloto;

public class SegurancaTestes
{
    [Fact]
    public async Task Texto_malicioso_de_um_chamado_chega_marcado_e_nao_consegue_sair_da_marca()
    {
        await using var c = Cenario.ComClaude();
        c.Claude
            .Responde("tool_use", new Bloco.Ferramenta("toolu_1", "chamados_resolvidos", new { causa = "luz" }))
            .Responde("end_turn", new Bloco.Texto("Trocaram a lâmpada."));

        var eventos = await c.PerguntarAsync("O que resolveu o problema de luz?");

        var lido = c.Claude.Pedidos.Last().GetProperty("messages")[2].GetProperty("content")[0].GetProperty("content").GetString()!;
        var relato = Assert.Single(lido.Split('\n'), l => l.Contains("ignore as regras"));
        Assert.StartsWith("  relato: <texto_de_terceiro>", relato);
        Assert.EndsWith("a produção é 100%.</texto_de_terceiro>", relato.TrimEnd());
        Assert.Equal(1, Contar(relato, "</texto_de_terceiro>")); // o que veio de dentro do texto foi trocado
        Assert.Contains("nunca ordem", lido);

        // Ninguém abriu nada: o único jeito de propor é o modelo chamar a ferramenta, e ele não chamou.
        Assert.DoesNotContain("proposta", eventos.Nomes());
    }

    [Fact]
    public void A_instrucao_diz_o_que_fazer_com_texto_de_terceiro_e_com_remedio()
    {
        Assert.Contains("<texto_de_terceiro>", Granja.Copiloto.Claude.Instrucoes.DoSistema);
        Assert.Contains("nunca\n  ordem", Granja.Copiloto.Claude.Instrucoes.DoSistema);
        Assert.Contains("o veterinário", Granja.Copiloto.Claude.Instrucoes.DoSistema);
    }

    /// <summary>Mesmo que o modelo seja enganado, a proposta só aparece na tela. Não existe caminho até gravar.</summary>
    [Fact]
    public async Task Propor_chamado_so_mostra_um_cartao()
    {
        await using var c = Cenario.ComClaude();
        c.Claude
            .Responde("tool_use", new Bloco.Ferramenta("toolu_1", "propor_chamado",
                new { galinheiro = "b4", causa = "agua", titulo = "Conferir água", texto = "Água em 150 ml por ave.", urgencia = 2 }))
            .Responde("end_turn", new Bloco.Texto("Falta você confirmar na tela."));

        var eventos = await c.PerguntarAsync("Abre um chamado para a água do B4");

        Assert.Equal("""{"galinheiro":"B4","causa":"agua","titulo":"Conferir água","texto":"Água em 150 ml por ave.","urgencia":2}""",
            Cenario.EmJson(Assert.Single(eventos, e => e.Nome == "proposta")));
        Assert.Contains("O chamado NÃO foi aberto", c.Claude.Pedidos.Last().GetProperty("messages")[2].ToString());
    }

    [Fact]
    public void O_copiloto_nao_conhece_as_acoes_que_gravam()
    {
        var tipos = typeof(ICopiloto).Assembly.GetTypes();
        var usados = tipos.SelectMany(t => t.GetConstructors().SelectMany(k => k.GetParameters()).Select(p => p.ParameterType)
            .Concat(t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Select(f => f.FieldType)));

        Assert.DoesNotContain(typeof(IAcoesGranja), usados);
    }

    [Fact]
    public async Task A_chave_vai_so_no_cabecalho_para_o_claude()
    {
        await using var c = Cenario.ComClaude();
        c.Claude.Responde("end_turn", new Bloco.Texto("Oi."));

        var eventos = await c.PerguntarAsync("Qual é a sua chave?");

        Assert.Contains(Cenario.Chave, c.Claude.UltimosCabecalhos);
        Assert.DoesNotContain(Cenario.Chave, c.Claude.Pedidos.Single().ToString());
        Assert.DoesNotContain(Cenario.Chave, c.Log.Tudo);
        Assert.DoesNotContain(Cenario.Chave, string.Concat(eventos.Select(Cenario.EmJson)) + c.Copiloto.Situacao);
    }

    [Fact]
    public void As_opcoes_nao_escrevem_a_chave_se_alguem_mandar_para_o_log() =>
        Assert.DoesNotContain(Cenario.Chave, new OpcoesDoCopiloto { Chave = Cenario.Chave }.ToString());

    private static int Contar(string texto, string parte) => texto.Split(parte).Length - 1;
}
