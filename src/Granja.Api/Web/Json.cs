using System.Text.Json;
using System.Text.Json.Serialization;

namespace Granja.Api.Web;

public static class Json
{
    /// <summary>
    /// Causa "agua" em vez de 1. O ASP.NET tem três lugares que escrevem JSON (controllers, minimal APIs e SignalR);
    /// os três passam por aqui para a tela receber sempre o mesmo formato.
    /// </summary>
    public static void Configurar(JsonSerializerOptions opcoes)
    {
        opcoes.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        opcoes.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
    }
}
