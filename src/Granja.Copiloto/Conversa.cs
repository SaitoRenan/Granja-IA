namespace Granja.Copiloto;

/// <summary>Confere e arruma o que veio da tela antes de qualquer copiloto responder.</summary>
internal static class Conversa
{
    private const int MaximoDeMensagens = 20;
    private const int MaximoDeLetras = 4000;

    /// <returns>A conversa pronta, ou a mensagem de erro para a pessoa.</returns>
    public static (IReadOnlyList<MensagemDoCopiloto> Mensagens, string? Erro) Preparar(IReadOnlyList<MensagemDoCopiloto> recebidas)
    {
        if (recebidas.Any(m => m.Papel is not (MensagemDoCopiloto.Pessoa or MensagemDoCopiloto.Copiloto)))
            return ([], "O papel de cada mensagem tem de ser \"pessoa\" ou \"copiloto\".");
        if (recebidas.Any(m => m.Papel == MensagemDoCopiloto.Pessoa && m.Texto.Length > MaximoDeLetras))
            return ([], $"A mensagem passou de {MaximoDeLetras} letras. Escreva mais curto.");

        // Uma resposta que só mostrou uma proposta volta sem texto, e a API do Claude recusa mensagem vazia.
        // A conversa também tem de começar pela pessoa. Resposta antiga longa é cortada: a pessoa não teria como encurtar.
        var mensagens = recebidas
            .Where(m => !string.IsNullOrWhiteSpace(m.Texto))
            .Select(m => m.Texto.Length > MaximoDeLetras ? m with { Texto = m.Texto[..MaximoDeLetras] } : m)
            .TakeLast(MaximoDeMensagens)
            .SkipWhile(m => m.Papel == MensagemDoCopiloto.Copiloto)
            .ToList();

        return mensagens.Count > 0 && mensagens[^1].Papel == MensagemDoCopiloto.Pessoa
            ? (mensagens, null)
            : ([], "Escreva uma pergunta.");
    }
}
