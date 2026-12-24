namespace Granja.Copiloto;

/// <summary>
/// O copiloto visto de fora. Quem escolhe entre o Claude e o modo local é o <see cref="Registro.AddCopiloto"/>.
/// </summary>
public interface ICopiloto
{
    SituacaoDoCopiloto Situacao { get; }

    /// <summary>
    /// Responde à última mensagem e vai entregando os eventos conforme acontecem.
    /// Sempre termina com um evento <c>fim</c> ou um evento <c>erro</c>; só o cancelamento sai como exceção.
    /// </summary>
    IAsyncEnumerable<EventoDoCopiloto> ResponderAsync(
        IReadOnlyList<MensagemDoCopiloto> mensagens, CancellationToken ct = default);
}

/// <param name="Ligado">Falso só quando alguém desligou com <c>Copiloto:Ligado=false</c>. Sem chave ele continua ligado, no modo local.</param>
/// <param name="Modo"><c>claude</c> ou <c>local</c>.</param>
/// <param name="Modelo">O nome do modelo da Anthropic, ou null no modo local.</param>
public sealed record SituacaoDoCopiloto(bool Ligado, string Modo, string? Modelo);

/// <param name="Papel"><c>pessoa</c> ou <c>copiloto</c>.</param>
public sealed record MensagemDoCopiloto(string Papel, string Texto)
{
    public const string Pessoa = "pessoa";
    public const string Copiloto = "copiloto";
}

/// <summary>
/// Um evento que a tela recebe. <c>Nome</c> vai no <c>event:</c> e <c>Dados</c>, em JSON, no <c>data:</c>.
/// O tipo de <c>Dados</c> muda com o evento: use as funções abaixo para criar.
/// </summary>
public sealed record EventoDoCopiloto(string Nome, object Dados)
{
    public static EventoDoCopiloto Texto(string t) => new("texto", new DadosDeTexto(t));
    public static EventoDoCopiloto Ferramenta(string nome, object entrada) => new("ferramenta", new DadosDeFerramenta(nome, entrada));
    public static EventoDoCopiloto Resultado(string nome, string resumo) => new("resultado", new DadosDeResultado(nome, resumo));
    public static EventoDoCopiloto Proposta(Dominio.NovoChamado chamado) => new("proposta", chamado);
    public static EventoDoCopiloto Erro(string mensagem) => new("erro", new DadosDeErro(mensagem));
    public static EventoDoCopiloto Fim() => new("fim", new DadosDeFim());
}

public sealed record DadosDeTexto(string T);
public sealed record DadosDeFerramenta(string Nome, object Entrada);
public sealed record DadosDeResultado(string Nome, string Resumo);
public sealed record DadosDeErro(string Mensagem);
public sealed record DadosDeFim;
