using Granja.Dominio;
using Granja.Inteligencia;
using static Granja.Testes.Inteligencia.Ajuda;

namespace Granja.Testes.Inteligencia;

/// <summary>
/// Simulador, janela, rede e explicação juntos. Não mede se a rede é boa (isso é do treino, com intervalo de confiança):
/// só pega ligação trocada, como uma causa no lugar da outra. Por isso os problemas são graves e os limites, folgados.
/// </summary>
public sealed class PontaAPontaTestes : IDisposable
{
    private const int DiaDoProblema = 50;

    private readonly IInteligencia _ia = InteligenciaOnnx.Carregar(PastaDosModelos);

    public void Dispose() => _ia.Dispose();

    [Theory]
    [InlineData(Causa.Agua, 3, "Água")]
    [InlineData(Causa.Calor, 3, "Temperatura")]
    [InlineData(Causa.Doenca, 10, "Mortes")]
    public void Problema_grave_sobe_o_risco_com_a_causa_e_a_medida_certas(Causa causa, int diasDepois, string medida)
    {
        var antes = DaSimulacao(21, DiaDoProblema);
        var depois = DaSimulacao(21, DiaDoProblema + diasDepois, (granja, dia) =>
        {
            if (dia != DiaDoProblema) return;
            foreach (var g in granja.Galinheiros) granja.CausarProblema(g.Codigo, causa, 0.9);
        });
        // Quem não tem medidor de água não serve para conferir a explicação da água.
        var comMedidor = depois.Where(h => h.Dias.Any(d => d.AguaL is not null)).ToList();

        var riscoAntes = _ia.Avaliar(antes).Average(a => a.Risco);
        var diagnosticos = comMedidor.Select(_ia.Diagnosticar).ToList();
        Assert.True(diagnosticos.Average(d => d.Risco) > riscoAntes + 0.3, $"risco de {riscoAntes:F2} para {diagnosticos.Average(d => d.Risco):F2}");
        Assert.Equal(causa, diagnosticos.CountBy(d => d.CausaProvavel).MaxBy(c => c.Value).Key);

        // Entre as três que mais pesam, em mais da metade dos galinheiros.
        var noTopo = diagnosticos.Count(d => d.Contribuicoes.Take(3).Any(c => c.Medida == medida));
        Assert.True(noTopo > diagnosticos.Count / 2, $"{medida} entre as três primeiras em {noTopo} de {diagnosticos.Count}");
    }
}
