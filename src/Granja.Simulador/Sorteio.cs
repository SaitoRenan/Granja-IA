namespace Granja.Simulador;

/// <summary>Um intervalo de onde sai um valor sorteado.</summary>
public readonly record struct Faixa(double Min, double Max);

/// <summary>Para que serve cada sorteio. Um uso não gasta os números do outro. Mudar a ordem daqui muda todas as granjas.</summary>
internal enum Uso { Clima, Galinheiro, Lote, Corpo, Mortes, Caderno, Problemas, Pedidos, GranjaToda }

/// <summary>
/// Sorteio próprio (algoritmo SplitMix64). O System.Random pode mudar de uma versão do .NET para outra,
/// e aí a mesma semente deixaria de dar a mesma granja.
/// Pelo mesmo motivo a simulação só usa as quatro operações: Math.Sin e Math.Exp podem variar entre máquinas.
/// </summary>
internal sealed class Sorteio
{
    private ulong _estado;

    /// <summary>
    /// Cada galinheiro, em cada dia, tem o seu sorteio. Por isso um problema pedido no B4 não muda nada no B5,
    /// e dá para comparar a mesma granja com e sem o problema.
    /// </summary>
    public Sorteio(int semente, Uso uso, int galinheiro = 0, int dia = 0)
    {
        _estado = (uint)semente;
        _estado = Proximo() ^ (uint)uso;
        _estado = Proximo() ^ (uint)galinheiro;
        _estado = Proximo() ^ (uint)dia;
    }

    /// <summary>De 0 (incluído) a 1 (fora).</summary>
    public double Numero() => (Proximo() >> 11) * (1.0 / (1UL << 53));

    public bool Chance(double chance) => Numero() < chance;

    public double Entre(double min, double max) => min + (max - min) * Numero();

    public double Entre(Faixa f) => Entre(f.Min, f.Max);

    /// <summary>Inteiro de min a max, com os dois incluídos.</summary>
    public int Inteiro(int min, int max) => min + (int)(Numero() * (max - min + 1));

    /// <summary>Curva de sino com média 0 e desvio 1. A soma de 12 números de 0 a 1, menos 6, chega bem perto.</summary>
    public double Sino()
    {
        var soma = -6.0;
        for (var i = 0; i < 12; i++) soma += Numero();
        return soma;
    }

    private ulong Proximo()
    {
        _estado += 0x9E3779B97F4A7C15;
        var z = _estado;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }
}
