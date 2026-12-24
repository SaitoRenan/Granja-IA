using System.Text.Json;
using Granja.Dominio;

namespace Granja.Copiloto.Ferramentas;

/// <summary>
/// Uma pergunta que o modelo pode fazer à granja. A mesma definição serve ao copiloto e ao servidor MCP.
/// </summary>
/// <param name="Descricao">É o que o modelo lê para decidir. Diz QUANDO usar, não só o que faz.</param>
/// <param name="Esquema">JSON Schema da entrada, sempre fechado (<c>additionalProperties: false</c>).</param>
public sealed record Ferramenta(
    string Nome,
    string Descricao,
    JsonElement Esquema,
    Func<IConsultaGranja, EntradaDaFerramenta, CancellationToken, Task<RespostaDaFerramenta>> Executar);

/// <param name="Texto">O que o modelo lê: curto e com unidades.</param>
/// <param name="Resumo">Uma linha para a tela.</param>
/// <param name="Dados">O mesmo conteúdo com tipo, para o modo local montar a frase sem ler texto.</param>
public sealed record RespostaDaFerramenta(string Texto, string Resumo, object? Dados = null, bool Erro = false)
{
    public static RespostaDaFerramenta DeErro(string mensagem) => new(mensagem, mensagem, Erro: true);
}

/// <summary>Um erro que o modelo consegue entender e corrigir, como um galinheiro que não existe.</summary>
public sealed class ErroDeFerramentaException(string mensagem) : Exception(mensagem);
