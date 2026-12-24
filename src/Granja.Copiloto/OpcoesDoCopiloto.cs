using Microsoft.Extensions.Configuration;

namespace Granja.Copiloto;

/// <summary>
/// O que dá para configurar. É uma classe comum, e não um record, porque o ToString de um record
/// escreveria a chave em qualquer log por descuido.
/// </summary>
public sealed class OpcoesDoCopiloto
{
    /// <summary>
    /// Custa US$ 4 por milhão de tokens lidos e US$ 20 por milhão escritos. Uma pergunta com duas ou três voltas deve
    /// ficar em poucos centavos de dólar (estimativa; o comando "avaliar" dos testes mede de verdade). Para gastar
    /// menos, troque Copiloto:Modelo por um mais barato e rode a avaliação para ver se a qualidade se mantém.
    /// </summary>
    public const string ModeloPadrao = "claude-opus-5-6";

    public bool Ligado { get; init; } = true;

    /// <summary>Null liga o modo local.</summary>
    public string? Chave { get; init; }

    public string Modelo { get; init; } = ModeloPadrao;

    /// <summary>Quanto o modelo pensa antes de responder: low, medium, high, xhigh ou max.</summary>
    public string Esforco { get; init; } = "medium";

    /// <summary>Só para testes: um servidor falso no lugar da API do Claude.</summary>
    public string? Endereco { get; init; }

    /// <summary>Quantas vezes o modelo pode ser chamado para responder uma pergunta.</summary>
    public int MaximoDeVoltas { get; init; } = 6;

    /// <summary>Tokens que o modelo pode escrever em uma pergunta, somando todas as voltas e o que ele pensa.</summary>
    public int MaximoDeTokens { get; init; } = 16_000;

    /// <summary>
    /// <c>Copiloto:Chave</c> (user-secrets) vale mais que <c>ANTHROPIC_API_KEY</c>. Deixar <c>Copiloto:Chave</c> vazia
    /// força o modo local mesmo em um computador que tem a variável de ambiente.
    /// </summary>
    public static OpcoesDoCopiloto Ler(IConfiguration configuracao)
    {
        var padrao = new OpcoesDoCopiloto();
        var secao = configuracao.GetSection("Copiloto");
        var chave = secao["Chave"] ?? configuracao["ANTHROPIC_API_KEY"];
        return new OpcoesDoCopiloto
        {
            Ligado = !string.Equals(secao["Ligado"], "false", StringComparison.OrdinalIgnoreCase),
            Chave = string.IsNullOrWhiteSpace(chave) ? null : chave.Trim(),
            Modelo = Texto(secao["Modelo"], padrao.Modelo),
            Esforco = Texto(secao["Esforco"], padrao.Esforco),
            Endereco = string.IsNullOrWhiteSpace(secao["Endereco"]) ? null : secao["Endereco"],
            MaximoDeVoltas = Inteiro(secao["MaximoDeVoltas"], padrao.MaximoDeVoltas),
            MaximoDeTokens = Inteiro(secao["MaximoDeTokens"], padrao.MaximoDeTokens),
        };
    }

    private static string Texto(string? valor, string padrao) => string.IsNullOrWhiteSpace(valor) ? padrao : valor.Trim();

    private static int Inteiro(string? valor, int padrao) => int.TryParse(valor, out var n) && n > 0 ? n : padrao;
}
