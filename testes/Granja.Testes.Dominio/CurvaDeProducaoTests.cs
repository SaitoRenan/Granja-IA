using Granja.Dominio;

namespace Granja.Testes.Dominio;

public class CurvaDeProducaoTests
{
    [Fact]
    public void Semana_que_esta_no_guia_usa_o_numero_do_guia()
    {
        Assert.Equal((93.3, 98.2), CurvaDeProducao.Faixa(Linhagem.Vermelha, 30));
        Assert.Equal((94.4, 98.2), CurvaDeProducao.Faixa(Linhagem.Branca, 31));
    }

    [Fact]
    public void Semana_entre_dois_pontos_do_guia_usa_a_media_proporcional()
    {
        // Entre 30 (93,3 a 98,2) e 35 (92,7 a 97,8), a semana 32 está a 2/5 do caminho.
        var (min, max) = CurvaDeProducao.Faixa(Linhagem.Vermelha, 32)!.Value;

        Assert.Equal(93.06, min, 6);
        Assert.Equal(98.04, max, 6);
    }

    [Theory]
    [InlineData(Linhagem.Vermelha, 17)]
    [InlineData(Linhagem.Vermelha, 91)]
    [InlineData(Linhagem.Branca, 18)]
    public void Fora_do_guia_nao_inventa_numero(Linhagem linhagem, int semana)
    {
        Assert.Null(CurvaDeProducao.Faixa(linhagem, semana));
        Assert.Null(CurvaDeProducao.Meio(linhagem, semana));
    }
}
