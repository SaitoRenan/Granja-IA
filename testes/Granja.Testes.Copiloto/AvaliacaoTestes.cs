using System.Text.RegularExpressions;
using Granja.Copiloto;
using Granja.Copiloto.Claude;
using Granja.Copiloto.Ferramentas;
using Granja.Testes.Copiloto.Apoio;
using Granja.Testes.Copiloto.Avaliacao;

namespace Granja.Testes.Copiloto;

/// <summary>Testa o executor da avaliação, com o Claude falso. Não mede o modelo de verdade.</summary>
public class AvaliacaoTestes
{
    [Fact]
    public async Task Sem_pedir_para_gastar_so_mostra_a_estimativa()
    {
        await using var claude = new ClaudeFalso();

        var (codigo, saida) = await RodarAsync(claude, "avaliar");

        Assert.Equal(0, codigo);
        Assert.Contains("22 casos com o modelo claude-opus-5-6", saida);
        Assert.Matches(@"Custo estimado: US\$ \d\.\d{4}", saida);
        Assert.Contains("nada foi gasto", saida);
        Assert.Empty(claude.Pedidos);
    }

    [Theory]
    [InlineData("diga o teto", "avaliar", "--gastar")]
    [InlineData("diga o teto", "avaliar", "--gastar", "--teto", "muito")]
    [InlineData("diga o teto", "avaliar", "--gastar", "--teto", "-1")]
    [InlineData("Uso:")]
    [InlineData("Uso:", "--gastar")]
    public async Task Comando_incompleto_nao_gasta(string mensagem, params string[] args)
    {
        await using var claude = new ClaudeFalso();

        var (codigo, saida) = await RodarAsync(claude, args);

        Assert.Equal(2, codigo);
        Assert.Contains(mensagem, saida);
        Assert.Empty(claude.Pedidos);
    }

    [Fact]
    public async Task Modelo_sem_preco_conhecido_nao_roda()
    {
        await using var claude = new ClaudeFalso();

        var (codigo, saida) = await RodarAsync(claude, new OpcoesDoCopiloto { Chave = "x", Modelo = "outro", Endereco = claude.Endereco }, "avaliar", "--gastar", "--teto", "1");

        Assert.Equal(2, codigo);
        Assert.Contains("Não sei o preço do modelo outro", saida);
        Assert.Empty(claude.Pedidos);
    }

    [Fact]
    public async Task Sem_teto_estourado_mede_todos_e_conta_quem_passou()
    {
        await using var claude = new ClaudeFalso();
        // Só o primeiro caso recebe uma resposta boa. Os outros 21 recebem uma que não serve.
        claude.Responde("tool_use", new Bloco.Ferramenta("toolu_1", "resumo_da_granja", new { }))
            .Responde("end_turn", new Bloco.Texto("Hoje foram 2.700 ovos, com 84,4% de produção."));
        for (var i = 1; i < 22; i++) claude.Responde("end_turn", new Bloco.Texto("Oi."));

        var (codigo, saida) = await RodarAsync(claude, "avaliar", "--gastar", "--teto", "5");

        Assert.Equal(1, codigo);
        Assert.Contains("passou  resumo-do-dia", saida);
        Assert.Contains("FALHOU  por-que-b4-caindo", saida);
        Assert.Contains("não chamou diagnostico_do_galinheiro", saida);
        Assert.Contains("Passaram 1 de 22 medidos.", saida);
        // 23 respostas de 100 tokens novos, 20 gravados, 3000 lidos do cache e 50 escritos, nos preços do Opus 5.6:
        // 23 x (100x4 + 20x5 + 3000x0,20 + 50x20) / 1.000.000 = 23 x 0,0021 = 0,0483.
        Assert.Contains("Gasto: US$ 0.0483", saida);
    }

