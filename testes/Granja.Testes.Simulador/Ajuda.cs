using Granja.Dominio;
using Granja.Simulador;

namespace Granja.Testes.Simulador;

internal static class Ajuda
{
    public static readonly DateOnly Inicio = new(2026, 3, 1);

    /// <summary>Um mundo em que tudo o que foi contado é anotado certo. Assim dá para conferir a conta dos ovos.</summary>
    public static readonly ParametrosDoMundo SemErroDeAnotacao = ParametrosDoMundo.Normal with
    {
        DiaEsquecido = new(0, 0),
        DiaEsquecidoPorTodos = 0,
        CampoEsquecido = 0,
        ErroDeDigitacao = 0,
    };

    public static GranjaSimulada Montar(int semente, int galinheiros = 1, bool problemas = false, ParametrosDoMundo? mundo = null) =>
        (GranjaSimulada)GranjaSimulada.Criar(new(semente, Inicio, galinheiros, problemas), mundo ?? ParametrosDoMundo.Normal);

    public static List<LancamentoSimulado> Avancar(ISimulacao granja, int dias) =>
        [.. Enumerable.Range(0, dias).SelectMany(_ => granja.AvancarDia())];

    /// <summary>O que aconteceu de verdade no B1, dia por dia.</summary>
    public static List<DiaReal> DiasDeVerdade(GranjaSimulada granja, int dias)
    {
        var lista = new List<DiaReal>();
        for (var i = 0; i < dias; i++)
        {
            granja.AvancarDia();
            lista.Add(granja.Abrir("B1").Ultimo!);
        }
        return lista;
    }
}
