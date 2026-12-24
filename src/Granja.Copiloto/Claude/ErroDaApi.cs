using Anthropic.Exceptions;
using Anthropic.Models;

namespace Granja.Copiloto.Claude;

/// <summary>
/// Traduz os erros da API do Claude. A pessoa nunca vê o texto da API: ele é em inglês e muda sem aviso. No log ele
/// vai, porque às vezes só ele conta o motivo, como a falta de crédito.
/// </summary>
internal static class ErroDaApi
{
    public static string ParaPessoa(Exception erro) => erro switch
    {
        AnthropicEnforcedSpendLimitReachedException =>
            "O limite de gasto do mês na conta da Anthropic acabou. O copiloto volta quando o limite for renovado ou aumentado.",
        AnthropicServiceException servico => PeloTipo(Tipo(servico)),
        AnthropicIOException or HttpRequestException or IOException or OperationCanceledException =>
            "Não consegui falar com o Claude. Confira a internet do servidor e tente de novo.",
        _ => "O copiloto falhou. O motivo está no log do servidor.",
    };

    public static string ParaLog(Exception erro) => erro switch
    {
        AnthropicApiException api => $"{Tipo(api)} (HTTP {(int)api.StatusCode}, pedido {api.RequestID ?? "sem número"}): {api.ApiMessage}",
        AnthropicServiceException servico => $"{Tipo(servico)} no meio da resposta",
        AnthropicException => erro.GetType().Name,
        // Não veio da API: é rede ou defeito nosso, e aí o caminho completo do erro ajuda e não traz o pedido.
        _ => erro.ToString(),
    };

    private static string PeloTipo(string tipo) => tipo switch
    {
        "authentication_error" or "permission_error" =>
            "A chave da API do Claude não foi aceita. Quem cuida do servidor precisa conferir a chave.",
        "billing_error" =>
            "A conta da Anthropic está sem crédito. O copiloto volta quando houver saldo.",
        "rate_limit_error" =>
            "Muitas perguntas em pouco tempo. Espere um minuto e tente de novo.",
        "overloaded_error" or "api_error" or "timeout_error" =>
            "O Claude está fora do ar ou sobrecarregado agora. Tente de novo daqui a pouco.",
        "not_found_error" =>
            "O modelo configurado para o copiloto não existe ou não está liberado nesta conta.",
        _ => "O Claude não aceitou o pedido. Pode ser falta de crédito na conta da Anthropic; o motivo está no log do servidor.",
    };

    /// <summary>Um intermediário na rede pode responder sem o corpo padrão. Aí o que sobra é o código HTTP.</summary>
    private static string Tipo(AnthropicServiceException erro) =>
        erro.Type?.Raw() ?? (erro as AnthropicApiException)?.StatusCode switch
        {
            System.Net.HttpStatusCode.Unauthorized => "authentication_error",
            System.Net.HttpStatusCode.Forbidden => "permission_error",
            System.Net.HttpStatusCode.TooManyRequests => "rate_limit_error",
            >= System.Net.HttpStatusCode.InternalServerError => "api_error",
            _ => "desconhecido",
        };
}