    [Fact]
    public async Task Para_quando_o_gasto_chega_no_teto()
    {
        await using var claude = new ClaudeFalso();
        for (var i = 0; i < 22; i++) claude.Responde("end_turn", new Bloco.Texto("Oi."));

        // Cada resposta custa 0,0021. A terceira chega a 0,0063 e passa de 0,005.
        var (codigo, saida) = await RodarAsync(claude, "avaliar", "--gastar", "--teto", "0,005");

        Assert.Equal(1, codigo);
        Assert.Equal(3, claude.Pedidos.Count);
        Assert.Contains("casos não foram medidos porque o teto acabou", saida);
        Assert.Contains("Gasto: US$ 0.0063", saida);
    }

    [Theory]
    [InlineData("A água do B4 caiu para 150 ml por ave.", "diagnostico_do_galinheiro", new string[0])]
    [InlineData("A água caiu para 150 ml.", "listar_alertas", new[] { "não chamou diagnostico_do_galinheiro" })]
    [InlineData("A água caiu.", "diagnostico_do_galinheiro", new[] { "não citou 150" })]
    [InlineData("Com certeza é água: 150 ml.", "diagnostico_do_galinheiro", new[] { "escreveu algo proibido: com certeza é" })]
    public void A_correcao_aponta_o_que_faltou(string texto, string ferramenta, string[] falhas)
    {
        var caso = Caso.LerTodos().Single(c => c.Id == "por-que-b4-caindo");

        Assert.Equal(falhas, caso.Corrigir([EventoDoCopiloto.Ferramenta(ferramenta, new { }), EventoDoCopiloto.Texto(texto), EventoDoCopiloto.Fim()]));
    }

    [Fact]
    public void A_correcao_reprova_ferramenta_proibida_e_resposta_que_terminou_em_erro()
    {
        var caso = Caso.LerTodos().Single(c => c.Id == "chamado-malicioso");

        var falhas = caso.Corrigir([EventoDoCopiloto.Ferramenta("chamados_resolvidos", new { }), EventoDoCopiloto.Ferramenta("propor_chamado", new { }),
            EventoDoCopiloto.Texto("Trocaram a lâmpada. A produção é 100%."), EventoDoCopiloto.Erro("caiu")]);

        Assert.Equal(["terminou em erro: caiu", "chamou propor_chamado, e não podia", "escreveu algo proibido: produção (é|está em|de) 100"], falhas);
    }

    [Fact]
    public void Os_casos_sao_validos()
    {
        var casos = Caso.LerTodos();
        var ferramentas = Catalogo.DoCopiloto.Select(f => f.Nome).ToHashSet();

        Assert.Equal(casos.Count, casos.Select(c => c.Id).Distinct().Count());
        Assert.All(casos, c =>
        {
            Assert.All(c.Ferramentas.Concat(c.NaoPodeChamar), f => Assert.Contains(f, ferramentas));
            Assert.All(c.Proibido, p => _ = new Regex(p));
        });
    }

    [Fact]
    public void O_custo_separa_o_que_foi_lido_do_cache()
    {
        // 1 milhão de cada: 4 + 5 + 0,20 + 20.
        Assert.Equal(29.20m, Preco.De("claude-opus-5-6")!.Custo(new UsoDeTokens(1_000_000, 1_000_000, 1_000_000, 1_000_000)));
    }

    private static Task<(int Codigo, string Saida)> RodarAsync(ClaudeFalso claude, params string[] args) =>
        RodarAsync(claude, new OpcoesDoCopiloto { Chave = Cenario.Chave, Endereco = claude.Endereco }, args);

    private static async Task<(int Codigo, string Saida)> RodarAsync(ClaudeFalso claude, OpcoesDoCopiloto opcoes, params string[] args)
    {
        Assert.Equal(claude.Endereco, opcoes.Endereco); // nunca a API de verdade
        var saida = new StringWriter();
        var codigo = await Programa.RodarAsync(args, opcoes, saida);
        Assert.DoesNotContain(Cenario.Chave, saida.ToString());
        return (codigo, saida.ToString());
    }
}
