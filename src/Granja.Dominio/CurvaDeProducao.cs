namespace Granja.Dominio;

/// <summary>
/// Produção esperada (%) por semana de vida: quantos ovos saem para cada 100 galinhas no dia.
/// Números dos guias públicos da Hy-Line, os mesmos que a Granja em dia usa.
/// </summary>
public static class CurvaDeProducao
{
    private static readonly (int Semana, double Min, double Max)[] Vermelha =
    [
        (18, 6.7, 7), (19, 24, 25.2), (20, 52.5, 55), (21, 75.9, 79.6), (22, 87, 91.2), (23, 90.9, 95.1),
        (24, 92.4, 97), (26, 93.6, 98.5), (30, 93.3, 98.2), (35, 92.7, 97.8), (40, 91.9, 97.2), (45, 91.1, 96.5),
        (50, 90, 95.6), (55, 88.8, 94.5), (60, 87.4, 93.2), (65, 85.4, 91.5), (70, 83.6, 89.8), (75, 81.7, 88.1),
        (80, 79.7, 86.1), (85, 77.6, 84.1), (90, 75.4, 82),
    ];

    private static readonly (int Semana, double Min, double Max)[] Branca =
    [
        (19, 6.5, 6.7), (20, 42.5, 44.2), (21, 72.3, 75.3), (22, 81.8, 85.2), (23, 86.9, 90.5), (24, 89.8, 93.5),
        (26, 92.5, 96.3), (28, 93.9, 97.7), (31, 94.4, 98.2), (35, 94, 97.8), (40, 93.1, 96.9), (45, 92.2, 96),
        (50, 91.4, 95.1), (55, 90.6, 94.3), (60, 89.7, 93.4), (65, 88.9, 92.5), (70, 88.1, 91.7), (75, 86.9, 90.5),
        (80, 85.2, 88.7), (85, 83.5, 86.9), (90, 81.8, 85.2),
    ];

    /// <summary>Faixa esperada na semana, ou null fora do guia. Entre dois pontos, faz a média proporcional.</summary>
    public static (double Min, double Max)? Faixa(Linhagem linhagem, int semana)
    {
        var pontos = linhagem == Linhagem.Branca ? Branca : Vermelha;
        if (semana < pontos[0].Semana || semana > pontos[^1].Semana) return null;

        var i = Array.FindIndex(pontos, p => p.Semana >= semana);
        var b = pontos[i];
        if (b.Semana == semana) return (b.Min, b.Max);

        var a = pontos[i - 1];
        var f = (semana - a.Semana) / (double)(b.Semana - a.Semana);
        return (a.Min + (b.Min - a.Min) * f, a.Max + (b.Max - a.Max) * f);
    }

    /// <summary>O meio da faixa. É este número que entra na rede neural.</summary>
    public static double? Meio(Linhagem linhagem, int semana) =>
        Faixa(linhagem, semana) is var (min, max) ? (min + max) / 2 : null;
}
