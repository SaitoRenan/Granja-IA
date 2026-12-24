using System.Net.Http.Json;

namespace Granja.Testes.Api;

public class ContaTests
{
    [Theory, EmCadaBanco]
    public async Task Entrar_guarda_um_cookie_protegido_e_sair_apaga(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var cliente = servidor.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/eu")).StatusCode);

        var errada = await cliente.PostAsJsonAsync("/api/entrar", new { usuario = "dono", senha = "errada" });
        Assert.Equal((HttpStatusCode.Unauthorized, "Usuário ou senha errados."), (errada.StatusCode, (string?)(await errada.CorpoAsync())["detail"]));

        var certa = await cliente.PostAsJsonAsync("/api/entrar", new { usuario = "Dono", senha = "granja-demo" });
        var cookie = Assert.Single(certa.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
        var eu = await cliente.LerAsync("/api/eu");
        Assert.Equal(("dono", "dono"), ((string?)eu["nome"], (string?)eu["papel"]));

        Assert.Equal(HttpStatusCode.NoContent, (await cliente.PostAsync("/api/sair", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/eu")).StatusCode);
    }

    [Fact]
    public async Task Cada_rota_pede_login_so_quando_deve()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using var servidor = new Servidor(banco);
        var visitante = servidor.CreateClient();

        (string Metodo, string Rota, object? Corpo, int Status)[] rotas =
        [
            ("GET", "/api/granja", null, 200),
            ("GET", "/api/galinheiros/B1", null, 200),
            ("GET", "/api/galinheiros/B1/diagnostico", null, 200),
            ("GET", "/api/galinheiros/B1/previsao", null, 200),
            ("GET", "/api/alertas?abertos=true", null, 200),
            ("GET", "/api/chamados", null, 200),
            ("GET", "/api/simulacao", null, 200),
            ("GET", "/api/modelo", null, 200),
            ("GET", "/api/copiloto", null, 200),
            ("GET", "/saude", null, 200),
            ("POST", "/api/simulacao/avancar", new { dias = 1 }, 200),
            ("POST", "/api/simulacao/problema", new { galinheiro = "B1", causa = "agua", severidade = 0.5 }, 204),
            ("POST", "/api/sair", null, 204),
            ("GET", "/api/eu", null, 401),
            ("GET", "/api/simulacao/gabarito", null, 401),
            ("POST", "/api/simulacao/reiniciar", new { }, 401),
            ("POST", "/api/alertas/1/retorno", new { confirmado = false }, 401),
            ("POST", "/api/chamados", new { galinheiro = "B1", titulo = "x", urgencia = 1 }, 401),
            ("POST", "/api/chamados/1/resolver", new { solucao = "x" }, 401),
            ("POST", "/api/copiloto", new { mensagens = new[] { new { papel = "pessoa", texto = "oi" } } }, 401),
        ];
        foreach (var (metodo, rota, corpo, status) in rotas)
        {
            using var pedido = new HttpRequestMessage(new(metodo), rota);
            if (metodo == "POST") pedido.Content = JsonContent.Create(corpo ?? new { });
            var resposta = await visitante.SendAsync(pedido);
            Assert.True(status == (int)resposta.StatusCode, $"{metodo} {rota}: veio {(int)resposta.StatusCode}, devia ser {status}");
            if (status == 401) Assert.Equal("Entre para continuar.", (string?)(await resposta.CorpoAsync())["title"]);
        }
    }

    [Fact]
    public async Task Pedido_de_outro_site_e_recusado_mesmo_nas_rotas_sem_login()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using var servidor = new Servidor(banco);
        var dono = await servidor.DonoAsync();

        Assert.Equal(403, await Avancar("Sec-Fetch-Site", "cross-site"));
        Assert.Equal(403, await Avancar("Sec-Fetch-Site", "same-site")); // outra porta do mesmo computador
        Assert.Equal(403, await Avancar("Origin", "https://outro.exemplo"));
        Assert.Equal(403, await Avancar("Origin", "null"));
        Assert.Equal(200, await Avancar("Sec-Fetch-Site", "same-origin"));
        Assert.Equal(200, await Avancar("Origin", "http://localhost"));

        async Task<int> Avancar(string cabecalho, string valor)
        {
            using var pedido = new HttpRequestMessage(HttpMethod.Post, "/api/simulacao/avancar") { Content = JsonContent.Create(new { dias = 1 }) };
            pedido.Headers.Add(cabecalho, valor);
            return (int)(await dono.SendAsync(pedido)).StatusCode;
        }
    }

    [Theory]
    [InlineData("Limites:Entrar", "/api/entrar", """{"usuario":"dono","senha":"errada"}""")]
    [InlineData("Limites:Simulacao", "/api/simulacao/avancar", """{"dias":1}""")]
    [InlineData("Limites:Copiloto", "/api/copiloto", """{"mensagens":[{"papel":"pessoa","texto":"oi"}]}""")]
    public async Task Pedidos_demais_dao_429_com_o_tempo_de_espera(string limite, string rota, string corpo)
    {
        using var banco = new BancoDeTeste("sqlite");
        await using var servidor = new Servidor(banco, new() { [limite] = "3" });
        var dono = await servidor.DonoAsync();

        var status = new List<int>();
        HttpResponseMessage ultima = null!;
        for (var i = 0; i < 4; i++)
        {
            ultima = await dono.PostAsync(rota, new StringContent(corpo, System.Text.Encoding.UTF8, "application/json"));
            status.Add((int)ultima.StatusCode);
        }

        Assert.Equal(429, status[^1]);
        Assert.InRange(ultima.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 60);
        Assert.Equal("Muitos pedidos seguidos. Espere um pouco.", (string?)(await ultima.CorpoAsync())["title"]);
        Assert.NotEqual(429, status[0]);
        await dono.LerAsync("/api/granja"); // ler continua livre
    }

    [Fact]
    public async Task Fora_de_desenvolvimento_a_senha_e_sorteada_e_escrita_uma_vez_so()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using (var desenvolvimento = new Servidor(banco)) await desenvolvimento.DonoAsync();

        // O mesmo banco vai para a internet: a senha que está na documentação não pode mais entrar.
        string senha;
        await using (var producao = new Servidor(banco) { Ambiente = "Production" })
        {
            Assert.Equal(401, await Entrar(producao, "granja-demo"));
            senha = Assert.Single(producao.Logs, l => l.StartsWith("Senha do usuário")).Split(' ')[^1];
            Assert.Equal(200, await Entrar(producao, senha));
        }

        await using var deNovo = new Servidor(banco) { Ambiente = "Production" };
        Assert.Equal(200, await Entrar(deNovo, senha));
        Assert.DoesNotContain(deNovo.Logs, l => l.Contains(senha));

        await using var configurada = new Servidor(banco, new() { ["Dono:Senha"] = "senha-do-renan-123" }) { Ambiente = "Production" };
        Assert.Equal(200, await Entrar(configurada, "senha-do-renan-123"));
        Assert.Equal(401, await Entrar(configurada, senha));

        static async Task<int> Entrar(Servidor servidor, string senha) =>
            (int)(await servidor.CreateClient().PostAsJsonAsync("/api/entrar", new { usuario = "dono", senha })).StatusCode;
    }

    [Fact]
    public async Task Os_cabecalhos_de_seguranca_vao_em_toda_resposta()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using var servidor = new Servidor(banco);
        var cliente = servidor.CreateClient();
        servidor.Inteligencia.FalharNaAvaliacao = 1;
        servidor.Inteligencia.ContarDoZero();

        var respostas = new[]
        {
            await cliente.GetAsync("/api/granja"),
            await cliente.GetAsync("/nada"),
            await cliente.PostAsJsonAsync("/api/simulacao/avancar", new { dias = 1 }), // este falha com uma exceção
        };

        Assert.Equal([200, 404, 500], respostas.Select(r => (int)r.StatusCode));
        Assert.All(respostas, r =>
        {
            Assert.StartsWith("default-src 'self'; object-src 'none'", r.Headers.GetValues("Content-Security-Policy").Single());
            Assert.Equal("nosniff", r.Headers.GetValues("X-Content-Type-Options").Single());
        });
    }
}
