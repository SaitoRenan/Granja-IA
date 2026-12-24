using Granja.Dominio;
using Granja.Simulador;
using static Granja.Testes.Simulador.Ajuda;

namespace Granja.Testes.Simulador;

/// <summary>
/// Compara a mesma granja com e sem o problema. Como o resto do sorteio é idêntico, a diferença é só o problema.
/// O problema começa depois de 30 dias, com severidade 0,8, em 40 granjas diferentes.
/// </summary>
public class CausasTestes
{
    private const int Antes = 30;
    private const int Sementes = 40;

    /// <summary>Mudança do período contra a mesma granja sem o problema. Ovos, ração e água em %; mortes em aves a mais.</summary>
    private sealed record Mudanca(double Ovos, double Racao, double Agua, double MortasAMais, double TmaxMinima);

    private static Mudanca Medir(int semente, Causa causa, int deDia, int ateDia, double severidade = 0.8, ParametrosDoMundo? mundo = null)
    {
        var com = Rodar(true);
        var sem = Rodar(false);
        return new(
            Pct(d => d.Limpos + d.Sujos), Pct(d => d.RacaoKg), Pct(d => d.AguaL),
            com.Sum(d => d.Mortas) - sem.Sum(d => d.Mortas), com.Min(d => d.Tmax));

        List<DiaReal> Rodar(bool comProblema)
        {
            var granja = Montar(semente, mundo: mundo);
            Avancar(granja, Antes);
            if (comProblema) granja.CausarProblema("B1", causa, severidade);
            return DiasDeVerdade(granja, ateDia + 1)[deDia..];
        }

        double Pct(Func<DiaReal, double> medida) => 100 * (com.Sum(medida) / sem.Sum(medida) - 1);
    }

    private static List<Mudanca> MedirMuitas(Causa causa, int deDia, int ateDia, double severidade = 0.8, ParametrosDoMundo? mundo = null) =>
        [.. Enumerable.Range(1, Sementes).Select(s => Medir(s, causa, deDia, ateDia, severidade, mundo))];

    [Fact]
    public void Agua_derruba_a_agua_na_hora_e_os_ovos_depois()
    {
        var primeiroDia = MedirMuitas(Causa.Agua, 0, 0);
        Assert.All(primeiroDia, m => Assert.True(m.Agua < -5, $"água {m.Agua:F1}%"));
        Assert.All(primeiroDia, m => Assert.Equal(0, m.Ovos, 1));

        var semana = MedirMuitas(Causa.Agua, 1, 7);
        Assert.True(semana.Average(m => m.Racao) < -5);
        Assert.True(semana.Average(m => m.Ovos) < -5);
        Assert.True(semana.Average(m => m.Agua) < semana.Average(m => m.Racao), "A água tem de cair mais do que a ração.");
    }

    [Fact]
    public void Calor_esquenta_o_galinheiro_sobe_a_agua_e_baixa_a_racao()
    {
        var m = MedirMuitas(Causa.Calor, 0, 2);
        // Qualquer calor dura 3 dias ou mais. Pedido com 0,8, a máxima fica perto de 37 °C.
        Assert.All(m, x => Assert.True(x.TmaxMinima > 34, $"máxima {x.TmaxMinima:F1}"));
        Assert.All(m, x => Assert.True(x.Agua > 5 && x.Racao < -3, $"água {x.Agua:F1}%, ração {x.Racao:F1}%"));

        var depois = MedirMuitas(Causa.Calor, 0, 9);
        Assert.True(depois.Average(x => x.Ovos) < -4);
        Assert.True(depois.Average(x => x.MortasAMais) > 5);
    }

    [Fact]
    public void Doenca_vem_devagar_e_mata()
    {
        var comeco = MedirMuitas(Causa.Doenca, 0, 2);
        var auge = MedirMuitas(Causa.Doenca, 7, 14);
        Assert.True(auge.Average(m => m.Ovos) < -10);
        Assert.True(auge.Average(m => m.Racao) < -8);
        Assert.True(auge.Average(m => m.Agua) < -4);
        Assert.True(auge.Average(m => m.MortasAMais) > 20);
        Assert.True(comeco.Average(m => m.Ovos) > auge.Average(m => m.Ovos) / 5, "No começo quase não dá para ver.");
    }

