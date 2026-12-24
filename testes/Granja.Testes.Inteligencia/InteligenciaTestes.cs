using Granja.Dominio;
using Granja.Inteligencia;
using static Granja.Testes.Inteligencia.Ajuda;

namespace Granja.Testes.Inteligencia;

public sealed class InteligenciaTestes : IDisposable
{
    private readonly IInteligencia _ia = InteligenciaOnnx.Carregar(PastaDosModelos);

    public void Dispose() => _ia.Dispose();

    [Fact]
    public void Avaliar_todos_juntos_da_o_mesmo_que_um_por_um()
    {
        var historicos = DaSimulacao(1, 45);
        var juntos = _ia.Avaliar(historicos);

        Assert.Equal(historicos.Select(h => h.Codigo), juntos.Select(a => a.Galinheiro));
        foreach (var (h, a) in historicos.Zip(juntos))
        {
            var sozinho = _ia.Avaliar([h])[0];
            Assert.Equal(h.Dias[^1].Dia, a.Dia);
            Assert.Equal(sozinho.Risco, a.Risco, 5);
            Assert.Equal(Enum.GetValues<Causa>(), a.Causas.Select(c => c.Causa));
            Assert.Equal(1, a.Causas.Sum(c => c.Probabilidade), 4);
            Assert.Equal(1 - a.Causas[0].Probabilidade, a.Risco, 6);
        }
        Assert.Empty(_ia.Avaliar([]));
    }

    [Fact]
    public void Varias_requisicoes_ao_mesmo_tempo_dao_a_mesma_resposta()
    {
        var historicos = DaSimulacao(2, 40);
        var certo = _ia.Avaliar(historicos).Select(a => a.Risco).ToList();
        Parallel.For(0, 200, new ParallelOptions { MaxDegreeOfParallelism = 4 }, _ =>
            Assert.Equal(certo, _ia.Avaliar(historicos).Select(a => a.Risco)));
    }

    [Fact]
    public void Diagnostico_traz_as_seis_medidas_da_que_mais_pesou_para_a_que_menos_pesou()
    {
        foreach (var h in DaSimulacao(3, 45, (granja, dia) => { if (dia == 40) granja.CausarProblema("B1", Causa.Agua, 1); }))
        {
            var d = _ia.Diagnosticar(h);
            Assert.Equal(_ia.Avaliar([h])[0].Risco, d.Risco, 5);
            Assert.Equal(["Mortes", "Produção", "Ração", "Sujos", "Temperatura", "Água"], d.Contribuicoes.Select(c => c.Medida).Order(StringComparer.Ordinal));
            Assert.Equal(d.Contribuicoes.OrderByDescending(c => c.Peso), d.Contribuicoes);
            Assert.All(d.Contribuicoes, c => Assert.InRange(c.Peso, 0, d.Risco));
            Assert.All(d.Contribuicoes, c => Assert.NotEmpty(c.Observacao));
        }
    }

    [Fact]
    public void Peso_e_quanto_o_risco_cai_quando_a_medida_volta_ao_normal()
    {
        using var ia = InteligenciaOnnx.CarregarOnnx(PastaDosModelos);
        var h = Calmo(28, (i, d) => i < 24 ? d : d with { AguaL = 400, RacaoKg = 300, Ovos = 2520 });
        var agua = Medida.Todas.Single(m => m.Nome == "Água");

        var riscoAntes = 1 - ia.RodarDetector(Janela(h))[0];
        var riscoComAguaNormal = 1 - ia.RodarDetector(agua.VoltarAoNormal(Janela(h)))[0];
        var peso = ia.Diagnosticar(h).Contribuicoes.Single(c => c.Medida == "Água").Peso;
        Assert.Equal(Math.Max(0, riscoAntes - riscoComAguaNormal), peso, 5);
    }

    [Fact]
    public void Previsao_tem_sete_dias_seguidos_com_a_faixa_em_ordem()
    {
        foreach (var h in DaSimulacao(4, 60).Append(Calmo(dias: 1)))
        {
            var p = _ia.Prever(h);
            Assert.Equal(h.Dias[^1].Dia, p.Base);
            Assert.Equal(Enumerable.Range(1, 7).Select(p.Base.AddDays), p.Pontos.Select(x => x.Dia));
            Assert.All(p.Pontos, x => Assert.True(0 <= x.P10 && x.P10 <= x.P50 && x.P50 <= x.P90 && x.P90 <= 100, x.ToString()));
        }
    }

    [Fact]
    public void Historico_vazio_e_erro_de_quem_chamou() =>
        Assert.Throws<ArgumentException>(() => _ia.Avaliar([new("B4", Linhagem.Branca, [])]));

    [Theory]
    [InlineData("0.000001", false)]
    [InlineData("0.999999", true)]
    public void Causa_provavel_so_e_normal_abaixo_do_limiar(string limiar, bool normal)
    {
        using var pasta = new PastaDeTeste();
        pasta.TrocarLimiar(limiar);
        using var ia = InteligenciaOnnx.Carregar(pasta.Caminho);
        var h = Calmo();

        var d = ia.Diagnosticar(h);
        Assert.Equal(normal, d.CausaProvavel == Causa.Normal);
        Assert.Equal(normal, d.OQueConferir.Count == 0);
        Assert.Equal(normal, d.Explicacao.Contains("dentro do esperado"));
        Assert.Contains("B4", d.Explicacao);
    }
}
