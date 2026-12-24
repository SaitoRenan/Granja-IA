using Granja.Dominio;
using Granja.Inteligencia;
using static Granja.Testes.Inteligencia.Ajuda;

namespace Granja.Testes.Inteligencia;

public class ConselhosTestes
{
    private static Avaliacao Avaliacao(double risco, Causa causa) => new("B4", Inicio, risco, causa, []);

    [Theory]
    [InlineData(Causa.Agua, "Água")]
    [InlineData(Causa.Calor, "Calor")]
    [InlineData(Causa.Doenca, "Aves")]
    [InlineData(Causa.Racao, "Ração")]
    [InlineData(Causa.Luz, "Luz")]
    [InlineData(Causa.Acaro, "Ácaro")]
    public void O_primeiro_item_e_sempre_o_da_causa_provavel(Causa causa, string comeco) =>
        Assert.StartsWith(comeco, Conselhos.OQueConferir(causa, Calmo().Dias)[0]);

    [Fact]
    public void Sem_problema_nao_ha_o_que_conferir() => Assert.Empty(Conselhos.OQueConferir(Causa.Normal, Calmo().Dias));

    [Fact]
    public void Dez_por_cento_de_mortes_em_3_dias_e_emergencia_mesmo_que_a_rede_diga_que_esta_normal()
    {
        // 3.600 aves: 360 mortes em 3 dias é 10%.
        static IReadOnlyList<DiaDoGalinheiro> Mortes(int porDia) => Calmo(28, (i, d) => i >= 25 ? d with { Mortas = porDia } : d).Dias;
        Assert.Contains("defesa agropecuária", Conselhos.OQueConferir(Causa.Normal, Mortes(120))[0]);
        Assert.Empty(Conselhos.OQueConferir(Causa.Normal, Mortes(119)));

        var doenca = Conselhos.OQueConferir(Causa.Doenca, Mortes(120));
        Assert.Equal(doenca.Distinct(), doenca);
    }

    [Fact]
    public void Explicacao_junta_risco_causa_e_as_provas_que_sairam_do_normal()
    {
        Achado[] achados = [new("Água 18% abaixo do normal nos últimos 2 dias", true), new("Mortes perto do normal: 1 nos últimos 3 dias", false), new("Ração 9% abaixo do normal no último dia", true)];
        Assert.Equal(
            "Risco de 82% no B4, parecido com falta de água: água 18% abaixo do normal nos últimos 2 dias; ração 9% abaixo do normal no último dia.",
            Conselhos.Explicar(Avaliacao(0.82, Causa.Agua), achados));
        Assert.Equal(
            "Risco de 99% no B4, parecido com problema de luz: nenhuma medida sozinha explica, foi o conjunto que mudou.",
            Conselhos.Explicar(Avaliacao(0.9999, Causa.Luz), []));
        Assert.Equal("Os números do B4 estão dentro do esperado (risco de 1%).", Conselhos.Explicar(Avaliacao(0.0001, Causa.Normal), []));
    }
}
