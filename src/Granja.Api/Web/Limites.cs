using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Granja.Api.Web;

/// <summary>Quantos pedidos por minuto cada endereço pode fazer nas rotas que custam caro ou são alvo de abuso.</summary>
public static class Limites
{
    public const string Entrar = "entrar";
    public const string Simulacao = "simulacao";
    public const string Copiloto = "copiloto";

    public static IServiceCollection AddLimites(this IServiceCollection servicos, IConfiguration configuracao) =>
        servicos.AddRateLimiter(o =>
        {
            PorMinuto(Entrar, 10);
            PorMinuto(Simulacao, 60);
            PorMinuto(Copiloto, 10);

            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = (c, _) =>
            {
                if (c.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
                    c.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(espera.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                return ValueTask.CompletedTask;
            };

            void PorMinuto(string nome, int padrao)
            {
                var limite = configuracao.GetValue($"Limites:{nome}", padrao);
                o.AddPolicy(nome, http => RateLimitPartition.GetFixedWindowLimiter(
                    http.Connection.RemoteIpAddress?.ToString() ?? "",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = limite, Window = TimeSpan.FromMinutes(1) }));
            }
        });
}
