using Granja.Dominio;
using Granja.Simulador;
using static Granja.Testes.Simulador.Ajuda;

namespace Granja.Testes.Simulador;

public class GranjaTestes
{
    [Fact]
    public void Comeca_na_vespera_e_segue_a_ordem_da_granja()
    {
        var granja = Montar(1, 20);
        Assert.Equal(Inicio.AddDays(-1), granja.Hoje);
        Assert.Equal(["B1", "B2", "B3", "B4", "B5", "B6", "B7", "B8", "B9", "A1", "A2", "A3", "A4", "A5", "A6", "A7", "A8", "A9", "C1", "C2"],
            granja.Galinheiros.Select(g => g.Codigo));

        var dia = granja.AvancarDia();
        Assert.Equal(Inicio, granja.Hoje);
        Assert.All(dia, x => Assert.Equal(Inicio, x.Dia.Dia));
        Assert.Equal(["B1", "B2", "B3"], Montar(1, 3).Galinheiros.Select(g => g.Codigo));
    }

    [Fact]
    public void Aves_vivas_desconta_so_a_morte_que_foi_lancada()
    {
        var dias = Avancar(Montar(3, problemas: true), 240).Select(x => x.Dia).ToList();
        Assert.Contains(dias, d => d.Mortas is null);
        for (var i = 1; i < dias.Count; i++) Assert.Equal(dias[i - 1].AvesVivas - (dias[i - 1].Mortas ?? 0), dias[i].AvesVivas);
    }

    [Fact]
    public void Numeros_do_dia_a_dia_sao_de_galinha_de_verdade()
    {
        var dias = Enumerable.Range(1, 15).SelectMany(s => Avancar(Montar(s, 12), 120)).Select(x => x.Dia).ToList();
        var adultas = dias.Where(d => d.Semana is >= 26 and <= 60).ToList();

        Assert.InRange(adultas.Average(d => Contas.Producao(d))!.Value, 84, 95);
        Assert.InRange(adultas.Average(d => Contas.GramasPorAve(d))!.Value, 105, 118);
        var comOsDois = adultas.Where(d => d.AguaL is not null && d.RacaoKg is not null).ToList();
        Assert.InRange(comOsDois.Sum(d => d.AguaL!.Value) / comOsDois.Sum(d => d.RacaoKg!.Value), 1.8, 2.3);
        Assert.InRange(100.0 * dias.Sum(d => d.Mortas ?? 0) / dias.Where(d => d.Mortas is not null).Sum(d => (double)d.AvesVivas), 0.01, 0.03);
        Assert.InRange(dias.Count(d => d.Ovos is null) / (double)dias.Count, 0.02, 0.04);
    }

    [Fact]
    public void Sem_medidor_a_agua_nunca_aparece()
    {
        var porGalinheiro = Enumerable.Range(1, 10).SelectMany(s => Avancar(Montar(s, 20), 40).GroupBy(x => x.Galinheiro)).ToList();
        var semAgua = porGalinheiro.Count(g => g.All(x => x.Dia.AguaL is null));
        Assert.InRange(semAgua / (double)porGalinheiro.Count, 0.2, 0.4);
    }

    [Fact]
    public void Sem_problemas_por_conta_o_gabarito_fica_vazio_mesmo_com_sustos()
    {
        var granja = Montar(4, 20);
        Avancar(granja, 240);
        Assert.Empty(granja.Incidentes);
    }

    [Fact]
    public void Problemas_por_conta_tem_frequencia_de_granja_e_todas_as_causas()
    {
        var incidentes = new List<Incidente>();
        for (var s = 1; s <= 20; s++)
        {
            var granja = Montar(s, 12, problemas: true);
            Avancar(granja, 240);
            incidentes.AddRange(granja.Incidentes);
            Assert.Equal(Enumerable.Range(1, granja.Incidentes.Count), granja.Incidentes.Select(i => i.Id));
        }
        Assert.InRange(incidentes.Count / (20.0 * 12), 1.5, 3);
        var porCausa = incidentes.CountBy(i => i.Causa).ToDictionary();
        Assert.Equal(6, porCausa.Count);
        Assert.All(porCausa.Values, n => Assert.True(n > incidentes.Count / 20, $"Causa com só {n} de {incidentes.Count}."));
        Assert.All(incidentes, i => Assert.InRange(i.Severidade, 0.1, 1));
    }

