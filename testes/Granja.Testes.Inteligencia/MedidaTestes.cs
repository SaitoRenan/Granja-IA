using Granja.Dominio;
using Granja.Inteligencia;
using static Granja.Testes.Inteligencia.Ajuda;

namespace Granja.Testes.Inteligencia;

public class MedidaTestes
{
    private const int Racao = 3, Agua = 4, Aves = 7;

    private static Medida Pegar(string nome) => Medida.Todas.Single(m => m.Nome == nome);

    private static string Olhar(string nome, HistoricoDoGalinheiro h) => Pegar(nome).Olhar(Janela(h)).Texto;

    private static float Ler(float[] janela, int dia, int canal) => janela[dia * JanelaDoModelo.Canais + canal];

    [Fact]
    public void Dia_faltando_e_campo_vazio_viram_NaN_na_janela()
    {
        var completo = Calmo(28, (i, d) => i == 20 ? d with { AguaL = null } : d);
        // O dia 10 nem linha tem.
        var h = completo with { Dias = [.. completo.Dias.Where((_, i) => i != 10)] };
        var janela = Janela(h);

        for (var canal = 0; canal < JanelaDoModelo.Canais; canal++) Assert.True(float.IsNaN(Ler(janela, 10, canal)));
        Assert.True(float.IsNaN(Ler(janela, 20, Agua)));
        Assert.Equal(396, Ler(janela, 20, Racao));
        Assert.Equal(JanelaDoModelo.Canais + 1, janela.Count(float.IsNaN));
    }

    [Fact]
    public void Lote_novo_fica_com_o_comeco_da_janela_em_branco()
    {
        var janela = Janela(Calmo(dias: 4));
        Assert.All(Enumerable.Range(0, 24), dia => Assert.True(float.IsNaN(Ler(janela, dia, Aves))));
        Assert.All(Enumerable.Range(24, 4), dia => Assert.Equal(3600, Ler(janela, dia, Aves)));
    }

    [Fact]
    public void Voltar_ao_normal_usa_o_consumo_por_ave_e_so_mexe_na_medida()
    {
        // 220 ml por ave antes. Nos últimos 7 dias há 3.000 aves bebendo metade, e um dia sem lançamento.
        var janela = Janela(Calmo(28, (i, d) => i < 21 ? d : d with { AvesVivas = 3000, AguaL = i == 25 ? null : 330 }));
        var normal = Pegar("Água").VoltarAoNormal(janela);

        Assert.Equal(660, Ler(normal, 27, Agua), 0.01);
        Assert.True(float.IsNaN(Ler(normal, 25, Agua)), "O que ninguém anotou continua em branco.");
        for (var i = 0; i < janela.Length; i++)
            if (i % JanelaDoModelo.Canais != Agua || i / JanelaDoModelo.Canais < 21) Assert.Equal(janela[i], normal[i]);
    }

    [Fact]
    public void Zero_a_mais_na_digitacao_nao_muda_o_normal()
    {
        var janela = Janela(Calmo(28, (i, d) => i == 5 ? d with { AguaL = 7920 } : d));
        Assert.Equal(0.22, Medida.Normal(janela, Agua)!.Value, 6);
    }

    [Fact]
    public void Contagem_de_ovos_usa_a_media_porque_anda_em_degraus()
    {
        // Um dia 9 caixas, no outro 8: o normal é 8,5 caixas para 3.600 aves, 85%. A mediana diria 90% ou 80%.
        var janela = Janela(Calmo(28, (i, d) => d with { Ovos = i % 2 == 0 ? 3240 : 2880 }));
        Assert.Equal(0.85, Medida.Normal(janela, 0)!.Value, 0.003);
    }

    [Theory]
    [InlineData(1, "Água 18% abaixo do normal no último dia")]
    [InlineData(2, "Água 18% abaixo do normal nos últimos 2 dias")]
    [InlineData(5, "Água 18% abaixo do normal nos últimos 5 dias")]
    public void Agua_diz_quanto_e_ha_quantos_dias(int dias, string texto) =>
        Assert.Equal(texto, Olhar("Água", Calmo(28, (i, d) => i >= 28 - dias ? d with { AguaL = 792 * 0.82 } : d)));

    [Fact]
    public void Cada_medida_diz_o_que_mudou()
    {
        var h = Calmo(28, (i, d) => i < 25
            ? d with { Sujos = i % 2 == 0 ? 180 : 0 }
            : d with { Ovos = 2520, Sujos = 360, Mortas = 4, RacaoKg = 396 * 1.12, Tmax = 35.5 });

        // 2.520 de 3.600 é 70%; antes eram 90%.
        Assert.Equal("Produção de 70,0% nos últimos 3 dias, 20,0 pontos abaixo do normal", Olhar("Produção", h));
        Assert.Equal("12 mortes nos últimos 3 dias; o normal aqui é menos de 1", Olhar("Mortes", h));
        Assert.Equal("Ração 12% acima do normal nos últimos 3 dias", Olhar("Ração", h));
        Assert.Equal("Temperatura 6,5 °C acima do normal nos últimos 3 dias, com máxima de 35,5 °C", Olhar("Temperatura", h));
        // Semana: 360 (dias 22 e 24) + 1.080 sujos em 4 x 3.240 + 3 x 2.520 ovos = 7,0%. Antes: 11 dias de 180 em 21 x 3.240 = 2,9%.
        Assert.Equal("Ovos sujos em 7,0% na semana; o normal aqui é 2,9%", Olhar("Sujos", h));
    }

    [Fact]
    public void Diferenca_para_o_lado_bom_e_dita_mas_nao_serve_de_prova()
    {
        // 9 caixas viram 9,5: 95%, 5 pontos a mais. Sujos somem e o tempo esfria.
        var h = Calmo(28, (i, d) => i < 21 ? d with { Sujos = 180 } : d with { Ovos = 3420, Tmax = 24 });
        foreach (var (nome, trecho) in new[] { ("Produção", "5,0 pontos acima"), ("Sujos", "0,0% na semana"), ("Temperatura", "5,0 °C abaixo") })
        {
            var achado = Pegar(nome).Olhar(Janela(h));
            Assert.Contains(trecho, achado.Texto);
            Assert.False(achado.Preocupa, nome);
        }
        Assert.True(Pegar("Produção").Olhar(Janela(Calmo(28, (i, d) => i < 21 ? d : d with { Ovos = 2880 }))).Preocupa);
    }

    [Fact]
    public void Sem_mudanca_sem_lancamento_e_sem_historia_tem_texto_proprio()
    {
        Assert.Equal("Água perto do normal: 220 ml por ave", Olhar("Água", Calmo()));
        Assert.Equal("Água sem lançamento nos últimos 7 dias", Olhar("Água", Calmo(28, (_, d) => d with { AguaL = null })));
        Assert.Equal("Água: 220 ml por ave. Ainda há poucos dias para saber o normal", Olhar("Água", Calmo(dias: 5)));
        foreach (var m in Medida.Todas)
        {
            Assert.False(m.Olhar(Janela(Calmo())).Preocupa, m.Nome);
            Assert.False(m.Olhar(Janela(Calmo(dias: 1))).Preocupa, m.Nome);
        }
    }
}
