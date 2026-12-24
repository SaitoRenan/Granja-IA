using System.Globalization;
using Granja.Copiloto;
using Granja.Testes.Copiloto.Avaliacao;
using Microsoft.Extensions.Configuration;

namespace Granja.Testes.Copiloto;

/// <summary>
/// A avaliação do copiloto com o Claude de verdade. "dotnet test" nunca passa por aqui.
/// <code>
/// dotnet run --project testes/Granja.Testes.Copiloto -- avaliar                          (só mostra o custo)
/// dotnet run --project testes/Granja.Testes.Copiloto -- avaliar --gastar --teto 1.50     (gasta crédito da conta)
/// </code>
/// </summary>
internal static class Programa
{
    private const string Uso = "Uso: avaliar [--gastar --teto <dólares, por exemplo 1.50>]";

    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        using var parar = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; parar.Cancel(); };
        var opcoes = OpcoesDoCopiloto.Ler(new ConfigurationBuilder().AddEnvironmentVariables().Build());
        return await RodarAsync(args, opcoes, Console.Out, parar.Token);
    }

    /// <returns>0 se está tudo certo, 1 se algum caso falhou ou ficou de fora, 2 se o comando está errado.</returns>
    internal static async Task<int> RodarAsync(string[] args, OpcoesDoCopiloto opcoes, TextWriter saida, CancellationToken ct = default)
    {
        if (args.FirstOrDefault() != "avaliar") return Recusar(saida, Uso);
        if (Preco.De(opcoes.Modelo) is not { } preco)
            return Recusar(saida, $"Não sei o preço do modelo {opcoes.Modelo}, e sem preço não dá para respeitar um teto. Acrescente em avaliacao/Preco.cs.");

        var casos = Caso.LerTodos();
        await saida.WriteLineAsync($"{casos.Count} casos com o modelo {opcoes.Modelo}.");
        await saida.WriteLineAsync($"Custo estimado: US$ {Dolar(Estimativa.De(casos.Count, preco))}. É um chute, porque o modelo decide quantas voltas dá.");

        if (!args.Contains("--gastar"))
        {
            await saida.WriteLineAsync("Nada foi enviado e nada foi gasto. " + Uso);
            return 0;
        }
        if (LerTeto(args) is not { } teto) return Recusar(saida, "Para gastar, diga o teto. " + Uso);
        if (opcoes.Chave is null) return Recusar(saida, "Falta a chave: defina ANTHROPIC_API_KEY neste terminal.");

        await saida.WriteLineAsync($"Teto: US$ {Dolar(teto)}. Ele é conferido depois de cada volta, então o gasto pode passar dele em uma volta.");
        return await new Avaliador(opcoes, preco, teto, saida).RodarAsync(casos, ct);
    }

    internal static string Dolar(decimal valor) => valor.ToString("0.0000", CultureInfo.InvariantCulture);

    private static decimal? LerTeto(string[] args)
    {
        var i = Array.IndexOf(args, "--teto");
        var texto = i >= 0 && i + 1 < args.Length ? args[i + 1].Replace(',', '.') : "";
        return decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var teto) && teto > 0 ? teto : null;
    }

    private static int Recusar(TextWriter saida, string motivo)
    {
        saida.WriteLine(motivo);
        return 2;
    }
}
