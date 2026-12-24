using System.ComponentModel.DataAnnotations;
using Granja.Api.Services;
using Granja.Dominio;
using Microsoft.AspNetCore.Mvc;

namespace Granja.Api.Controllers;

// Só leitura, e livre para todos. A conta fica nos serviços; aqui só entra pedido e sai resposta.
[ApiController, Route("api")]
public sealed class GranjaController(IConsultaGranja consulta) : ControllerBase
{
    /// <summary>A granja inteira hoje, com um resumo de cada galinheiro.</summary>
    [HttpGet("granja")]
    public Task<ResumoGranja> Resumo(CancellationToken ct) => consulta.ResumoAsync(ct);

    /// <summary>Um galinheiro dia a dia, de 7 a 180 dias.</summary>
    [HttpGet("galinheiros/{codigo}")]
    public async Task<DetalheGalinheiro> Galinheiro(
        string codigo,
        [Range(ServicoDeConsulta.DiasNoMinimo, ServicoDeConsulta.DiasNoMaximo, ErrorMessage = "Peça de 7 a 180 dias.")] int dias = 60,
        CancellationToken ct = default) =>
        await consulta.GalinheiroAsync(codigo, dias, ct) ?? throw NaoExiste();

    /// <summary>O que a rede acha que está acontecendo, o que pesou e o que conferir. 204 se o lote ainda não tem 28 dias.</summary>
    [HttpGet("galinheiros/{codigo}/diagnostico")]
    [ProducesResponseType<Diagnostico>(StatusCodes.Status200OK), ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Diagnostico(string codigo, CancellationToken ct) =>
        await OpiniaoAsync(codigo, await consulta.DiagnosticoAsync(codigo, ct), ct);

    /// <summary>A produção prevista para os próximos 7 dias. 204 se o lote ainda não tem 28 dias.</summary>
    [HttpGet("galinheiros/{codigo}/previsao")]
    [ProducesResponseType<Previsao>(StatusCodes.Status200OK), ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Previsao(string codigo, CancellationToken ct) =>
        await OpiniaoAsync(codigo, await consulta.PrevisaoAsync(codigo, ct), ct);

    /// <summary>Sem opinião pode ser galinheiro que não existe (404) ou lote novo demais para a rede (204).</summary>
    private async Task<IActionResult> OpiniaoAsync(string codigo, object? opiniao, CancellationToken ct)
    {
        if (opiniao is not null) return Ok(opiniao);
        return await consulta.GalinheiroAsync(codigo, ServicoDeConsulta.DiasNoMinimo, ct) is null ? throw NaoExiste() : NoContent();
    }

    private static RegraException NaoExiste() => RegraException.NaoEncontrado("Esse galinheiro não existe.");
}
