using System.Text.Json;
using Granja.Copiloto;
using Granja.Dominio;
using Granja.Testes.Copiloto.Apoio;

namespace Granja.Testes.Copiloto;

public class LacoDeFerramentasTestes
{
    private static readonly Bloco Diagnostico = new Bloco.Ferramenta("toolu_1", "diagnostico_do_galinheiro", new { galinheiro = "B4" });
    private static readonly Bloco Detalhe = new Bloco.Ferramenta("toolu_2", "detalhe_do_galinheiro", new { galinheiro = "B4", dias = 14 });

    [Fact]
    public async Task Le_as_ferramentas_e_responde_com_os_eventos_na_ordem()
    {
        await using var c = Cenario.ComClaude();
        c.Claude
            .Responde("tool_use", new Bloco.Pensamento("assinatura-1"), new Bloco.Texto("Vou olhar o B4."), Diagnostico, Detalhe)
            .Responde("end_turn", new Bloco.Texto("A água do B4 caiu para 150 ml por ave."));

        var eventos = await c.PerguntarAsync("Por que o B4 está caindo?");

        Assert.Equal(["texto", "ferramenta", "ferramenta", "resultado", "resultado", "texto", "fim"], SemRepetirTexto(eventos));
        Assert.Equal("Vou olhar o B4.\n\nA água do B4 caiu para 150 ml por ave.", eventos.Texto());
        Assert.Equal("""{"nome":"diagnostico_do_galinheiro","entrada":{"galinheiro":"B4"}}""",
            Cenario.EmJson(eventos.First(e => e.Nome == "ferramenta")));
        Assert.Equal("""{"nome":"diagnostico_do_galinheiro","resumo":"B4: risco 88%, talvez água"}""",
            Cenario.EmJson(eventos.First(e => e.Nome == "resultado")));
    }

    [Fact]
    public async Task Os_resultados_voltam_em_uma_mensagem_so_e_a_resposta_anterior_volta_inteira()
    {
        await using var c = Cenario.ComClaude();
        c.Claude
            .Responde("tool_use", new Bloco.Pensamento("assinatura-1"), Diagnostico, Detalhe)
            .Responde("end_turn", new Bloco.Texto("Pronto."));

        await c.PerguntarAsync("Por que o B4 está caindo?");

        var mensagens = c.Claude.Pedidos.Last().GetProperty("messages");
        Assert.Equal(["user", "assistant", "user"], mensagens.EnumerateArray().Select(m => m.GetProperty("role").GetString()!));

        var anterior = mensagens[1].GetProperty("content");
        Assert.Equal(["thinking", "tool_use", "tool_use"], Tipos(anterior));
        Assert.Equal("assinatura-1", anterior[0].GetProperty("signature").GetString());

        var resultados = mensagens[2].GetProperty("content");
        Assert.Equal(["tool_result", "tool_result"], Tipos(resultados));
        Assert.Equal(["toolu_1", "toolu_2"], resultados.EnumerateArray().Select(r => r.GetProperty("tool_use_id").GetString()!));
        Assert.Contains("Risco de problema: 88%", resultados[0].ToString());
        Assert.Contains("água (ml por ave): 150 | 210", resultados[1].ToString());
    }

    [Fact]
    public async Task Duas_ferramentas_pedidas_juntas_rodam_ao_mesmo_tempo_e_cada_uma_com_a_sua_conexao()
    {
        var granja = new GranjaQueEspera(chamadas: 2);
        await using var c = Cenario.ComClaude(granja);
        c.Claude.Responde("tool_use", Diagnostico, Detalhe).Responde("end_turn", new Bloco.Texto("Pronto."));

        // Cada chamada só termina depois que a outra começou. Uma por vez, isto nunca acabaria.
        var eventos = await c.PerguntarAsync("Por que o B4 está caindo?").WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal("fim", eventos[^1].Nome);
        Assert.True(granja.EstiveramJuntas);
        Assert.Equal(2, c.Conexoes);
    }

