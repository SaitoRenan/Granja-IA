using System.Text.Json;
using Granja.Dominio;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Granja.Copiloto.Ferramentas;

/// <summary>Roda uma ferramenta e transforma qualquer falha em uma resposta que o modelo entende.</summary>
public sealed class CaixaDeFerramentas(IServiceScopeFactory escopos, ILogger<CaixaDeFerramentas> log)
{
    public async Task<RespostaDaFerramenta> ExecutarAsync(
        IReadOnlyList<Ferramenta> permitidas, string nome, IReadOnlyDictionary<string, JsonElement> entrada,
        CancellationToken ct)
    {
        var ferramenta = permitidas.FirstOrDefault(f => f.Nome == nome);
        if (ferramenta is null) return RespostaDaFerramenta.DeErro($"A ferramenta {nome} não existe aqui.");

        // Cada chamada tem o próprio escopo, e com ele a própria conexão com o banco. O modelo pede ferramentas ao
        // mesmo tempo, e um DbContext do EF Core não aceita duas consultas juntas.
        await using var escopo = escopos.CreateAsyncScope();
        try
        {
            var granja = escopo.ServiceProvider.GetRequiredService<IConsultaGranja>();
            return await ferramenta.Executar(granja, new EntradaDaFerramenta(entrada), ct);
        }
        catch (ErroDeFerramentaException erro)
        {
            return RespostaDaFerramenta.DeErro(erro.Message);
        }
        catch (Exception erro) when (!ct.IsCancellationRequested)
        {
            log.LogError(erro, "A ferramenta {Ferramenta} falhou.", nome);
            return RespostaDaFerramenta.DeErro("Não consegui ler os dados da granja agora.");
        }
    }
}
