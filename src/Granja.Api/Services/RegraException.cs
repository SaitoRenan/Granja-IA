namespace Granja.Api.Services;

/// <summary>Uma regra do sistema foi quebrada. O texto vai direto para a tela.</summary>
public sealed class RegraException(string mensagem, int status = StatusCodes.Status409Conflict) : Exception(mensagem)
{
    public int Status { get; } = status;

    public static RegraException NaoEncontrado(string mensagem) => new(mensagem, StatusCodes.Status404NotFound);

    public static RegraException Invalido(string mensagem) => new(mensagem, StatusCodes.Status400BadRequest);
}