    [Fact]
    public async Task Erro_de_ferramenta_volta_marcado_para_o_modelo_corrigir()
    {
        await using var c = Cenario.ComClaude();
        c.Claude
            .Responde("tool_use", new Bloco.Ferramenta("toolu_1", "previsao_do_galinheiro", new { galinheiro = "Z9" }))
            .Responde("end_turn", new Bloco.Texto("O Z9 não existe."));

        var eventos = await c.PerguntarAsync("Como vai ficar o Z9?");

        var resultado = c.Claude.Pedidos.Last().GetProperty("messages")[2].GetProperty("content")[0];
        Assert.True(resultado.GetProperty("is_error").GetBoolean());
        Assert.Contains("Não existe o galinheiro Z9. Os que existem: B5, B4, A1.", resultado.ToString());
        Assert.Equal("fim", eventos[^1].Nome);
    }

    [Fact]
    public async Task Ferramenta_que_quebra_nao_derruba_a_conversa_nem_mostra_o_erro_interno()
    {
        await using var c = Cenario.ComClaude(new GranjaQuebrada());
        c.Claude.Responde("tool_use", Diagnostico).Responde("end_turn", new Bloco.Texto("Não consegui ler."));

        var eventos = await c.PerguntarAsync("Por que o B4 está caindo?");

        var resultado = c.Claude.Pedidos.Last().GetProperty("messages")[2].ToString();
        Assert.Contains("Não consegui ler os dados da granja agora.", resultado);
        Assert.DoesNotContain("tabela", resultado);
        Assert.Contains("tabela Lancamentos", c.Log.Tudo); // quem cuida do servidor precisa ver
        Assert.Equal("fim", eventos[^1].Nome);
    }

    [Fact]
    public async Task Na_ultima_volta_o_modelo_perde_as_ferramentas_e_o_laco_para()
    {
        await using var c = Cenario.ComClaude(null, ("MaximoDeVoltas", "3"));
        c.Claude.Responde("tool_use", Diagnostico).Responde("tool_use", Diagnostico).Responde("tool_use", Diagnostico);

        var eventos = await c.PerguntarAsync("Por que o B4 está caindo?");

        Assert.Equal(["auto", "auto", "none"], c.Claude.Pedidos.Select(p => p.GetProperty("tool_choice").GetProperty("type").GetString()!));
        Assert.Contains("passos demais", eventos.Erro());
        Assert.Equal("erro", eventos[^1].Nome);
    }

    [Fact]
    public async Task O_limite_de_tokens_vale_para_a_pergunta_inteira()
    {
        await using var c = Cenario.ComClaude(null, ("MaximoDeTokens", "120")); // cada resposta falsa escreve 50
        c.Claude.Responde("tool_use", Diagnostico).Responde("tool_use", Diagnostico).Responde("tool_use", Diagnostico);

        var eventos = await c.PerguntarAsync("Por que o B4 está caindo?");

        Assert.Equal([120, 70, 20], c.Claude.Pedidos.Select(p => p.GetProperty("max_tokens").GetInt32()));
        Assert.Contains("cortada", eventos.Erro());
    }

    [Theory]
    [InlineData("max_tokens", "cortada")]
    [InlineData("refusal", "filtro de segurança")]
    [InlineData("schema_enforcement_failed", "incompleta")]
    [InlineData("um_motivo_novo", "incompleta")]
    public async Task Ferramenta_pedida_em_uma_resposta_que_parou_por_outro_motivo_nao_roda(string parada, string mensagem)
    {
        await using var c = Cenario.ComClaude();
        c.Claude.Responde(parada, new Bloco.Texto("Vou"), Diagnostico);

        var eventos = await c.PerguntarAsync("Por que o B4 está caindo?");

        Assert.DoesNotContain("ferramenta", eventos.Nomes());
        Assert.Contains(mensagem, eventos.Erro());
        Assert.Single(c.Claude.Pedidos);
    }

