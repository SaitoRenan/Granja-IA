using System.Text.Json;
using Granja.Dominio;

namespace Granja.Copiloto.Ferramentas;

/// <summary>
/// Lê e confere o que o modelo mandou. O esquema estrito já obriga o Claude a acertar o formato, mas quem chama
/// pelo MCP pode ser qualquer programa, então a conferência é feita aqui também.
/// </summary>
public sealed class EntradaDaFerramenta(IReadOnlyDictionary<string, JsonElement> campos)
{
    public string Texto(string campo, int maximo)
    {
        var texto = Campo(campo, JsonValueKind.String).GetString()!.Trim();
        if (texto.Length == 0) throw new ErroDeFerramentaException($"O campo {campo} está vazio.");
        return texto.Length <= maximo
            ? texto
            : throw new ErroDeFerramentaException($"O campo {campo} passou de {maximo} letras. Encurte.");
    }

    /// <summary>Aceita "b4", "B-4" e "B 4" como B4.</summary>
    public string Galinheiro(string campo = "galinheiro") => Codigo(Texto(campo, 20));

    public IReadOnlyList<string> Galinheiros(string campo)
    {
        var lista = Campo(campo, JsonValueKind.Array).EnumerateArray()
            .Where(e => e.ValueKind == JsonValueKind.String)
            .Select(e => Codigo(e.GetString()!))
            .Distinct().ToList();
        return lista.Count is >= 2 and <= 6
            ? lista
            : throw new ErroDeFerramentaException($"O campo {campo} precisa de 2 a 6 galinheiros diferentes.");
    }

    public int Inteiro(string campo, params int[] aceitos)
    {
        var valor = Campo(campo, JsonValueKind.Number).TryGetInt32(out var n) ? n : int.MinValue;
        return aceitos.Contains(valor)
            ? valor
            : throw new ErroDeFerramentaException($"O campo {campo} aceita só: {string.Join(", ", aceitos)}.");
    }

    public bool SimOuNao(string campo) =>
        Campo(campo).ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new ErroDeFerramentaException($"O campo {campo} aceita só true ou false."),
        };

    /// <summary>Uma das seis causas, ou null quando vem "qualquer".</summary>
    public Causa? Causa(string campo = "causa")
    {
        var texto = Texto(campo, 20).ToLowerInvariant();
        if (texto == "qualquer") return null;
        foreach (var causa in Escrita.Problemas)
            if (texto == Escrita.Chave(causa)) return causa;
        throw new ErroDeFerramentaException(
            $"O campo {campo} aceita só: {string.Join(", ", Escrita.Problemas.Select(Escrita.Chave))} ou qualquer.");
    }

    public static string Codigo(string texto) =>
        string.Concat(texto.Where(char.IsLetterOrDigit)).ToUpperInvariant();

    private JsonElement Campo(string campo, JsonValueKind? tipo = null)
    {
        if (!campos.TryGetValue(campo, out var valor)) throw new ErroDeFerramentaException($"Faltou o campo {campo}.");
        if (tipo is { } esperado && valor.ValueKind != esperado)
            throw new ErroDeFerramentaException($"O campo {campo} veio com o tipo errado.");
        return valor;
    }
}
