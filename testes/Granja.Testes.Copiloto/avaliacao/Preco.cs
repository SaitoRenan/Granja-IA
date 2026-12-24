using Granja.Copiloto.Claude;
using Granja.Copiloto.Ferramentas;

namespace Granja.Testes.Copiloto.Avaliacao;

/// <summary>Dólares por milhão de tokens.</summary>
internal sealed record Preco(decimal Entrada, decimal GravarNoCache, decimal LerDoCache, decimal Saida)
{
    /// <summary>Conferido em 24/12/2026 em platform.claude.com/docs/en/about-claude/pricing.</summary>
    public static Preco? De(string modelo) => modelo switch
    {
        "claude-opus-5-6" => new(4m, 5m, 0.20m, 20m),
        "claude-sonnet-5-6" => new(2m, 2.50m, 0.10m, 10m),
        "claude-haiku-5-5" => new(0.10m, 0.125m, 0.01m, 0.50m), // até 100 mil tokens por pedido, e aqui são poucos mil
        _ => null,
    };

    public decimal Custo(UsoDeTokens uso) =>
        (uso.Entrada * Entrada + uso.GravadosNoCache * GravarNoCache + uso.LidosDoCache * LerDoCache + uso.Saida * Saida) / 1_000_000m;
}

internal static class Estimativa
{
    // Chutes, até alguém medir: uma pergunta típica dá 3 voltas, e cada volta traz isto de novo e escreve isto.
    private const int Voltas = 3;
    private const int TokensNovosPorVolta = 1500;
    private const int TokensEscritosPorVolta = 600;
    private const int LetrasPorToken = 3;

    public static decimal De(int casos, Preco preco)
    {
        var letras = Instrucoes.DoSistema.Length + Catalogo.DoCopiloto.Sum(f => f.Descricao.Length + f.Esquema.ToString().Length);
        long fixos = letras / LetrasPorToken;
        long voltas = casos * Voltas;
        return preco.Custo(new UsoDeTokens(
            Entrada: 0,
            GravadosNoCache: fixos + voltas * TokensNovosPorVolta,
            LidosDoCache: voltas * fixos,
            Saida: voltas * TokensEscritosPorVolta));
    }
}
