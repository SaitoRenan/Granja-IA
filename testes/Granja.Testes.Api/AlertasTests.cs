using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace Granja.Testes.Api;

public class AlertasTests
{
    [Theory, EmCadaBanco]
    public async Task Alerta_abre_uma_vez_acompanha_e_fecha_depois_de_quatro_dias_calmos(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var cliente = servidor.CreateClient();
        Assert.Empty((await cliente.LerAsync("/api/alertas")).AsArray());

        // Problema de 31/01 a 04/02 (cinco dias). Os quatro dias calmos são de 05 a 08/02.
        await cliente.CausarAsync("B1", "agua");
        for (var dia = 1; dia <= 8; dia++)
        {
            await cliente.AvancarAsync(1);
            var alerta = Assert.Single((await cliente.LerAsync("/api/alertas?abertos=true")).AsArray())!;
            Assert.Equal(("B1", "agua", "2026-01-31", 0.9),
                ((string?)alerta["galinheiro"], (string?)alerta["causa"], (string?)alerta["abertoEm"], (double)alerta["risco"]!));
            Assert.Null(alerta["retorno"]);
            Assert.True((bool)(await cliente.LerAsync("/api/granja"))["galinheiros"]![0]!["alertaAberto"]!);
        }
        await cliente.AvancarAsync(1);

        Assert.Empty((await cliente.LerAsync("/api/alertas?abertos=true")).AsArray());
        var fechado = Assert.Single((await cliente.LerAsync("/api/alertas")).AsArray())!;
        Assert.Equal("2026-02-08", (string?)fechado["fechadoEm"]);
        Assert.Equal(0, (int)(await cliente.LerAsync("/api/granja"))["alertasAbertos"]!);

        // Um problema novo abre outro alerta, e o mais novo vem primeiro.
        await cliente.CausarAsync("B1", "luz");
        await cliente.AvancarAsync(1);
        var todos = (await cliente.LerAsync("/api/alertas")).AsArray();
        Assert.Equal(["luz", "agua"], todos.Select(a => (string?)a!["causa"]));
    }

    [Theory, EmCadaBanco]
    public async Task Fechar_e_abrir_de_novo_no_mesmo_avanco(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var cliente = servidor.CreateClient();

        // Severidade 1 na simulação falsa: problema de 31/01 a 04/02 e de novo de 12 a 16/02. Tudo cabe em um avanço de 30 dias.
        await cliente.CausarAsync("B1", "agua", severidade: 1);
        await cliente.AvancarAsync(30);

        var alertas = (await cliente.LerAsync("/api/alertas")).AsArray();
        Assert.Equal([("2026-02-12", "2026-02-20"), ("2026-01-31", "2026-02-08")],
            alertas.Select(a => ((string)a!["abertoEm"]!, (string)a["fechadoEm"]!)));
    }

    [Theory, EmCadaBanco]
    public async Task Lote_trocado_fecha_o_alerta_e_a_rede_espera_28_dias_de_novo(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var cliente = servidor.CreateClient();

        // O B3 da simulação falsa troca de lote no fim do dia 40 (09/02). O problema começa dois dias antes.
        await cliente.AvancarAsync(8);
        await cliente.CausarAsync("B3", "doenca");
        await cliente.AvancarAsync(2);
        Assert.Equal("2026-02-09", (string?)Assert.Single((await cliente.LerAsync("/api/alertas")).AsArray())!["fechadoEm"]);

        // Do dia da troca até o 27º dia do lote novo a rede não opina, e todas as telas dizem a mesma coisa.
        await SemOpiniaoAsync();
        await cliente.AvancarAsync(27);
        await SemOpiniaoAsync();
        await cliente.CausarAsync("B3", "luz"); // o problema de antes foi embora com o lote velho

        await cliente.AvancarAsync(1);
        Assert.Equal(7, (await cliente.LerAsync("/api/galinheiros/B3/previsao"))["pontos"]!.AsArray().Count);
        Assert.Equal(0.9, (double)(await cliente.LerAsync("/api/galinheiros/B3/diagnostico"))["risco"]!);
        var detalhe = await cliente.LerAsync("/api/galinheiros/B3?dias=30");
        Assert.Equal("branca", (string?)detalhe["atual"]!["linhagem"]);
        var riscos = detalhe["dias"]!.AsArray().Select(d => (double?)d!["risco"]).ToList();
        Assert.All(riscos.Take(2), r => Assert.Equal(0.9, r));     // os últimos dias do lote velho
        Assert.All(riscos.Skip(2).Take(27), Assert.Null);          // o novo ainda não tem 28 dias
        Assert.Equal(0.9, riscos[^1]);
        Assert.Equal("luz", (string?)detalhe["dias"]!.AsArray()[^1]!["causaProvavel"]);

        async Task SemOpiniaoAsync()
        {
            foreach (var rota in new[] { "diagnostico", "previsao" })
                Assert.Equal(HttpStatusCode.NoContent, (await cliente.GetAsync($"/api/galinheiros/B3/{rota}")).StatusCode);
            var naLista = (await cliente.LerAsync("/api/granja"))["galinheiros"]!.AsArray().Single(g => (string?)g!["codigo"] == "B3")!;
            Assert.Null(naLista["risco"]);
            Assert.Equal("normal", (string?)naLista["causaProvavel"]);
        }
    }

