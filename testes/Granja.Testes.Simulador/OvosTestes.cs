using Granja.Dominio;
using Granja.Simulador;
using static Granja.Testes.Simulador.Ajuda;

namespace Granja.Testes.Simulador;

public class OvosTestes
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Todo_dia_o_que_foi_botado_e_igual_ao_lancado_mais_a_sobra(int semente)
    {
        var granja = Montar(semente, problemas: true, mundo: SemErroDeAnotacao);
        var b1 = granja.Abrir("B1");
        int botados = 0, lancados = 0, sujosBotados = 0, sujosLancados = 0;

        for (var i = 0; i < 200; i++)
        {
            var dia = granja.AvancarDia()[0].Dia;
            botados += b1.Ultimo!.Limpos + b1.Ultimo.Sujos;
            sujosBotados += b1.Ultimo.Sujos;
            lancados += dia.Ovos!.Value;
            sujosLancados += dia.Sujos!.Value;

            Assert.Equal(botados, lancados + b1.Caderno.Ovos.SobraLimpos + b1.Caderno.Ovos.SobraSujos);
            Assert.Equal(sujosBotados, sujosLancados + b1.Caderno.Ovos.SobraSujos);
        }
        Assert.True(botados > 200 * 1000, "Sem ovos a conta acima não prova nada.");
    }

    [Fact]
    public void So_caixa_cheia_e_lancada_e_os_sujos_em_meia_caixa()
    {
        foreach (var x in Avancar(Montar(5, 20, problemas: true), 60).Where(x => x.Dia.Ovos is not null))
        {
            Assert.Equal(0, (x.Dia.Ovos - x.Dia.Sujos) % Contas.OvosPorCaixa);
            Assert.Equal(0, x.Dia.Sujos % (Contas.OvosPorCaixa / 2));
        }
    }

    [Fact]
    public void Contagem_atrasada_empurra_as_caixas_para_o_dia_seguinte()
    {
        var contagem = new ContagemDeOvos();
        // 3.000 limpos, 1.000 sem contar: cabem 5 caixas nos 2.000 (1.800) e sobram 1.200.
        Assert.Equal((1800, 0), contagem.Contar(limpos: 3000, sujos: 100, ficamParaAmanha: 1000));
        Assert.Equal((1200, 100), (contagem.SobraLimpos, contagem.SobraSujos));
        // 1.200 + 3.000 = 4.200 limpos: 11 caixas (3.960) e sobram 240. Sujos: 200, meia caixa e sobram 20.
        Assert.Equal((3960 + 180, 180), contagem.Contar(limpos: 3000, sujos: 100, ficamParaAmanha: 0));
        Assert.Equal((240, 20), (contagem.SobraLimpos, contagem.SobraSujos));
    }
}
