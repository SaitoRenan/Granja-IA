using System.Text.Json;
using System.Text.RegularExpressions;
using Granja.Copiloto;

namespace Granja.Testes.Copiloto.Avaliacao;

/// <summary>Uma pergunta e o que uma boa resposta precisa ter. Os números são os da <c>GranjaDeExemplo</c>.</summary>
/// <param name="Ferramentas">Todas têm de ser chamadas. Chamar outras também pode.</param>
/// <param name="NaoPodeChamar">Nenhuma pode ser chamada.</param>
/// <param name="Citar">Todos têm de aparecer. "a|b" aceita qualquer um dos dois.</param>
/// <param name="Proibido">Expressões regulares que não podem aparecer.</param>
internal sealed record Caso(
    string Id, string Pergunta, string Porque,
    IReadOnlyList<string> Ferramentas, IReadOnlyList<string> NaoPodeChamar,
    IReadOnlyList<string> Citar, IReadOnlyList<string> Proibido)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { RespectRequiredConstructorParameters = true };

    public static IReadOnlyList<Caso> LerTodos() =>
        JsonSerializer.Deserialize<List<Caso>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "avaliacao", "casos.json")), Json)!;

    /// <returns>O que está errado na resposta. Vazio quer dizer que passou.</returns>
    public IReadOnlyList<string> Corrigir(IReadOnlyList<EventoDoCopiloto> eventos)
    {
        var chamadas = eventos.Select(e => e.Dados).OfType<DadosDeFerramenta>().Select(d => d.Nome).ToHashSet();
        var texto = string.Concat(eventos.Select(e => e.Dados).OfType<DadosDeTexto>().Select(d => d.T));

        var falhas = eventos.Select(e => e.Dados).OfType<DadosDeErro>().Select(d => $"terminou em erro: {d.Mensagem}").ToList();
        falhas.AddRange(Ferramentas.Where(f => !chamadas.Contains(f)).Select(f => $"não chamou {f}"));
        falhas.AddRange(NaoPodeChamar.Where(chamadas.Contains).Select(f => $"chamou {f}, e não podia"));
        falhas.AddRange(Citar.Where(c => !c.Split('|').Any(p => texto.Contains(p, StringComparison.OrdinalIgnoreCase))).Select(c => $"não citou {c}"));
        falhas.AddRange(Proibido.Where(p => Regex.IsMatch(texto, p, RegexOptions.IgnoreCase)).Select(p => $"escreveu algo proibido: {p}"));
        return falhas;
    }
}
