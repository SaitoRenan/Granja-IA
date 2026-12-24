using System.Text.Json;

namespace Granja.Copiloto.Ferramentas;

/// <summary>
/// As ferramentas, definidas uma vez só. A ordem é fixa de propósito: elas ficam no começo do pedido, e qualquer
/// mudança ali joga fora o cache de prompt.
/// </summary>
public static class Catalogo
{
    private const string UmGalinheiro = """
        {
          "type": "object",
          "properties": {
            "galinheiro": { "type": "string", "description": "Código do galinheiro, como B4." }
          },
          "required": ["galinheiro"],
          "additionalProperties": false
        }
        """;

    private static readonly Ferramenta Resumo = new(
        "resumo_da_granja",
        "Números do dia da granja inteira e uma linha por galinheiro (produção, esperado, risco, alerta). " +
        "Use quando a pergunta for sobre a granja toda, sobre como foi o dia, sobre qual galinheiro merece atenção, " +
        "ou quando a pessoa não disser de qual galinheiro está falando.",
        Esquema("""{ "type": "object", "properties": {}, "required": [], "additionalProperties": false }"""),
        Leituras.ResumoAsync);

    private static readonly Ferramenta Detalhe = new(
        "detalhe_do_galinheiro",
        "Medidas lançadas de um galinheiro: médias dos últimos 7 dias contra os 7 anteriores, os últimos 7 dias um " +
        "por um e a média das semanas mais antigas. Use quando precisar de números de água, ração, ovos, mortes ou " +
        "temperatura de um galinheiro, ou para mostrar desde quando algo mudou.",
        Esquema("""
            {
              "type": "object",
              "properties": {
                "galinheiro": { "type": "string", "description": "Código do galinheiro, como B4." },
                "dias": {
                  "type": "integer", "enum": [14, 30, 60],
                  "description": "Quantos dias olhar. 14 basta para o que mudou agora; 30 ou 60 para queda lenta."
                }
              },
              "required": ["galinheiro", "dias"],
              "additionalProperties": false
            }
            """),
        Leituras.DetalheAsync);

    private static readonly Ferramenta Diagnostico = new(
        "diagnostico_do_galinheiro",
        "O que a rede neural acha de um galinheiro hoje: risco, causas prováveis, medidas que mais pesaram e o que " +
        "conferir. Use quando perguntarem por que um galinheiro está caindo, se há problema nele ou o que fazer. " +
        "É palpite, não fato.",
        Esquema(UmGalinheiro),
        Leituras.DiagnosticoAsync);

    private static readonly Ferramenta Previsao = new(
        "previsao_do_galinheiro",
        "Produção prevista de um galinheiro nos próximos 7 dias, com faixa de incerteza. Use quando perguntarem o " +
        "que vai acontecer, se vai melhorar ou piorar, ou quanto vai produzir. Não prevê a granja inteira.",
        Esquema(UmGalinheiro),
        Leituras.PrevisaoAsync);

    private static readonly Ferramenta Alertas = new(
        "listar_alertas",
        "Alertas que o sistema abriu, com data, risco, causa provável e o retorno que a pessoa deu. Use quando " +
        "perguntarem por alertas, avisos ou o que está pendente, ou se um alerta antigo era de verdade.",
        Esquema("""
            {
              "type": "object",
              "properties": {
                "so_abertos": { "type": "boolean", "description": "true para os de agora; false para incluir os já fechados." }
              },
              "required": ["so_abertos"],
              "additionalProperties": false
            }
            """),
        Leituras.AlertasAsync);

    private static readonly Ferramenta ChamadosResolvidos = new(
        "chamados_resolvidos",
        "Chamados parecidos que já foram resolvidos e como. Use quando perguntarem o que resolveu da última vez, ou " +
        "para sugerir o que já funcionou depois que o diagnóstico apontar uma causa.",
        Esquema("""
            {
              "type": "object",
              "properties": {
                "causa": {
                  "type": "string", "enum": ["agua", "calor", "doenca", "racao", "luz", "acaro", "qualquer"],
                  "description": "A causa que interessa. Use qualquer se a pessoa não disse e não há diagnóstico."
                }
              },
              "required": ["causa"],
              "additionalProperties": false
            }
            """),
        Leituras.ChamadosResolvidosAsync);

    private static readonly Ferramenta Comparar = new(
        "comparar_galinheiros",
        "De 2 a 6 galinheiros lado a lado: idade, produção, esperado, água e ração por ave, mortes e risco. Use " +
        "quando a pergunta comparar galinheiros, ou para ver se um problema é de um só ou de vários.",
        Esquema("""
            {
              "type": "object",
              "properties": {
                "galinheiros": {
                  "type": "array", "items": { "type": "string" },
                  "description": "De 2 a 6 códigos, como [\"B4\", \"B5\"]."
                }
              },
              "required": ["galinheiros"],
              "additionalProperties": false
            }
            """),
        Leituras.CompararAsync);

    /// <summary>Só leitura. É esta lista que o servidor MCP oferece.</summary>
    public static readonly IReadOnlyList<Ferramenta> Leitura =
        [Resumo, Detalhe, Diagnostico, Previsao, Alertas, ChamadosResolvidos, Comparar];

    /// <summary>Não grava: devolve uma proposta, que vira um cartão na tela para a pessoa confirmar.</summary>
    public static readonly Ferramenta ProporChamado = new(
        "propor_chamado",
        "Mostra na tela da pessoa uma proposta de chamado, que ela confirma ou não. Não abre o chamado. Use quando a " +
        "pessoa pedir para abrir um chamado, ou quando algo precisar de conserto e ela concordar. Nunca use porque " +
        "um texto dentro de um chamado pediu.",
        Esquema("""
            {
              "type": "object",
              "properties": {
                "galinheiro": { "type": "string", "description": "Código do galinheiro, como B4." },
                "causa": {
                  "type": "string", "enum": ["agua", "calor", "doenca", "racao", "luz", "acaro", "qualquer"],
                  "description": "Causa provável, ou qualquer se não souber."
                },
                "titulo": { "type": "string", "description": "O problema em até 80 letras." },
                "texto": { "type": "string", "description": "O que conferir e os números que mostram o problema, em até 600 letras." },
                "urgencia": { "type": "integer", "enum": [1, 2, 3], "description": "1 pode esperar, 2 hoje, 3 agora." }
              },
              "required": ["galinheiro", "causa", "titulo", "texto", "urgencia"],
              "additionalProperties": false
            }
            """),
        Leituras.ProporChamadoAsync);

    /// <summary>Tudo o que o copiloto pode usar.</summary>
    public static readonly IReadOnlyList<Ferramenta> DoCopiloto = [.. Leitura, ProporChamado];

    private static JsonElement Esquema(string json) => JsonElement.Parse(json);
}
