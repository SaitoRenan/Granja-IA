using Granja.Dominio;

namespace Granja.Testes.Dominio;

public class JanelaDoModeloTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 24);

    private static HistoricoDoGalinheiro Historico(params DiaDoGalinheiro[] dias) => new("B4", Linhagem.Vermelha, dias);

    private static DiaDoGalinheiro DiaCompleto(DateOnly dia) => new(dia, 30, 3500, 2880, 180, 1, 385, 740, 31.5, 22.5);

    [Fact]
    public void O_dia_avaliado_e_a_ultima_linha_e_segue_a_ordem_combinada()
    {
        var janela = JanelaDoModelo.Montar(Historico(DiaCompleto(Hoje)), Hoje);

        var ultima = janela[^JanelaDoModelo.Canais..];
        Assert.Equal([2880f, 180f, 1f, 385f, 740f, 31.5f, 22.5f, 3500f, 30f, 95.75f], ultima);
    }

    [Fact]
    public void Dia_que_nao_existe_vira_NaN_na_linha_inteira()
    {
        var janela = JanelaDoModelo.Montar(Historico(DiaCompleto(Hoje)), Hoje);

        Assert.All(janela[..^JanelaDoModelo.Canais], n => Assert.True(float.IsNaN(n)));
    }

    [Fact]
    public void Medida_que_nao_foi_lancada_vira_NaN_e_o_resto_do_dia_continua()
    {
        var semAgua = DiaCompleto(Hoje) with { AguaL = null };

        var ultima = JanelaDoModelo.Montar(Historico(semAgua), Hoje)[^JanelaDoModelo.Canais..];

        Assert.True(float.IsNaN(ultima[4]));
        Assert.Equal(385f, ultima[3]);
    }

    [Fact]
    public void Dias_fora_dos_28_nao_entram_nem_para_tras_nem_para_a_frente()
    {
        var velho = DiaCompleto(Hoje.AddDays(-28));
        var amanha = DiaCompleto(Hoje.AddDays(1));

        var janela = JanelaDoModelo.Montar(Historico(velho, amanha), Hoje);

        Assert.All(janela, n => Assert.True(float.IsNaN(n)));
    }

    [Fact]
    public void Os_nomes_dos_canais_batem_com_o_tamanho_da_linha() =>
        Assert.Equal(JanelaDoModelo.Canais, JanelaDoModelo.Nomes.Count);
}