    [Fact]
    public async Task Cancelar_fecha_a_conexao_com_o_claude()
    {
        await using var c = Cenario.ComClaude();
        c.Claude.NuncaTermina();
        using var pessoa = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var evento in c.Copiloto.ResponderAsync([new("pessoa", "Oi")], pessoa.Token))
                if (evento.Nome == "texto") await pessoa.CancelAsync();
        });

        await c.Claude.ClienteDesistiu.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Parar_de_ler_no_meio_tambem_fecha_a_conexao()
    {
        await using var c = Cenario.ComClaude();
        c.Claude.NuncaTermina();

        await foreach (var _ in c.Copiloto.ResponderAsync([new("pessoa", "Oi")])) break;

        await c.Claude.ClienteDesistiu.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task O_pedido_segue_a_documentacao_e_o_comeco_dele_nunca_muda()
    {
        await using var c = Cenario.ComClaude();
        c.Claude.Responde("end_turn", new Bloco.Texto("Oi.")).Responde("end_turn", new Bloco.Texto("Oi."));

        await c.PerguntarAsync("Oi");
        await c.PerguntarAsync("Como foi o dia?");

        var (um, dois) = (c.Claude.Pedidos.First(), c.Claude.Pedidos.Last());
        Assert.Equal(OpcoesDoCopiloto.ModeloPadrao, um.GetProperty("model").GetString());
        Assert.Equal("medium", um.GetProperty("output_config").GetProperty("effort").GetString());
        Assert.False(um.TryGetProperty("temperature", out _));
        Assert.Equal("ephemeral", um.GetProperty("system")[0].GetProperty("cache_control").GetProperty("type").GetString());
        Assert.Equal("ephemeral", um.GetProperty("cache_control").GetProperty("type").GetString());
        Assert.All(um.GetProperty("tools").EnumerateArray(), t => Assert.True(t.GetProperty("strict").GetBoolean()));

        // O cache só vale se ferramentas e instrução forem idênticas de uma pergunta para a outra.
        Assert.Equal(um.GetProperty("tools").ToString(), dois.GetProperty("tools").ToString());
        Assert.Equal(um.GetProperty("system").ToString(), dois.GetProperty("system").ToString());
    }

    [Fact]
    public async Task A_conversa_anterior_vai_junto_e_mensagem_vazia_nao()
    {
        await using var c = Cenario.ComClaude();
        c.Claude.Responde("end_turn", new Bloco.Texto("78,3%."));

        await c.ConversarAsync([new("copiloto", "Oi!"), new("pessoa", "Como está o B4?"), new("copiloto", ""), new("pessoa", "E a produção?")]);

        var mensagens = c.Claude.Pedidos.Single().GetProperty("messages");
        Assert.Equal(["Como está o B4?", "E a produção?"], mensagens.EnumerateArray().Select(m => m.GetProperty("content").GetString()!));
    }

    [Theory]
    [InlineData("sistema", "Oi", "papel")]
    [InlineData("copiloto", "Oi", "Escreva uma pergunta")]
    [InlineData("pessoa", "   ", "Escreva uma pergunta")]
    public async Task Conversa_invalida_nem_chega_no_claude(string papel, string texto, string mensagem)
    {
        await using var c = Cenario.ComClaude();

        var eventos = await c.ConversarAsync([new(papel, texto)]);

        Assert.Contains(mensagem, eventos.Erro());
        Assert.Empty(c.Claude.Pedidos);
    }

    private static string[] Tipos(JsonElement conteudo) => [.. conteudo.EnumerateArray().Select(b => b.GetProperty("type").GetString()!)];

    /// <summary>O texto chega em vários pedaços; para conferir a ordem, pedaços seguidos contam como um.</summary>
    private static List<string> SemRepetirTexto(List<EventoDoCopiloto> eventos)
    {
        var nomes = new List<string>();
        foreach (var nome in eventos.Nomes())
            if (nome != "texto" || nomes.LastOrDefault() != "texto") nomes.Add(nome);
        return nomes;
    }

    private sealed class GranjaQueEspera(int chamadas) : GranjaDeExemplo
    {
        private readonly TaskCompletionSource todas = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int faltam = chamadas;

        public bool EstiveramJuntas => todas.Task.IsCompletedSuccessfully;

        public override async Task<Diagnostico?> DiagnosticoAsync(string codigo, CancellationToken ct = default)
        {
            await EsperarAsOutrasAsync();
            return await base.DiagnosticoAsync(codigo, ct);
        }

        public override async Task<DetalheGalinheiro?> GalinheiroAsync(string codigo, int dias, CancellationToken ct = default)
        {
            await EsperarAsOutrasAsync();
            return await base.GalinheiroAsync(codigo, dias, ct);
        }

        private Task EsperarAsOutrasAsync()
        {
            if (Interlocked.Decrement(ref faltam) == 0) todas.SetResult();
            return todas.Task;
        }
    }

    private sealed class GranjaQuebrada : GranjaDeExemplo
    {
        public override Task<Diagnostico?> DiagnosticoAsync(string codigo, CancellationToken ct = default) =>
            throw new InvalidOperationException("não achei a tabela Lancamentos");
    }
}
