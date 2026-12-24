using Granja.Copiloto;
using Granja.Copiloto.Claude;
using Granja.Copiloto.Ferramentas;
using Granja.Dominio;
using Granja.Testes.Copiloto.Apoio;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Granja.Testes.Copiloto.Avaliacao;

/// <summary>Faz cada pergunta ao copiloto de verdade, com a granja de exemplo, e para quando o gasto chega no teto.</summary>
internal sealed class Avaliador(OpcoesDoCopiloto opcoes, Preco preco, decimal teto, TextWriter saida)
{
    private decimal gasto;

    /// <returns>0 se todos passaram, 1 se algum falhou ou ficou de fora.</returns>
    public async Task<int> RodarAsync(IReadOnlyList<Caso> casos, CancellationToken ct)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        await using var servicos = new ServiceCollection()
            .AddSingleton<IConsultaGranja, GranjaDeExemplo>().BuildServiceProvider();
        var caixa = new CaixaDeFerramentas(servicos.GetRequiredService<IServiceScopeFactory>(), NullLogger<CaixaDeFerramentas>.Instance);
        var copiloto = new CopilotoClaude(Registro.CriarCliente(opcoes), opcoes, caixa, NullLogger<CopilotoClaude>.Instance, uso =>
        {
            gasto += preco.Custo(uso);
            if (gasto >= teto) limite.Cancel();
        });

        var (passaram, feitos) = (0, 0);
        foreach (var caso in casos)
        {
            if (limite.IsCancellationRequested) break;
            if (await PerguntarAsync(copiloto, caso, limite.Token) is not { } falhas) break;
            feitos++;
            if (falhas.Count == 0) passaram++;
            await saida.WriteLineAsync($"{(falhas.Count == 0 ? "passou" : "FALHOU")}  {caso.Id}  (total US$ {Programa.Dolar(gasto)})");
            foreach (var falha in falhas) await saida.WriteLineAsync($"        {falha}");
        }

        if (feitos < casos.Count)
            await saida.WriteLineAsync($"Parou antes do fim: {casos.Count - feitos} casos não foram medidos" + (gasto >= teto ? " porque o teto acabou." : "."));
        await saida.WriteLineAsync($"Passaram {passaram} de {feitos} medidos. Gasto: US$ {Programa.Dolar(gasto)}.");
        return passaram == casos.Count ? 0 : 1;
    }

    /// <returns>Null se foi interrompido: um caso pela metade não conta como certo nem como errado.</returns>
    private static async Task<IReadOnlyList<string>?> PerguntarAsync(ICopiloto copiloto, Caso caso, CancellationToken ct)
    {
        var eventos = new List<EventoDoCopiloto>();
        try
        {
            await foreach (var evento in copiloto.ResponderAsync([new(MensagemDoCopiloto.Pessoa, caso.Pergunta)], ct)) eventos.Add(evento);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        return caso.Corrigir(eventos);
    }
}
