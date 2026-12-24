using System.Net.Http.Json;
using Granja.Api.Models;
using Granja.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Granja.Testes.Api;

public class SimulacaoTests
{
    [Theory, EmCadaBanco]
    public async Task Avancar_ao_mesmo_tempo_nao_pula_nem_repete_dia(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var cliente = servidor.CreateClient();

        var resumos = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => cliente.AvancarAsync(1)));

        Assert.All(resumos, r => Assert.True(DateOnly.Parse((string)r["dia"]!) > Servidor.PrimeiroHoje));
        Assert.Equal("2026-02-11", (string?)(await cliente.LerAsync("/api/simulacao"))["hoje"]); // 30/01 mais 12 dias

        // Os mesmos 12 dias, um depois do outro, em outra granja igual.
        using var outroBanco = new BancoDeTeste(tipo);
        await using var emOrdem = new Servidor(outroBanco);
        await emOrdem.CreateClient().AvancarAsync(12);
        Assert.Equal(await TudoAsync(emOrdem.CreateClient()), await TudoAsync(cliente));
    }

    [Theory, EmCadaBanco]
    public async Task Dois_servidores_no_mesmo_banco_tambem_nao_repetem_dia(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var um = new Servidor(banco);
        var clientes = new List<HttpClient> { um.CreateClient() };
        await using var dois = new Servidor(banco);
        clientes.Add(dois.CreateClient());

        var respostas = await Task.WhenAll(Enumerable.Range(0, 10).Select(i =>
            clientes[i % 2].PostAsJsonAsync("/api/simulacao/avancar", new { dias = 1 })));

        // Quem perdeu a corrida recebe 409 e nada é gravado. Quem ganhou avançou um dia inteiro.
        Assert.All(respostas, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
        var avancados = respostas.Count(r => r.IsSuccessStatusCode);
        Assert.True(avancados > 0);

        using var outroBanco = new BancoDeTeste(tipo);
        await using var emOrdem = new Servidor(outroBanco);
        await emOrdem.CreateClient().AvancarAsync(avancados);
        var esperado = await TudoAsync(emOrdem.CreateClient());
        Assert.Equal(esperado, await TudoAsync(clientes[0]));
        Assert.Equal(esperado, await TudoAsync(clientes[1]));
    }

    [Theory, EmCadaBanco]
    public async Task Reiniciar_o_servidor_mantem_a_granja_igual(string tipo)
    {
        // Com o simulador de verdade: é ele que precisa refazer a mesma granja a partir da semente e dos pedidos.
        using var banco = new BancoDeTeste(tipo);
        using var bancoSemParar = new BancoDeTeste(tipo);
        await using var semParar = new Servidor(bancoSemParar) { SimuladorDeVerdade = true };
        var cliente = semParar.CreateClient();
        string antes;

        await using (var primeiro = new Servidor(banco) { SimuladorDeVerdade = true })
        {
            foreach (var c in new[] { cliente, primeiro.CreateClient() })
            {
                await c.AvancarAsync(3);
                await c.CausarAsync("B1", "agua", 0.9);
                await c.AvancarAsync(2);
                await c.CausarAsync("B2", "doenca", 0.7); // o servidor cai antes de este problema começar
            }
            antes = await TudoAsync(primeiro.CreateClient());
        }

        await using var segundo = new Servidor(banco) { SimuladorDeVerdade = true };
        var depois = segundo.CreateClient();
        Assert.Equal(antes, await TudoAsync(depois));

        await cliente.AvancarAsync(10);
        await depois.AvancarAsync(10);
        Assert.Equal(await TudoAsync(cliente), await TudoAsync(depois));
        Assert.Equal(2, (await depois.LerAsync("/api/simulacao"))["problemas"]!.AsArray().Count);
    }

    [Fact]
    public async Task Com_o_simulador_e_a_rede_de_verdade_tudo_se_encaixa()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using var servidor = new Servidor(banco, new() { ["Simulacao:Galinheiros"] = "20", ["Simulacao:DiasDeHistoria"] = "90" })
        {
            SimuladorDeVerdade = true, RedeDeVerdade = true,
        };
        var cliente = servidor.CreateClient();
        await cliente.AvancarAsync(5);

        var limiar = (double)(await cliente.LerAsync("/api/modelo"))["limiar"]!;
        var galinheiros = (await cliente.LerAsync("/api/granja"))["galinheiros"]!.AsArray();
        Assert.Equal(20, galinheiros.Count);
        foreach (var g in galinheiros)
        {
            var codigo = (string)g!["codigo"]!;
            var risco = (double)g["risco"]!;
            if (risco >= limiar) Assert.True((bool)g["alertaAberto"]!, $"{codigo} com risco {risco} e sem alerta");

            // O risco gravado quando o dia passou é o mesmo que a rede calcula agora, lendo o histórico do banco.
            var diagnostico = await cliente.LerAsync($"/api/galinheiros/{codigo}/diagnostico");
            Assert.Equal(risco, (double)diagnostico["risco"]!, 6);
            Assert.Equal((string?)g["causaProvavel"], (string?)diagnostico["causaProvavel"]);
            Assert.Equal(7, (await cliente.LerAsync($"/api/galinheiros/{codigo}/previsao"))["pontos"]!.AsArray().Count);
        }
    }

    [Theory, EmCadaBanco]
    public async Task Se_a_rede_falha_no_meio_nada_fica_gravado(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var cliente = servidor.CreateClient();
        await cliente.CausarAsync("B1", "agua");
        var antes = await TudoAsync(cliente);

        servidor.Inteligencia.ContarDoZero();
        servidor.Inteligencia.FalharNaAvaliacao = 4; // os três primeiros dias já tinham sido mandados para o banco
        var falha = await cliente.PostAsJsonAsync("/api/simulacao/avancar", new { dias = 6 });

        Assert.Equal(HttpStatusCode.InternalServerError, falha.StatusCode);
        Assert.DoesNotContain("de propósito", await falha.Content.ReadAsStringAsync());
        Assert.Equal(antes, await TudoAsync(cliente));

        // A próxima tentativa segue como se nada tivesse acontecido, com o problema pedido ainda valendo.
        await cliente.AvancarAsync(6);
        using var outroBanco = new BancoDeTeste(tipo);
        await using var semFalha = new Servidor(outroBanco);
        await semFalha.CreateClient().CausarAsync("B1", "agua");
        await semFalha.CreateClient().AvancarAsync(6);
        Assert.Equal(await TudoAsync(semFalha.CreateClient()), await TudoAsync(cliente));
    }

    [Theory, EmCadaBanco]
    public async Task Reiniciar_a_simulacao_apaga_tudo_e_aceita_outra_semente(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var dono = await servidor.DonoAsync();
        var comeco = await TudoAsync(dono);
        await dono.CausarAsync("B1", "agua");
        await dono.AvancarAsync(3);
        await dono.PostAsJsonAsync("/api/chamados", new { galinheiro = "B1", titulo = "x", urgencia = 1 });

        var igual = await dono.PostAsync("/api/simulacao/reiniciar", null);
        Assert.Equal("2026-01-30", (string?)(await igual.CorpoAsync())["dia"]);
        Assert.Equal(comeco, await TudoAsync(dono));
        Assert.Empty((await dono.LerAsync("/api/chamados")).AsArray());

        await dono.PostAsJsonAsync("/api/simulacao/reiniciar", new { semente = 8 });
        Assert.Equal(8, (int)(await dono.LerAsync("/api/simulacao"))["semente"]!);
        Assert.NotEqual(comeco, await TudoAsync(dono));
        await dono.AvancarAsync(1); // a granja da memória também trocou
        Assert.Equal("2026-01-31", (string?)(await dono.LerAsync("/api/granja"))["dia"]);
    }

    [Theory, EmCadaBanco]
    public async Task Problema_pedido_aparece_na_situacao_e_no_gabarito_so_depois_que_comeca(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var dono = await servidor.DonoAsync();

        await dono.CausarAsync("b2", "luz", 0.4);

        var problema = Assert.Single((await dono.LerAsync("/api/simulacao"))["problemas"]!.AsArray())!;
        Assert.Equal(("B2", "luz", 0.4, "2026-01-31"),
            ((string?)problema["galinheiro"], (string?)problema["causa"], (double)problema["severidade"]!, (string?)problema["inicio"]));
        Assert.Empty((await dono.LerAsync("/api/simulacao/gabarito")).AsArray());

        var repetido = await dono.PostAsJsonAsync("/api/simulacao/problema", new { galinheiro = "B2", causa = "agua", severidade = 0.5 });
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);

        await dono.AvancarAsync(1);
        var incidente = Assert.Single((await dono.LerAsync("/api/simulacao/gabarito")).AsArray())!;
        Assert.Equal(("B2", "luz", "2026-01-31", "2026-02-04"),
            ((string?)incidente["galinheiro"], (string?)incidente["causa"], (string?)incidente["inicio"], (string?)incidente["fim"]));

        await dono.AvancarAsync(4); // hoje é o último dia do problema, então já pode pedir outro para amanhã
        await dono.CausarAsync("B2", "agua");
    }

    [Fact]
    public async Task Avisa_no_log_quando_a_rede_ou_o_simulador_mudaram_desde_a_ultima_vez()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using (var primeiro = new Servidor(banco)) primeiro.CreateClient();
        await using (var igual = new Servidor(banco))
        {
            igual.CreateClient();
            Assert.DoesNotContain(igual.Logs, l => l.Contains("Reinicie a simulação"));
        }

        await using var outro = new Servidor(banco) { SimuladorDeVerdade = true, RedeDeVerdade = true };
        await outro.CreateClient().LerAsync("/api/granja"); // avisa, mas continua funcionando com o que está gravado
        Assert.Single(outro.Logs, l => l.StartsWith("Os riscos da história são da rede teste"));
        Assert.Single(outro.Logs, l => l.StartsWith("O simulador mudou"));
    }

    [Fact]
    public async Task A_granja_de_demonstracao_tem_um_teto_de_dias()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using var servidor = new Servidor(banco, new() { ["Simulacao:DiasDeHistoria"] = "728", ["Simulacao:Galinheiros"] = "1" });
        var cliente = servidor.CreateClient();

        var demais = await cliente.PostAsJsonAsync("/api/simulacao/avancar", new { dias = 3 });

        Assert.Equal(HttpStatusCode.Conflict, demais.StatusCode);
        await cliente.AvancarAsync(2);
    }

    [Fact]
    public async Task No_teto_qualquer_visitante_pode_recomecar_mas_nao_escolhe_a_semente()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using var servidor = new Servidor(banco, new() { ["Simulacao:DiasDeHistoria"] = "729", ["Simulacao:Galinheiros"] = "1" });
        var visitante = servidor.CreateClient();
        Assert.Equal(1, (int)(await visitante.LerAsync("/api/simulacao"))["diasRestantes"]!);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitante.PostAsync("/api/simulacao/reiniciar", null)).StatusCode);

        await visitante.AvancarAsync(1);

        // Um problema pedido aqui nunca começaria.
        Assert.Equal(HttpStatusCode.Conflict,
            (await visitante.PostAsJsonAsync("/api/simulacao/problema", new { galinheiro = "B1", causa = "agua", severidade = 0.5 })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await visitante.PostAsJsonAsync("/api/simulacao/avancar", new { dias = 1 })).StatusCode);

        var recomeco = await visitante.PostAsJsonAsync("/api/simulacao/reiniciar", new { semente = 99 });
        Assert.Equal(HttpStatusCode.OK, recomeco.StatusCode);
        var depois = await visitante.LerAsync("/api/simulacao");
        Assert.Equal((7, 1), ((int)depois["semente"]!, (int)depois["diasRestantes"]!));
        await visitante.AvancarAsync(1);
    }

    [Fact]
    public async Task Pedido_recusado_nao_joga_fora_a_granja_da_memoria()
    {
        using var banco = new BancoDeTeste("sqlite");
        await using var servidor = new Servidor(banco);
        var cliente = servidor.CreateClient();
        await cliente.AvancarAsync(1);
        var criadas = servidor.SimulacoesCriadas;

        foreach (var galinheiro in new[] { "Z9", "Z9", "Z9" })
            Assert.Equal(HttpStatusCode.BadRequest,
                (await cliente.PostAsJsonAsync("/api/simulacao/problema", new { galinheiro, causa = "agua", severidade = 0.5 })).StatusCode);
        await cliente.AvancarAsync(1);

        Assert.Equal(criadas, servidor.SimulacoesCriadas); // refazer a história toda custa caro
        Assert.Equal("2026-02-01", (string?)(await cliente.LerAsync("/api/granja"))["dia"]);
    }

    [Theory, EmCadaBanco]
    public async Task O_banco_recusa_dia_repetido_e_segundo_alerta_aberto(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        servidor.CreateClient();

        await Assert.ThrowsAsync<DbUpdateException>(() => servidor.NoBancoAsync(b =>
        {
            b.Lancamentos.Add(new() { Galinheiro = "B1", Dia = Servidor.PrimeiroHoje, AvesVivas = 1 });
            return b.SaveChangesAsync();
        }));

        Assert.Equal(1, await Gravar("B1", fechado: false));
        Assert.Equal(1, await Gravar("B2", fechado: false)); // outro galinheiro pode
        Assert.Equal(1, await Gravar("B1", fechado: true));  // fechado pode, quantos forem
        Assert.Equal(1, await Gravar("B1", fechado: true));
        await Assert.ThrowsAsync<DbUpdateException>(() => Gravar("B1", fechado: false));

        Task<int> Gravar(string galinheiro, bool fechado) => servidor.NoBancoAsync(b =>
        {
            b.Alertas.Add(new Alerta
            {
                Galinheiro = galinheiro, Causa = Causa.Agua, Risco = 0.9,
                AbertoEm = Servidor.Inicio, FechadoEm = fechado ? Servidor.PrimeiroHoje : null,
            });
            return b.SaveChangesAsync();
        });
    }

    [Theory, EmCadaBanco]
    public async Task As_migrations_estao_em_dia_com_as_classes(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        servidor.CreateClient();

        Assert.False(await servidor.NoBancoAsync(b => Task.FromResult(b.Database.HasPendingModelChanges())));
    }

    /// <summary>A granja, todos os dias de cada galinheiro e os alertas, em um texto só, para comparar duas granjas.</summary>
    private static async Task<string> TudoAsync(HttpClient cliente)
    {
        var partes = new List<string>();
        foreach (var rota in new[] { "/api/granja", "/api/galinheiros/B1?dias=180", "/api/galinheiros/B2?dias=180", "/api/galinheiros/B3?dias=180" })
            partes.Add((await cliente.LerAsync(rota)).ToJsonString());

        // O número do alerta pode pular: o MySQL não devolve os números de uma transação desfeita.
        var alertas = (await cliente.LerAsync("/api/alertas")).AsArray();
        foreach (var alerta in alertas) alerta!.AsObject().Remove("id");
        partes.Add(alertas.ToJsonString());
        return string.Join('\n', partes);
    }
}