    [Fact]
    public void Racao_ruim_tem_recusa_e_tem_compensacao()
    {
        // A regra é 60% de recusa. Com 300 granjas, sair de 50% a 70% por azar é menos de 1 em 1.000.
        var consumo = Enumerable.Range(1, 300).Select(s => Medir(s, Causa.Racao, 1, 4).Racao).ToList();
        Assert.InRange(consumo.Count(racao => racao < 0), 150, 210);
        Assert.True(consumo.Where(racao => racao < 0).Average() < -7);
        Assert.True(consumo.Where(racao => racao > 0).Average() > 4);
        Assert.True(MedirMuitas(Causa.Racao, 3, 9).Average(m => m.Ovos) < -5);
    }

    [Fact]
    public void Luz_baixa_os_ovos_e_quase_nao_mexe_na_agua()
    {
        Assert.All(MedirMuitas(Causa.Luz, 0, 1), m => Assert.Equal(0, m.Ovos, 1));
        var m = MedirMuitas(Causa.Luz, 4, 12);
        Assert.True(m.Average(x => x.Ovos) < -7);
        Assert.InRange(m.Average(x => x.Agua), -3, 0);
        Assert.InRange(m.Average(x => x.Racao), -7, -1);
        Assert.Equal(0, m.Average(x => x.MortasAMais));
    }

    [Fact]
    public void Acaro_escorrega_por_semanas_com_racao_subindo()
    {
        var (semana1, semana4) = (MedirMuitas(Causa.Acaro, 0, 6), MedirMuitas(Causa.Acaro, 21, 27));
        Assert.True(semana1.Average(m => m.Ovos) > -1.5, "Na primeira semana quase não dá para ver.");
        Assert.True(semana4.Average(m => m.Ovos) < -4);
        Assert.True(semana4.Average(m => m.Racao) > 1.5);
    }

    [Theory]
    [InlineData(Causa.Agua)]
    [InlineData(Causa.Doenca)]
    [InlineData(Causa.Luz)]
    public void Severidade_zero_nao_faz_nada_e_mais_severidade_faz_mais(Causa causa)
    {
        double Queda(double severidade) => MedirMuitas(causa, 0, 12, severidade).Average(m => m.Ovos);
        Assert.Equal(0, Queda(0));
        Assert.True(Queda(0.3) < -0.3);
        Assert.True(Queda(0.9) < 2 * Queda(0.3));
    }

    [Fact]
    public void Dois_problemas_iguais_nao_tem_a_mesma_cara()
    {
        // Quanto a ração cai para cada ponto de água que cai. Se fosse fixo, a rede decoraria.
        var proporcoes = MedirMuitas(Causa.Agua, 1, 3).Select(m => m.Racao / m.Agua).Order().ToList();
        Assert.True(proporcoes[^5] > 1.8 * proporcoes[4], $"de {proporcoes[4]:F2} a {proporcoes[^5]:F2}");
    }

    [Fact]
    public void No_mundo_alterado_o_mesmo_problema_aparece_menos()
    {
        var normal = MedirMuitas(Causa.Doenca, 0, 10).Average(m => m.Ovos);
        var alterado = MedirMuitas(Causa.Doenca, 0, 10, mundo: ParametrosDoMundo.Alterado).Average(m => m.Ovos);
        Assert.True(alterado > 0.6 * normal, $"normal {normal:F1}%, alterado {alterado:F1}%");
    }

    [Fact]
    public void Efeito_sobe_em_rampa_atrasa_e_some_em_rampa()
    {
        // Atraso de 1 dia, 2 para chegar ao máximo, 4 para sumir. A causa dura 3 dias.
        var e = new Efeito(Medida.Agua, -0.4, Atraso: 1, Subida: 2, Descida: 4);
        double[] esperado = [0, -0.2, -0.4, -0.4, -0.3, -0.2, -0.1, 0, 0];
        for (var dia = 0; dia < esperado.Length; dia++) Assert.Equal(esperado[dia], e.Valor(dia, duracao: 3), 10);
    }

    [Fact]
    public void Conserto_antes_do_maximo_volta_de_onde_parou()
    {
        // Em 10 dias chegaria a 40%. Consertado depois de 5, para em 20%.
        var e = new Efeito(Medida.Producao, -0.4, Atraso: 0, Subida: 10, Descida: 2);
        Assert.Equal(-0.2, e.Valor(4, duracao: 5), 10);
        Assert.Equal(-0.1, e.Valor(5, duracao: 5), 10);
        Assert.Equal(0, e.Valor(6, duracao: 5), 10);
    }
}