    [Theory, EmCadaBanco]
    public async Task Problema_do_lote_velho_nao_impede_pedir_outro_para_o_novo(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var cliente = servidor.CreateClient();
        await cliente.AvancarAsync(8);
        await cliente.CausarAsync("B3", "doenca"); // iria de 08 a 12/02, mas o lote sai em 09/02
        await cliente.AvancarAsync(2);

        await cliente.CausarAsync("B3", "agua");
    }

    [Theory, EmCadaBanco]
    public async Task Retorno_do_dono_fica_guardado_e_pode_ser_corrigido(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var dono = await servidor.DonoAsync();
        await dono.CausarAsync("B2", "racao");
        await dono.AvancarAsync(1);
        var id = (int)(await dono.LerAsync("/api/alertas"))[0]!["id"]!;

        var antes = DateTime.UtcNow.AddSeconds(-1);
        var resposta = await dono.PostAsJsonAsync($"/api/alertas/{id}/retorno", new { confirmado = true, causaReal = "luz", observacao = " Era o relógio " });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var guardado = (await dono.LerAsync("/api/alertas"))[0]!["retorno"]!;
        Assert.Equal((true, "luz", "Era o relógio", "dono"), ((bool)guardado["confirmado"]!, (string?)guardado["causaReal"],
            (string?)guardado["observacao"], (string?)guardado["autor"]));
        Assert.EndsWith("Z", (string?)guardado["quando"]); // sem o Z o navegador mostraria a hora errada
        Assert.InRange(guardado["quando"]!.GetValue<DateTimeOffset>().UtcDateTime, antes, DateTime.UtcNow.AddSeconds(1));

        await dono.PostAsJsonAsync($"/api/alertas/{id}/retorno", new { confirmado = false });
        var corrigido = (await dono.LerAsync("/api/alertas"))[0]!["retorno"]!;
        Assert.False((bool)corrigido["confirmado"]!);
        Assert.Null(corrigido["causaReal"]);
        Assert.Null(corrigido["observacao"]);
    }

    [Theory, EmCadaBanco]
    public async Task Quem_esta_com_a_pagina_aberta_recebe_o_dia_e_o_alerta(string tipo)
    {
        using var banco = new BancoDeTeste(tipo);
        await using var servidor = new Servidor(banco);
        var cliente = servidor.CreateClient();
        await using var conexao = new HubConnectionBuilder()
            .WithUrl(new Uri(servidor.Server.BaseAddress, "tempo-real"), o =>
            {
                o.HttpMessageHandlerFactory = _ => servidor.Server.CreateHandler();
                o.Transports = HttpTransportType.LongPolling;
            }).Build();
        var dias = new List<string?>();
        var alerta = new TaskCompletionSource<JsonElement>();
        conexao.On<JsonElement>("diaAvancou", r => dias.Add(r.GetProperty("dia").GetString()));
        conexao.On<JsonElement>("alertaNovo", a => alerta.TrySetResult(a));
        await conexao.StartAsync();

        await cliente.AvancarAsync(1);
        await cliente.CausarAsync("B2", "calor");
        await cliente.AvancarAsync(2);

        var recebido = await alerta.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(("B2", "calor"), (recebido.GetProperty("galinheiro").GetString(), recebido.GetProperty("causa").GetString()));
        Assert.Equal((int)(await cliente.LerAsync("/api/alertas"))[0]!["id"]!, recebido.GetProperty("id").GetInt32());
        // Um aviso por avanço, na ordem. Pedir um problema não muda o dia, então não avisa.
        Assert.Equal(["2026-01-31", "2026-02-02"], dias);

        // Recomeçar tem aviso próprio: pelo dia não daria para saber, porque ele pode ser o mesmo.
        var recomecos = new TaskCompletionSource<string?>();
        conexao.On<JsonElement>("granjaRecomecou", r => recomecos.TrySetResult(r.GetProperty("dia").GetString()));
        await (await servidor.DonoAsync()).PostAsync("/api/simulacao/reiniciar", null);
        Assert.Equal("2026-01-30", await recomecos.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal(2, dias.Count);
    }
}