    [Fact]
    public void Onda_de_calor_pega_varios_galinheiros_e_so_vale_com_a_maxima_alta()
    {
        var ondas = 0;
        for (var s = 1; s <= 15; s++)
        {
            var granja = Montar(s, 20, problemas: true, mundo: SemErroDeAnotacao);
            var tmax = Avancar(granja, 240).ToDictionary(x => (x.Galinheiro, x.Dia.Dia), x => x.Dia.Tmax!.Value);
            foreach (var onda in granja.Incidentes.Where(i => i.Causa == Causa.Calor).GroupBy(i => i.Inicio))
            {
                ondas++;
                Assert.True(onda.Count() >= 3, $"Onda com {onda.Count()} galinheiros.");
                Assert.Equal(onda.Count(), onda.Select(i => i.Galinheiro).Distinct().Count());
                foreach (var i in onda)
                    for (var dia = i.Inicio; dia <= i.Fim && dia <= granja.Hoje; dia = dia.AddDays(1))
                        Assert.True(tmax[(i.Galinheiro, dia)] >= 31, $"{i.Galinheiro} em {dia}: {tmax[(i.Galinheiro, dia)]} °C");
            }
        }
        Assert.True(ondas >= 5, $"Só {ondas} ondas.");
    }

    [Fact]
    public void Problema_pedido_comeca_amanha_e_entra_no_gabarito()
    {
        var granja = Montar(9, 5);
        Avancar(granja, 10);
        var pedido = granja.CausarProblema("B3", Causa.Racao, 0.6);

        Assert.Equal(new Incidente(1, "B3", granja.Hoje.AddDays(1), pedido.Fim, Causa.Racao, 0.6), pedido);
        Assert.True(pedido.Fim >= pedido.Inicio);
        Assert.Equal([pedido], granja.Incidentes);
    }

    [Fact]
    public void Pedido_sem_sentido_e_recusado()
    {
        var granja = Montar(9, 5);
        Assert.Throws<ArgumentException>(() => granja.CausarProblema("Z9", Causa.Agua, 0.5));
        Assert.Throws<ArgumentException>(() => granja.CausarProblema("B1", Causa.Normal, 0.5));
        Assert.Throws<ArgumentException>(() => granja.CausarProblema("B1", (Causa)42, 0.5));
        foreach (var severidade in new[] { -0.1, 1.1, double.NaN })
            Assert.Throws<ArgumentOutOfRangeException>(() => granja.CausarProblema("B1", Causa.Agua, severidade));
        Assert.Empty(granja.Incidentes);

        Assert.Throws<ArgumentOutOfRangeException>(() => Montar(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Montar(1, 21));
    }

    [Fact]
    public void Lote_velho_e_trocado_e_leva_o_problema_embora()
    {
        var granja = Montar(12, 20);
        var antes = granja.Galinheiros.ToDictionary(g => g.Codigo);
        var trocas = 0;
        for (var i = 0; i < 520; i++)
        {
            // Sempre com um problema longo ativo, para algum cair em cima da troca.
            if (i % 20 == 0) granja.CausarProblema("B1", Causa.Acaro, 0.5);
            foreach (var x in granja.AvancarDia())
            {
                Assert.InRange(x.Dia.Semana, 20, 90);
                Assert.True(x.Dia.AvesVivas > 0);
            }
            foreach (var g in granja.Galinheiros.Where(g => g != antes[g.Codigo]))
            {
                trocas++;
                Assert.Equal(granja.Hoje.AddDays(1), g.Entrada);
                Assert.Equal(g.AvesAlojadas, granja.Abrir(g.Codigo).Lote.AvesVivas);
                Assert.DoesNotContain(granja.Incidentes, x => x.Galinheiro == g.Codigo && x.Fim > granja.Hoje);
                antes[g.Codigo] = g;
            }
        }
        Assert.True(trocas >= 20, $"Só {trocas} trocas.");
    }
}
