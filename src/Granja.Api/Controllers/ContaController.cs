using System.Security.Claims;
using Granja.Api.Models;
using Granja.Api.Services;
using Granja.Api.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Granja.Api.Controllers;

[ApiController, Route("api")]
public sealed class ContaController(ServicoDeUsuarios usuarios, ILogger<ContaController> log) : ControllerBase
{
    /// <summary>Quem está logado, ou 401.</summary>
    [HttpGet("eu"), Authorize]
    public EuVista Eu() => new(User.Identity!.Name!, User.FindFirstValue(ClaimTypes.Role)!);

    // Depois de entrar, o navegador guarda um cookie e manda em todo pedido. O JavaScript não consegue ler esse cookie.
    /// <summary>Confere a senha e deixa a pessoa logada por 7 dias.</summary>
    [HttpPost("entrar"), EnableRateLimiting(Limites.Entrar)]
    public async Task<EuVista> Entrar(EntrarPedido pedido, CancellationToken ct)
    {
        var usuario = await usuarios.ConferirAsync(pedido.Usuario, pedido.Senha, ct);
        if (usuario is null)
        {
            // Sem escrever o que foi digitado: é comum a pessoa colar a senha no campo do usuário.
            log.LogWarning("Tentativa de entrar recusada.");
            throw new RegraException("Usuário ou senha errados.", StatusCodes.Status401Unauthorized);
        }

        var identidade = new ClaimsIdentity(
            [new(ClaimTypes.Name, usuario.Nome), new(ClaimTypes.Role, usuario.Papel)], CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identidade));
        return new(usuario.Nome, usuario.Papel);
    }

    /// <summary>Apaga o cookie de login.</summary>
    [HttpPost("sair")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Sair()
    {
        await HttpContext.SignOutAsync();
        return NoContent();
    }
}
