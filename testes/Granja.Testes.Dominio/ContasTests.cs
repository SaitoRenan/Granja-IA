using Granja.Dominio;

namespace Granja.Testes.Dominio;

public class ContasTests
{
    private static readonly DateOnly Primeiro = new(2026, 12, 1);

    private static DiaDoGalinheiro Dia(int n, int? ovos, int aves = 1000) =>
        new(Primeiro.AddDays(n), 30, aves, ovos, null, null, null, null, null, null);

    [Fact]
    public void Producao_de_3_dias_soma_ovos_e_aves_em_vez_de_tirar_media_das_porcentagens()
    {
        // 900 + 720 + 1080 = 2700 ovos em 3000 aves: 90%.
        var dias = new[] { Dia(0, 900), Dia(1, 720), Dia(2, 1080) };

        Assert.Equal(90, Contas.Producao3d(dias, 2)!.Value, 6);
    }

    [Fact]
    public void Producao_de_3_dias_pula_o_dia_sem_ovos_lancados()
    {
        var dias = new[] { Dia(0, 800), Dia(1, null), Dia(2, 1000) };

        Assert.Equal(90, Contas.Producao3d(dias, 2)!.Value, 6);
    }

    [Fact]
    public void Producao_de_3_dias_e_nula_quando_o_proprio_dia_nao_foi_lancado()
    {
        var dias = new[] { Dia(0, 800), Dia(1, 900), Dia(2, null) };

        Assert.Null(Contas.Producao3d(dias, 2));
    }

    [Fact]
    public void Producao_de_3_dias_conta_pelo_calendario_e_nao_pela_posicao_na_lista()
    {
        // O dia 0 ficou a 5 dias do último: não pode entrar na conta.
        var dias = new[] { Dia(0, 100), Dia(5, 900) };

        Assert.Equal(90, Contas.Producao3d(dias, 1)!.Value, 6);
    }

    [Fact]
    public void Contas_por_ave_sao_nulas_sem_lancamento_ou_sem_aves()
    {
        Assert.Null(Contas.Producao(Dia(0, null)));
        Assert.Null(Contas.Producao(Dia(0, 100, aves: 0)));
        Assert.Null(Contas.GramasPorAve(Dia(0, 100)));
        Assert.Null(Contas.MlPorAve(Dia(0, 100)));
    }
}
