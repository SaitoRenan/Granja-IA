using Granja.Dominio;

namespace Granja.Simulador;

/// <summary>
/// As regras do mundo inventado. <see cref="Normal"/> é onde a rede treina e onde a demonstração roda.
/// <see cref="Alterado"/> fica de propósito fora do que o treino viu: se a rede só decorou o simulador, ela cai ali.
/// </summary>
public sealed record ParametrosDoMundo
{
    /// <summary>Tamanhos de lote possíveis. Com mais de uma faixa, sorteia uma delas primeiro.</summary>
    public required IReadOnlyList<Faixa> AvesPorLote { get; init; }

    /// <summary>Média do ano da temperatura máxima. Cada granja tem a sua.</summary>
    public required Faixa TmaxMedia { get; init; }

    /// <summary>Chance de o galinheiro ficar um dia inteiro sem lançamento. Cada granja tem a sua.</summary>
    public required Faixa DiaEsquecido { get; init; }

    /// <summary>Chance de ninguém anotar nada na granja inteira: domingo, festa, falta de energia.</summary>
    public required double DiaEsquecidoPorTodos { get; init; }

    /// <summary>Chance de ficar em branco só um campo (ração, água ou mortes).</summary>
    public required double CampoEsquecido { get; init; }

    public required double ErroDeDigitacao { get; init; }

    public required double SemMedidorDeAgua { get; init; }

    /// <summary>Multiplica o tamanho de todos os efeitos do problema. Sorteado a cada problema.</summary>
    public required Faixa ForcaDosEfeitos { get; init; }

    /// <summary>Multiplica o tempo que os efeitos levam para aparecer. Acima de 1 é mais devagar.</summary>
    public required Faixa RitmoDosEfeitos { get; init; }

    /// <summary>Chance de cada causa começar em um dia, em um galinheiro que está bem. O calor vem das ondas.</summary>
    public required IReadOnlyList<(Causa Causa, double Chance)> ChancePorDia { get; init; }

    public required double OndaDeCalorPorDia { get; init; }

    /// <summary>De cada onda de calor, a chance de ela fazer estrago.</summary>
    public required double OndaComEstrago { get; init; }

    public static ParametrosDoMundo Normal { get; } = new()
    {
        AvesPorLote = [new(2800, 4200)],
        TmaxMedia = new(27.5, 29.5),
        DiaEsquecido = new(0.01, 0.035),
        DiaEsquecidoPorTodos = 0.005,
        CampoEsquecido = 0.03,
        ErroDeDigitacao = 0.001,
        SemMedidorDeAgua = 0.3,
        ForcaDosEfeitos = new(0.85, 1.15),
        RitmoDosEfeitos = new(0.8, 1.2),
        ChancePorDia =
        [
            (Causa.Agua, 0.0024), (Causa.Doenca, 0.0021), (Causa.Racao, 0.0021), (Causa.Luz, 0.0021), (Causa.Acaro, 0.0018),
        ],
        OndaDeCalorPorDia = 0.012,
        OndaComEstrago = 0.4,
    };

    public static ParametrosDoMundo Alterado { get; } = Normal with
    {
        AvesPorLote = [new(1500, 2500), new(4800, 7000)],
        TmaxMedia = new(30, 31.5),
        DiaEsquecido = new(0.06, 0.11),
        CampoEsquecido = 0.07,
        ErroDeDigitacao = 0.003,
        SemMedidorDeAgua = 0.5,
        ForcaDosEfeitos = new(0.5, 0.75),
        RitmoDosEfeitos = new(1.4, 2),
    };
}
