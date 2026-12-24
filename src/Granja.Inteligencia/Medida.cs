using System.Globalization;
using Granja.Dominio;

namespace Granja.Inteligencia;

/// <summary>
/// O que dá para dizer de uma medida em palavras, e se ela serve de prova na explicação:
/// saiu do normal para o lado que preocupa. Ovo a mais é diferença, mas não é prova de problema.
/// </summary>
internal sealed record Achado(string Texto, bool Preocupa);

/// <summary>
/// Uma medida que pode explicar o risco. A explicação é por oclusão: troca os últimos dias da medida pelo normal
/// do próprio galinheiro, pergunta de novo para a rede e vê quanto o risco caiu.
/// </summary>
internal sealed class Medida
{
    /// <summary>Dias que voltam ao normal. O normal sai dos dias de antes, dentro da mesma janela.</summary>
    public const int DiasRecentes = 7;

    private const int Antes = JanelaDoModelo.Dias - DiasRecentes;
    private const int MinimoDeDias = 5;

    // Posição de cada número na linha da janela, na ordem de JanelaDoModelo.Nomes.
    private const int Ovos = 0, Sujos = 1, Mortas = 2, Racao = 3, Agua = 4, Tmax = 5, Tmin = 6, Aves = 7;

    // Vírgula decimal sem depender dos idiomas instalados no servidor.
    private static readonly NumberFormatInfo Virgula = new() { NumberDecimalSeparator = "," };

    private readonly int[] _canais;
    private readonly Func<float[], Achado> _olhar;

    private Medida(string nome, int[] canais, Func<float[], Achado> olhar) => (Nome, _canais, _olhar) = (nome, canais, olhar);

    public static IReadOnlyList<Medida> Todas { get; } =
    [
        new("Produção", [Ovos], OlharProducao),
        new("Sujos", [Sujos], OlharSujos),
        new("Mortes", [Mortas], OlharMortes),
        new("Ração", [Racao], j => OlharConsumo(j, Racao, "Ração", "g", 5)),
        new("Água", [Agua], j => OlharConsumo(j, Agua, "Água", "ml", 8)),
        new("Temperatura", [Tmax, Tmin], OlharTemperatura),
    ];

    public string Nome { get; }

    public Achado Olhar(float[] janela) => _olhar(janela);

    /// <summary>Copia a janela com esta medida normal nos últimos dias. Campo vazio continua vazio.</summary>
    public float[] VoltarAoNormal(float[] janela)
    {
        var copia = (float[])janela.Clone();
        foreach (var canal in _canais)
        {
            if (Normal(janela, canal) is not { } normal) continue;
            for (var dia = Antes; dia < JanelaDoModelo.Dias; dia++)
            {
                if (float.IsNaN(Ler(janela, dia, canal))) continue;
                copia[dia * JanelaDoModelo.Canais + canal] = (float)(PorAve(canal) ? normal * Ler(janela, dia, Aves) : normal);
            }
        }
        return copia;
    }

    /// <summary>
    /// O normal do galinheiro nos dias de antes, por ave quando a medida depende do tamanho do lote.
    /// Ovos, sujos e mortes são contagens que andam em degraus: a mediana cairia em cima de um degrau, então usa a média.
    /// Ração, água e temperatura usam a mediana, que não liga para um zero digitado a mais.
    /// </summary>
    internal static double? Normal(float[] janela, int canal)
    {
        var valores = Enumerable.Range(0, Antes).Select(dia => Valor(janela, dia, canal)).Where(v => !double.IsNaN(v)).Order().ToList();
        if (valores.Count < MinimoDeDias) return null;
        if (canal <= Mortas) return valores.Average();
        var meio = valores.Count / 2;
        return valores.Count % 2 == 1 ? valores[meio] : (valores[meio - 1] + valores[meio]) / 2;
    }

    private static Achado OlharProducao(float[] j)
    {
        var (ovos, aves) = Somar(j, 3, Ovos, Aves);
        if (aves == 0) return new("Ovos sem lançamento nos últimos 3 dias", false);
        var atual = 100 * ovos / aves;
        if (Normal(j, Ovos) * 100 is not { } normal) return PoucaHistoria($"Produção de {Texto(atual, 1)}% nos últimos 3 dias");

        // Uma caixa que ficou para o outro dia mexe uns 3 pontos na conta de 3 dias.
        var dif = atual - normal;
        return Math.Abs(dif) < 3
            ? new($"Produção perto do normal: {Texto(atual, 1)}% nos últimos 3 dias", false)
            : new($"Produção de {Texto(atual, 1)}% nos últimos 3 dias, {Texto(Math.Abs(dif), 1)} pontos {Lado(dif)} do normal", dif < 0);
    }

    private static Achado OlharSujos(float[] j)
    {
        var (sujos, ovos) = Somar(j, DiasRecentes, Sujos, Ovos);
        if (ovos == 0) return new($"Sujos sem lançamento nos últimos {DiasRecentes} dias", false);
        var atual = 100 * sujos / ovos;
        if (Normal(j, Sujos) is not { } s || Normal(j, Ovos) is not (> 0 and var o)) return PoucaHistoria($"Ovos sujos em {Texto(atual, 1)}%");

        var normal = 100 * s / o;
        return Math.Abs(atual - normal) < 1.5
            ? new($"Ovos sujos perto do normal: {Texto(atual, 1)}% na semana", false)
            : new($"Ovos sujos em {Texto(atual, 1)}% na semana; o normal aqui é {Texto(normal, 1)}%", atual > normal);
    }

