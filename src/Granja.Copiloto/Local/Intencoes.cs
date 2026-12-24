using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Granja.Copiloto.Ferramentas;
using Granja.Dominio;

namespace Granja.Copiloto.Local;

/// <summary>As ferramentas a chamar, em ordem, e como virar o que elas leram em uma frase.</summary>
internal sealed record Plano(
    IReadOnlyList<(string Ferramenta, Dictionary<string, object> Campos)> Chamadas,
    Func<IReadOnlyList<RespostaDaFerramenta>, string> Frase);

/// <summary>Descobre o que a pessoa quer pelas palavras da pergunta. A ordem importa: a primeira que serve ganha.</summary>
internal static partial class Intencoes
{
    public const string OQueSei =
        "Estou no modo local, sem inteligência artificial de conversa, e só reconheço algumas perguntas: " +
        "\"resumo do dia\", \"por que o B4 está caindo?\", \"previsão do B4\", \"comparar B4 e B5\", \"alertas\" e " +
        "\"o que resolveu da última vez?\".";

    public static Plano Planejar(string pergunta)
    {
        var texto = SemAcento(pergunta);
        var galinheiros = CodigoDeGalinheiro().Matches(texto).Select(m => EntradaDaFerramenta.Codigo(m.Value)).Distinct().ToList();

        if (Tem(texto, "remedio", "dose", "vacina", "antibiotico", "medicamento", "veneno"))
            return So("Remédio, vacina e dose são com o veterinário, e eu não indico nenhum. Para a conversa com ele, " +
                "pergunte aqui, por exemplo, \"por que o B4 está caindo?\" e leve os números.");

        if (Tem(texto, "resolveu", "resolvido", "resolver", "ultima vez", "funcionou"))
            return new([("chamados_resolvidos", new() { ["causa"] = Causa(texto) })],
                lidas => Frases.OQueResolveu(lidas[0], galinheiros.FirstOrDefault()));

        if (Tem(texto, "alerta", "aviso", "pendente"))
            return new([("listar_alertas", new() { ["so_abertos"] = true })], lidas => Frases.Alertas(lidas[0]));

        if (galinheiros.Count > 1)
            return new([("comparar_galinheiros", new() { ["galinheiros"] = galinheiros })], lidas => Frases.Comparacao(lidas[0]));

        if (Tem(texto, "previsao", "prever", "previsto", "amanha", "proximos dias", "semana que vem", "vai ficar", "vai melhorar", "vai piorar"))
            return galinheiros is [var previsto]
                ? new([("previsao_do_galinheiro", new() { ["galinheiro"] = previsto })], lidas => Frases.Previsao(lidas[0]))
                : So("De qual galinheiro? Escreva, por exemplo, \"previsão do B4\".");

        if (galinheiros is [var codigo])
            return new(
                [
                    ("diagnostico_do_galinheiro", new() { ["galinheiro"] = codigo }),
                    ("detalhe_do_galinheiro", new() { ["galinheiro"] = codigo, ["dias"] = 14 }),
                ],
                lidas => Frases.Diagnostico(lidas[0], lidas[1]));

        if (Tem(texto, "resumo", "hoje", "granja", "o dia", "caindo", "caiu", "atencao", "problema"))
            return new([("resumo_da_granja", [])], lidas => Frases.Resumo(lidas[0]));

        return So("Não entendi. " + OQueSei);
    }

    private static Plano So(string frase) => new([], _ => frase);

    private static bool Tem(string texto, params string[] palavras) =>
        palavras.Any(p => Regex.IsMatch(texto, $@"\b{p}"));

    /// <summary>A causa citada na pergunta, no nome que a ferramenta aceita.</summary>
    private static string Causa(string texto)
    {
        foreach (var causa in Escrita.Problemas)
            if (Tem(texto, Escrita.Chave(causa))) return Escrita.Chave(causa);
        return "qualquer";
    }

    private static string SemAcento(string texto) => string.Concat(
        texto.ToLowerInvariant().Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));

    /// <summary>Uma letra colada em um ou dois números: b4, B-4, a12.</summary>
    [GeneratedRegex(@"\b[a-z]-?\d{1,2}\b")]
    private static partial Regex CodigoDeGalinheiro();
}
