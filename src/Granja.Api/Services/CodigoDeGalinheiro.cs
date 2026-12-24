namespace Granja.Api.Services;

public static class CodigoDeGalinheiro
{
    /// <summary>"b4 " vira "B4". O MySQL não liga para maiúscula e o SQLite liga; arrumando antes, os dois respondem igual.</summary>
    public static string Arrumar(string codigo) => codigo.Trim().ToUpperInvariant();
}