    private static Achado OlharMortes(float[] j)
    {
        var (mortas, aves) = Somar(j, 3, Mortas, Aves);
        if (aves == 0) return new("Mortes sem lançamento nos últimos 3 dias", false);
        var contagem = $"{Texto(mortas)} {(mortas == 1 ? "morte" : "mortes")} nos últimos 3 dias";
        if (Normal(j, Mortas) is not { } porAve) return PoucaHistoria(contagem);

        var normal = porAve * aves;
        return mortas >= 4 && mortas >= 2.5 * normal
            ? new($"{contagem}; o normal aqui é {(normal < 1 ? "menos de 1" : $"perto de {Texto(normal)}")}", true)
            : new($"Mortes perto do normal: {Texto(mortas)} nos últimos 3 dias", false);
    }

    private static Achado OlharConsumo(float[] j, int canal, string nome, string unidade, double limitePct)
    {
        if (UltimoLancado(j, canal) is not { } ultimo) return new($"{nome} sem lançamento nos últimos {DiasRecentes} dias", false);
        var hoje = Valor(j, ultimo, canal) * 1000;
        if (Normal(j, canal) * 1000 is not (> 0 and var normal)) return PoucaHistoria($"{nome}: {Texto(hoje)} {unidade} por ave");

        var (dias, media) = DiasForaDoNormal(j, canal, ultimo, v => 100 * (v * 1000 / normal - 1), limitePct);
        return dias == 0
            ? new($"{nome} perto do normal: {Texto(hoje)} {unidade} por ave", false)
            : new($"{nome} {Texto(Math.Abs(media))}% {Lado(media)} do normal {NosUltimos(dias)}", true);
    }

    private static Achado OlharTemperatura(float[] j)
    {
        if (UltimoLancado(j, Tmax) is not { } ultimo) return new($"Temperatura sem lançamento nos últimos {DiasRecentes} dias", false);
        var hoje = Valor(j, ultimo, Tmax);
        if (Normal(j, Tmax) is not { } normal) return PoucaHistoria($"Máxima de {Texto(hoje, 1)} °C");

        var (dias, media) = DiasForaDoNormal(j, Tmax, ultimo, v => v - normal, 2.5);
        return dias == 0
            ? new($"Temperatura perto do normal: máxima de {Texto(hoje, 1)} °C", false)
            : new($"Temperatura {Texto(Math.Abs(media), 1)} °C {Lado(media)} do normal {NosUltimos(dias)}, com máxima de {Texto(hoje, 1)} °C", media > 0);
    }

    /// <summary>Do último dia lançado para trás, quantos dias seguidos ficaram longe do normal para o mesmo lado, e a diferença média.</summary>
    private static (int Dias, double Media) DiasForaDoNormal(float[] j, int canal, int ultimo, Func<double, double> diferenca, double limite)
    {
        var fora = new List<double>();
        for (var dia = ultimo; dia >= Antes; dia--)
        {
            var valor = Valor(j, dia, canal);
            if (double.IsNaN(valor)) continue;
            var dif = diferenca(valor);
            if (Math.Abs(dif) < limite || (fora.Count > 0 && Math.Sign(dif) != Math.Sign(fora[0]))) break;
            fora.Add(dif);
        }
        return (fora.Count, fora.Count > 0 ? fora.Average() : 0);
    }

    private static int? UltimoLancado(float[] j, int canal)
    {
        for (var dia = JanelaDoModelo.Dias - 1; dia >= Antes; dia--)
            if (!float.IsNaN(Ler(j, dia, canal))) return dia;
        return null;
    }

    /// <summary>Soma dois canais nos últimos dias, só nos dias em que os dois foram lançados.</summary>
    private static (double A, double B) Somar(float[] j, int dias, int canalA, int canalB)
    {
        double a = 0, b = 0;
        for (var dia = JanelaDoModelo.Dias - dias; dia < JanelaDoModelo.Dias; dia++)
        {
            if (float.IsNaN(Ler(j, dia, canalA)) || float.IsNaN(Ler(j, dia, canalB))) continue;
            a += Ler(j, dia, canalA);
            b += Ler(j, dia, canalB);
        }
        return (a, b);
    }

    private static bool PorAve(int canal) => canal <= Agua;

    private static float Ler(float[] janela, int dia, int canal) => janela[dia * JanelaDoModelo.Canais + canal];

    private static double Valor(float[] janela, int dia, int canal)
    {
        double valor = Ler(janela, dia, canal);
        if (!PorAve(canal)) return valor;
        var aves = Ler(janela, dia, Aves);
        return aves > 0 ? valor / aves : double.NaN;
    }

    private static Achado PoucaHistoria(string texto) => new($"{texto}. Ainda há poucos dias para saber o normal", false);

    private static string Texto(double valor, int casas = 0) => valor.ToString("F" + casas, Virgula);

    private static string Lado(double diferenca) => diferenca < 0 ? "abaixo" : "acima";

    private static string NosUltimos(int dias) => dias == 1 ? "no último dia" : $"nos últimos {dias} dias";
}
