using System.Text.Json;
using Granja.Dominio;

namespace Granja.Inteligencia;

/// <summary>O modelo.json que o treino escreve. Só a parte que o C# precisa conferir.</summary>
internal sealed record ArquivoDoModelo(
    string? Versao, DateTime TreinadoEm, int Dias, int Horizonte, IReadOnlyList<string>? Canais, IReadOnlyList<string>? Classes, double Limiar)
{
    public const int DiasPrevistos = 7;

    /// <summary>As causas do enum, na ordem do número delas, escritas como no Python.</summary>
    public static readonly IReadOnlyList<string> ClassesEsperadas =
        [.. Enum.GetValues<Causa>().Order().Select(c => c.ToString().ToLowerInvariant())];

    public static ArquivoDoModelo Ler(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<ArquivoDoModelo>(json, JsonSerializerOptions.Web)
                ?? throw new InvalidDataException("O modelo.json está vazio.");
        }
        catch (JsonException erro)
        {
            throw new InvalidDataException($"Não consegui ler o modelo.json: {erro.Message}", erro);
        }
    }

    /// <summary>
    /// Se a ordem dos canais ou das causas mudar no treino, a rede continua respondendo, só que tudo errado
    /// (água vira ração, luz vira ácaro) e sem erro nenhum. Por isso conferimos antes de usar.
    /// </summary>
    public void Conferir()
    {
        Exigir(Dias == JanelaDoModelo.Dias, $"a rede olha {Dias} dias e o programa monta {JanelaDoModelo.Dias}");
        Exigir(Horizonte == DiasPrevistos, $"a rede prevê {Horizonte} dias e o programa espera {DiasPrevistos}");
        MesmaOrdem("canais", Canais, JanelaDoModelo.Nomes);
        MesmaOrdem("classes", Classes, ClassesEsperadas);
        Exigir(Limiar is > 0 and < 1, $"o limiar precisa ficar entre 0 e 1, e veio {Limiar}");
    }

    private static void MesmaOrdem(string nome, IReadOnlyList<string>? veio, IReadOnlyList<string> esperado) =>
        Exigir(veio is not null && veio.SequenceEqual(esperado),
            $"{nome} vieram como [{string.Join(", ", veio ?? [])}] e o programa espera [{string.Join(", ", esperado)}]");

    public static void Exigir(bool certo, string problema)
    {
        if (!certo) throw new InvalidDataException($"Os arquivos do modelo não combinam com o programa: {problema}. Exporte de novo pelo treino.");
    }
}
