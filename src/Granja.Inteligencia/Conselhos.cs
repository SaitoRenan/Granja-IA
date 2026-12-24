using Granja.Dominio;

namespace Granja.Inteligencia;

/// <summary>Transforma a resposta da rede em português e no que olhar primeiro dentro do galinheiro.</summary>
internal static class Conselhos
{
    // Os mesmos textos que a Granja em dia mostra, para o dono não ver dois sistemas falando diferente.
    private const string Agua = "Água: veja se chega até o fim de todas as linhas e se há bico entupido ou vazando";
    private const string Vazamento = "Água: procure vazamento e veja se as fezes estão moles";
    private const string Calor = "Calor: confira ventiladores, cortinas e nebulização. Deixe água fresca e dê a ração nas horas mais frescas";
    private const string Racao = "Ração: veja se faltou no comedouro, se mudou a fórmula ou se há cheiro de mofo ou umidade";
    private const string Sobra = "Ração: confira a pesagem e procure ração caindo fora do comedouro";
    private const string Luz = "Luz: veja se queimou lâmpada, faltou energia ou o relógio das luzes desregulou";
    private const string Praga = "Ácaro e piolho: olhe as penas perto da cloaca de algumas aves e as frestas das gaiolas";
    private const string Idade = "Idade: lote velho ou em muda de penas bota menos. Compare com a idade do lote";
    private const string Sinais = "Aves: procure aves quietas, com falta de ar, diarreia ou crista roxa. Separe as mortas e anote em que parte estavam";
    private const string Veterinario = "Chame o veterinário hoje e conte estes números";
    private const string Emergencia = "Muitas mortes em 3 dias: avise a defesa agropecuária do estado, isole o galinheiro e não mexa nas aves mortas";

    /// <summary>10% das aves mortas em 72 horas é caso suspeito para o Ministério da Agricultura.</summary>
    private const double MortesDeEmergencia = 0.10;

    /// <summary>Do mais provável e rápido de olhar para o mais demorado. Vazio quando a rede não vê problema.</summary>
    public static IReadOnlyList<string> OQueConferir(Causa causa, IReadOnlyList<DiaDoGalinheiro> dias)
    {
        string[] lista = causa switch
        {
            Causa.Agua => [Agua, Racao],
            Causa.Calor => [Calor, Vazamento],
            Causa.Doenca => [Sinais, Agua, Veterinario],
            Causa.Racao => [Racao, Sobra, Agua],
            Causa.Luz => [Luz, Racao],
            Causa.Acaro => [Praga, Idade, Racao],
            _ => [],
        };
        // Esta regra não depende da rede: vale mesmo que ela ache que está tudo normal.
        return MortesEm3Dias(dias) >= MortesDeEmergencia ? [Emergencia, Veterinario, .. lista.Where(x => x != Veterinario)] : lista;
    }

    public static string Explicar(Avaliacao a, IReadOnlyList<Achado> maisPesaram)
    {
        // Nunca 0% nem 100%: a rede não tem certeza de nada.
        var risco = Math.Clamp(Math.Round(a.Risco * 100), 1, 99);
        if (a.CausaProvavel == Causa.Normal) return $"Os números do {a.Galinheiro} estão dentro do esperado (risco de {risco}%).";

        var provas = maisPesaram.Where(x => x.Preocupa).Take(2).Select(x => char.ToLower(x.Texto[0]) + x.Texto[1..]).ToList();
        return $"Risco de {risco}% no {a.Galinheiro}, parecido com {Nome(a.CausaProvavel)}: " + (provas.Count > 0
            ? $"{string.Join("; ", provas)}."
            : "nenhuma medida sozinha explica, foi o conjunto que mudou.");
    }

    private static string Nome(Causa causa) => causa switch
    {
        Causa.Agua => "falta de água",
        Causa.Calor => "estresse por calor",
        Causa.Doenca => "começo de doença",
        Causa.Racao => "problema na ração",
        Causa.Luz => "problema de luz",
        Causa.Acaro => "ácaro ou piolho",
        _ => throw new ArgumentOutOfRangeException(nameof(causa), causa, "Não é um problema."),
    };

    private static double MortesEm3Dias(IReadOnlyList<DiaDoGalinheiro> dias)
    {
        var ultimos = dias.Where(d => dias[^1].Dia.DayNumber - d.Dia.DayNumber < 3).ToList();
        return ultimos[0].AvesVivas > 0 ? ultimos.Sum(d => d.Mortas ?? 0) / (double)ultimos[0].AvesVivas : 0;
    }
}
