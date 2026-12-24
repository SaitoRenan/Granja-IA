using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Granja.Testes.Api;

/// <summary>O formato do JSON é um contrato com o painel e com o copiloto. As listas de campos vêm de docs/design.md e de Vistas.cs.</summary>
public class RotasTests
{
    private static readonly string[] CamposDaLista =
        ["codigo", "bloco", "linhagem", "semana", "avesVivas", "producao3d", "esperado", "risco", "causaProvavel", "alertaAberto", "producao14d"];

    [Theory, EmCadaBanco]
    public async Task Granja_tem_o_formato_combinado_e_as_contas_certas(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var cliente = servidor.CreateClient();

        var granja = await cliente.LerAsync("/api/granja");

        Campos(granja, "dia", "aves", "ovos", "caixas", "producao", "producaoSemanaAnterior", "mortas", "racaoKg",
            "galinheirosComRegistro", "galinheirosTotal", "alertasAbertos", "galinheiros");
        Assert.Equal("2026-01-30", (string?)granja["dia"]);
        Assert.Equal((3, 3, 0), ((int)granja["galinheirosTotal"]!, (int)granja["galinheirosComRegistro"]!, (int)granja["alertasAbertos"]!));

        var galinheiros = granja["galinheiros"]!.AsArray();
        Assert.Equal(["B1", "B2", "B3"], galinheiros.Select(g => (string?)g!["codigo"]));
        Assert.All(galinheiros, g => Campos(g!, CamposDaLista));
        Assert.Equal("vermelha", (string?)galinheiros[0]!["linhagem"]);
        Assert.Equal("normal", (string?)galinheiros[0]!["causaProvavel"]);
        Assert.Equal(14, galinheiros[0]!["producao14d"]!.AsArray().Count);

        // As somas da granja têm de bater com as dos galinheiros, buscadas por outra rota.
        var hoje = new List<JsonNode>();
        foreach (var codigo in new[] { "B1", "B2", "B3" })
            hoje.Add((await cliente.LerAsync($"/api/galinheiros/{codigo}"))["dias"]!.AsArray()[^1]!);
        var ovos = hoje.Sum(d => (int)d["ovos"]!);
        var aves = hoje.Sum(d => (int)d["avesVivas"]!);
        Assert.Equal((ovos, aves), ((int)granja["ovos"]!, (int)granja["aves"]!));
        Assert.Equal(ovos / 360.0, (double)granja["caixas"]!, 9);
        Assert.Equal(100.0 * ovos / aves, (double)granja["producao"]!, 9);
        Assert.Equal(3 * 330.0, (double)granja["racaoKg"]!, 9);
    }

    [Theory, EmCadaBanco]
    public async Task Galinheiro_vem_dia_a_dia(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var cliente = servidor.CreateClient();

        var detalhe = await cliente.LerAsync("/api/galinheiros/b1?dias=10"); // minúscula também serve

        Campos(detalhe, "atual", "dias");
        Campos(detalhe["atual"]!, CamposDaLista);
        var dias = detalhe["dias"]!.AsArray();
        Assert.Equal(10, dias.Count);
        Campos(dias[0]!, "dia", "avesVivas", "ovos", "sujos", "mortas", "racaoKg", "aguaL", "tmax", "tmin",
            "producao", "producao3d", "esperado", "gramasPorAve", "mlPorAve", "risco", "causaProvavel");
        Assert.Equal("2026-01-21", (string?)dias[0]!["dia"]);

        // O primeiro dia mostrado também tem a produção de 3 dias certa, com os dois dias que não aparecem.
        var todos = (await cliente.LerAsync("/api/galinheiros/B1?dias=30"))["dias"]!.AsArray();
        Assert.Equal(30, todos.Count);
        var tres = todos.Skip(18).Take(3).ToList();
        Assert.Equal(100.0 * tres.Sum(d => (int)d!["ovos"]!) / tres.Sum(d => (int)d!["avesVivas"]!), (double)dias[0]!["producao3d"]!, 9);

        // A rede precisa ver 28 dias antes de opinar.
        Assert.Equal([null, 0.05], [(double?)todos[26]!["risco"], (double?)todos[27]!["risco"]]);
    }

