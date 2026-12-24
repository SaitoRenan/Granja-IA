using System.ComponentModel.DataAnnotations;
using Granja.Copiloto;
using Granja.Dominio;

namespace Granja.Api.Models;

// O que a tela manda para a API. As anotações conferem os dados antes de o Controller rodar.

public sealed record EntrarPedido(
    [Required(ErrorMessage = "Escreva o usuário."), StringLength(40, ErrorMessage = "O usuário passa de 40 letras.")] string Usuario,
    [Required(ErrorMessage = "Escreva a senha."), StringLength(200, ErrorMessage = "A senha passa de 200 letras.")] string Senha);

public sealed record RetornoPedido(
    [Required(ErrorMessage = "Diga se havia um problema.")] bool? Confirmado,
    Causa? CausaReal,
    [StringLength(500, ErrorMessage = "A observação passa de 500 letras.")] string? Observacao) : IValidatableObject
{
    // Este retorno serve para treinar a rede de novo. Uma resposta que se contradiz ensinaria errado.
    public IEnumerable<ValidationResult> Validate(ValidationContext contexto)
    {
        if (Confirmado == true && CausaReal == Causa.Normal)
            yield return new("Se havia um problema, a causa não pode ser \"normal\".", [nameof(CausaReal)]);
        if (Confirmado == false && CausaReal is not (null or Causa.Normal))
            yield return new("Se foi alarme falso, não escolha uma causa.", [nameof(CausaReal)]);
    }
}

public sealed record ChamadoPedido(
    [Required(ErrorMessage = "Escolha o galinheiro.")] string Galinheiro,
    Causa? Causa,
    [Required(ErrorMessage = "Escreva o título."), StringLength(80, ErrorMessage = "O título passa de 80 letras.")] string Titulo,
    [StringLength(1000, ErrorMessage = "O texto passa de 1000 letras.")] string? Texto,
    [Range(1, 3, ErrorMessage = "A urgência vai de 1 a 3.")] int Urgencia);

public sealed record ResolverPedido(
    [Required(ErrorMessage = "Escreva o que foi feito."), StringLength(1000, ErrorMessage = "A solução passa de 1000 letras.")] string Solucao);

public sealed record AvancarPedido(
    [Range(1, 30, ErrorMessage = "Avance de 1 a 30 dias por vez.")] int Dias);

public sealed record ProblemaPedido(
    [Required(ErrorMessage = "Escolha o galinheiro.")] string Galinheiro,
    [Required(ErrorMessage = "Escolha a causa."), DeniedValues(Dominio.Causa.Normal, ErrorMessage = "Escolha uma causa da lista.")] Causa? Causa,
    [Required(ErrorMessage = "Escolha a severidade."), Range(0.1, 1, ErrorMessage = "A severidade vai de 0,1 a 1.")] double? Severidade);

public sealed record ReiniciarPedido(int? Semente);

public sealed record CopilotoPedido(
    [Required(ErrorMessage = "Escreva uma pergunta."), MinLength(1, ErrorMessage = "Escreva uma pergunta."),
     MaxLength(20, ErrorMessage = "A conversa ficou longa. Comece outra.")] List<MensagemPedido> Mensagens) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext contexto)
    {
        // Quem fala por último é a pessoa. Sem isso daria para mandar uma resposta falsa em nome do copiloto e pedir que ele continue.
        if (Mensagens is { Count: > 0 } && Mensagens[^1]?.Papel != MensagemDoCopiloto.Pessoa)
            yield return new("A última mensagem precisa ser sua.", [nameof(Mensagens)]);
        if (Mensagens is not null && Mensagens.Contains(null!))
            yield return new("Há uma mensagem vazia.", [nameof(Mensagens)]);
    }
}

public sealed record MensagemPedido(
    [Required(ErrorMessage = "Diga de quem é a mensagem."), RegularExpression("pessoa|copiloto", ErrorMessage = "O papel é \"pessoa\" ou \"copiloto\".")] string Papel,
    [Required(ErrorMessage = "Escreva uma pergunta."), StringLength(8000, ErrorMessage = "A mensagem é grande demais.")] string Texto) : IValidatableObject
{
    public const int LetrasPorPergunta = 2000;

    public IEnumerable<ValidationResult> Validate(ValidationContext contexto)
    {
        if (Papel == MensagemDoCopiloto.Pessoa && Texto?.Length > LetrasPorPergunta)
            yield return new($"A pergunta passa de {LetrasPorPergunta} letras.", [nameof(Texto)]);
    }
}
