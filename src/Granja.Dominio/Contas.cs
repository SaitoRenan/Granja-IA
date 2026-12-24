namespace Granja.Dominio;

/// <summary>As contas do dia a dia. Não mexe com banco nem com tela: recebe números e devolve números.</summary>
public static class Contas
{
    /// <summary>Uma caixa tem 360 ovos. Os ovos são contados em caixas, e o que sobra vai para o dia seguinte.</summary>
    public const int OvosPorCaixa = 360;

    /// <summary>Ovos para cada 100 galinhas no dia.</summary>
    public static double? Producao(DiaDoGalinheiro d) =>
        d.Ovos is { } ovos && d.AvesVivas > 0 ? 100.0 * ovos / d.AvesVivas : null;

    public static double? GramasPorAve(DiaDoGalinheiro d) =>
        d.RacaoKg is { } kg && d.AvesVivas > 0 ? kg * 1000 / d.AvesVivas : null;

    public static double? MlPorAve(DiaDoGalinheiro d) =>
        d.AguaL is { } litros && d.AvesVivas > 0 ? litros * 1000 / d.AvesVivas : null;

    /// <summary>
    /// Produção de 3 dias: soma dos ovos sobre a soma das aves em D, D-1 e D-2, só nos dias com ovos lançados.
    /// Se o próprio dia D não tem ovos lançados, é null. Um dia só engana, por causa da caixa que sobra.
    /// </summary>
    public static double? Producao3d(IReadOnlyList<DiaDoGalinheiro> dias, int i)
    {
        if (dias[i].Ovos is null) return null;
        double ovos = 0, aves = 0;
        for (var k = i; k >= 0 && dias[i].Dia.DayNumber - dias[k].Dia.DayNumber < 3; k--)
        {
            if (dias[k].Ovos is not { } n) continue;
            ovos += n;
            aves += dias[k].AvesVivas;
        }
        return aves > 0 ? 100 * ovos / aves : null;
    }
}
