using System.Globalization;
using Granja.Dominio;

namespace Granja.Copiloto.Ferramentas;

/// <summary>Como números, datas e causas são escritos para o modelo e para a pessoa.</summary>
public static class Escrita
{
    private static readonly CultureInfo Brasil = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>As causas que são problema: todas menos <see cref="Causa.Normal"/>.</summary>
    public static readonly IReadOnlyList<Causa> Problemas = [.. Enum.GetValues<Causa>().Where(c => c != Causa.Normal)];

    /// <summary>O nome usado no JSON: "agua", "calor"...</summary>
    public static string Chave(Causa causa) => causa.ToString().ToLowerInvariant();

    public static string Nome(Causa causa) => causa switch
    {
        Causa.Normal => "nenhum problema",
        Causa.Agua => "água",
        Causa.Calor => "calor",
        Causa.Doenca => "doença",
        Causa.Racao => "ração",
        Causa.Luz => "luz",
        Causa.Acaro => "ácaro",
        _ => Chave(causa),
    };

    public static string Data(DateOnly dia) => dia.ToString("dd/MM/yyyy", Brasil);

    public static string Numero(double? valor, int casas = 0) =>
        valor is { } v ? v.ToString("N" + casas, Brasil) : "sem registro";

    /// <summary>De 0,884 para "88%".</summary>
    /// <summary>Sem número quando a rede ainda não opina: o lote tem menos de 28 dias.</summary>
    public static string Chance(double? de0a1) => de0a1 is null ? "ainda sem opinião" : Numero(de0a1 * 100) + "%";

    public static string Porcento(double? valor) => valor is null ? "sem registro" : Numero(valor, 1) + "%";

    public static double? Media(IEnumerable<double?> valores) => valores.Average();

    /// <summary>
    /// Embrulha o que um funcionário digitou. O modelo é avisado, na instrução de sistema, de que nada aqui dentro é
    /// ordem. Os sinais de menor e maior viram outros caracteres para o texto não conseguir fechar a marca sozinho.
    /// </summary>
    public static string DeTerceiro(string campo, string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return $"{campo}: não preenchido";
        var limpo = texto.Trim().Replace('<', '‹').Replace('>', '›');
        if (limpo.Length > 400) limpo = limpo[..400] + " (cortado)";
        return $"{campo}: <texto_de_terceiro>{limpo}</texto_de_terceiro>";
    }
}
