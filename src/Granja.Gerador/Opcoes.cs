using System.Globalization;

namespace Granja.Gerador;

/// <summary>As opções da linha de comando. Todas são <c>--nome valor</c>.</summary>
public sealed record Opcoes(
    string Saida, int GranjasTreino, int GranjasValidacao, int GranjasTeste, int GranjasAlteradas, int Galinheiros, int Dias, int Semente)
{
    public const string Ajuda =
        "Uso: --saida <pasta> [--granjas-treino 60] [--granjas-validacao 15] [--granjas-teste 20] " +
        "[--granjas-alteradas 20] [--galinheiros 12] [--dias 240] [--semente 2026]";

    public static Opcoes Ler(string[] args)
    {
        var valores = new Dictionary<string, string>();
        for (var i = 0; i < args.Length; i += 2)
        {
            if (!args[i].StartsWith("--") || i + 1 == args.Length) throw new ArgumentException($"Não entendi \"{args[i]}\".");
            valores[args[i]] = args[i + 1];
        }

        int Numero(string nome, int padrao, int min, int max)
        {
            if (!valores.Remove(nome, out var texto)) return padrao;
            return int.TryParse(texto, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= min && n <= max
                ? n
                : throw new ArgumentException($"{nome} precisa ser um número de {min} a {max}.");
        }

        if (!valores.Remove("--saida", out var saida)) throw new ArgumentException("Falta dizer a pasta em --saida.");
        var opcoes = new Opcoes(
            saida,
            Numero("--granjas-treino", 60, 0, GeradorDeDados.MaximoDeGranjas),
            Numero("--granjas-validacao", 15, 0, GeradorDeDados.MaximoDeGranjas),
            Numero("--granjas-teste", 20, 0, GeradorDeDados.MaximoDeGranjas),
            Numero("--granjas-alteradas", 20, 0, GeradorDeDados.MaximoDeGranjas),
            Numero("--galinheiros", 12, 1, 20),
            Numero("--dias", 240, 1, 3650),
            Numero("--semente", 2026, int.MinValue, int.MaxValue));
        // O que sobrou não tem nome conhecido. Melhor parar do que gerar dados com um erro de digitação.
        if (valores.Count > 0) throw new ArgumentException($"Opção desconhecida: {valores.Keys.First()}.");
        return opcoes;
    }
}