    [Theory, EmCadaBanco]
    public async Task Diagnostico_previsao_modelo_copiloto_e_saude(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var cliente = servidor.CreateClient();

        var diagnostico = await cliente.LerAsync("/api/galinheiros/B2/diagnostico");
        Campos(diagnostico, "galinheiro", "dia", "risco", "limiar", "causaProvavel", "causas", "contribuicoes", "oQueConferir", "explicacao");
        Assert.Equal(["normal", "agua", "calor", "doenca", "racao", "luz", "acaro"], diagnostico["causas"]!.AsArray().Select(c => (string?)c!["causa"]));
        Campos(diagnostico["contribuicoes"]![0]!, "medida", "peso", "observacao");

        var previsao = await cliente.LerAsync("/api/galinheiros/B2/previsao");
        Campos(previsao, "galinheiro", "base", "pontos");
        Campos(previsao["pontos"]![0]!, "dia", "p10", "p50", "p90");
        Assert.Equal(7, previsao["pontos"]!.AsArray().Count);

        Assert.Equal("teste", (string?)(await cliente.LerAsync("/api/modelo"))["versao"]);

        var copiloto = await cliente.LerAsync("/api/copiloto");
        Campos(copiloto, "ligado", "modo", "modelo");
        Assert.Equal("local", (string?)copiloto["modo"]);

        var saude = await cliente.LerAsync("/saude");
        Assert.Equal(("ok", "teste"), ((string?)saude["banco"], (string?)saude["modelo"]));
    }

    [Theory, EmCadaBanco]
    public async Task Chamado_abre_filtra_e_resolve_uma_vez_so(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var dono = await servidor.DonoAsync();

        var aberto = await dono.PostAsJsonAsync("/api/chamados", new { galinheiro = "b2", causa = "agua", titulo = " Bico pingando ", texto = "Terceira fila", urgencia = 2 });
        Assert.Equal(HttpStatusCode.Created, aberto.StatusCode);
        var chamado = await aberto.CorpoAsync();
        Campos(chamado, "id", "galinheiro", "causa", "titulo", "texto", "urgencia", "abertoEm", "abertoPor", "resolvidoEm", "solucao");
        Assert.Equal(("B2", "agua", "Bico pingando", "2026-01-30", "dono"), ((string?)chamado["galinheiro"], (string?)chamado["causa"],
            (string?)chamado["titulo"], (string?)chamado["abertoEm"], (string?)chamado["abertoPor"]));
        await dono.PostAsJsonAsync("/api/chamados", new { galinheiro = "B1", titulo = "Sem causa", urgencia = 1 });

        Assert.Equal(["B1", "B2"], await Galinheiros("/api/chamados"));
        Assert.Equal(["B2"], await Galinheiros("/api/chamados?causa=agua"));
        Assert.Empty(await Galinheiros("/api/chamados?causa=luz"));

        var id = (int)chamado["id"]!;
        var resolvidos = await Task.WhenAll(Enumerable.Range(0, 4).Select(i =>
            dono.PostAsJsonAsync($"/api/chamados/{id}/resolver", new { solucao = $"Troquei o bico {i}" })));
        Assert.Equal([200, 409, 409, 409], resolvidos.Select(r => (int)r.StatusCode).Order());
        var certo = await resolvidos.Single(r => r.IsSuccessStatusCode).CorpoAsync();
        Assert.Equal("2026-01-30", (string?)certo["resolvidoEm"]);

        Assert.Equal(["B1"], await Galinheiros("/api/chamados?abertos=true"));
        var guardado = (await dono.LerAsync("/api/chamados?causa=agua"))[0]!;
        Assert.Equal((string?)certo["solucao"], (string?)guardado["solucao"]);

        async Task<IEnumerable<string?>> Galinheiros(string rota) =>
            (await dono.LerAsync(rota)).AsArray().Select(c => (string?)c!["galinheiro"]);
    }

    [Fact]
    public async Task Documentacao_abre_e_mostra_as_causas_como_texto()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using var servidor = new Servidor(banco);
        var cliente = servidor.CreateClient();

        var pagina = await cliente.GetAsync("/docs");
        Assert.Equal("text/html", pagina.Content.Headers.ContentType?.MediaType);

        var openapi = (await cliente.GetStringAsync("/openapi/v1.json"));
        Assert.Contains("/api/simulacao/avancar", openapi);
        Assert.Contains("\"acaro\"", openapi);
    }

    private static void Campos(JsonNode objeto, params string[] esperados) =>
        Assert.Equal(esperados.Order(), objeto.AsObject().Select(p => p.Key).Order());
}
