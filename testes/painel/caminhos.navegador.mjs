// Os caminhos principais do painel em um navegador de verdade.
//   npm run caminhos                                      usa o servidor falso, que liga sozinho
//   PAINEL_URL=http://localhost:5090 npm run caminhos     usa a API de verdade (recomeça a granja dela!)
//   PLAYWRIGHT_DE=<pasta com node_modules>/x.js           quando o playwright está instalado em outra pasta
//   NAVEGADOR=msedge                                      canal do Playwright; vazio usa o Chromium dele
import { after, before, test } from "node:test";
import assert from "node:assert/strict";
import { createRequire } from "node:module";
import { MODELO } from "./granja-falsa.mjs";
import { criarServidor } from "./servidor-falso.mjs";

const { chromium } = createRequire(process.env.PLAYWRIGHT_DE ?? import.meta.url)("playwright");
const CANAL = process.env.NAVEGADOR ?? (process.platform === "win32" ? "msedge" : undefined);
const SENHA = process.env.PAINEL_SENHA ?? "granja-demo";
const TELAS = ["#/", "#/galinheiro/B4", "#/alertas", "#/alertas?aba=chamados&todos=1", "#/desafio", "#/numeros", "#/copiloto"];
const ate = (ms) => ({ timeout: ms });

let url = process.env.PAINEL_URL?.replace(/\/$/, "");
let servidor, navegador, pagina;
const reclamacoes = [];

before(async () => {
  if (!url) {
    servidor = criarServidor({ ritmoDoTexto: 2 });
    await new Promise((ok) => servidor.listen(0, "127.0.0.1", ok));
    url = `http://localhost:${servidor.address().port}`;
  }
  navegador = await chromium.launch({ channel: CANAL });
  pagina = await abrirPagina({ width: 1280, height: 900 });
  await pagina.goto(url);
  // Todo mundo começa do mesmo dia, mesmo que alguém já tenha brincado com a granja.
  await noServidor("/api/entrar", { usuario: "dono", senha: SENHA });
  await noServidor("/api/simulacao/reiniciar", {});
  await noServidor("/api/sair", {});
});

after(async () => {
  // O Edge às vezes não devolve o fechamento; o Playwright encerra o processo dele quando o node sai.
  await Promise.race([navegador?.close(), new Promise((ok) => setTimeout(ok, 3_000).unref())]);
  servidor?.closeAllConnections();
  servidor?.close();
});

async function abrirPagina(viewport, opcoes = {}) {
  const contexto = await navegador.newContext({ viewport, locale: "pt-BR", ...opcoes });
  const nova = await contexto.newPage();
  nova.setDefaultTimeout(10_000);
  nova.on("pageerror", (erro) => reclamacoes.push(erro.message));
  nova.on("response", (r) => { if (r.status() >= 500) reclamacoes.push(`${r.status()} em ${r.url()}`); });
  // O navegador escreve no console todo 401 e 404, inclusive os esperados. O resto (CSP, por exemplo) conta.
  nova.on("console", (m) => { if (m.type() === "error" && !m.text().startsWith("Failed to load resource")) reclamacoes.push(m.text()); });
  return nova;
}

function noServidor(caminho, corpo, em = pagina) {
  return em.evaluate(async ([c, dados]) => {
    const r = await fetch(c, { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify(dados) });
    if (!r.ok) throw new Error(`${c}: ${r.status} ${await r.text()}`);
  }, [caminho, corpo]);
}

/** Fecha uma página que teve respostas trocadas. Uma troca ainda no caminho daria erro no teste, não na aplicação. */
async function fecharTrocada(p) {
  await p.unrouteAll({ behavior: "ignoreErrors" });
  await p.context().close();
}

/** Vai para a tela e recarrega: toda rota tem de sobreviver a isso. */
async function irPara(rota, em = pagina) {
  await em.goto(`${url}/${rota}`);
  await em.reload();
  await em.locator("main h1").waitFor();
  await em.waitForFunction(() => !document.querySelector("main[aria-busy]"));
}

async function entrar(em = pagina) {
  await em.getByLabel("Usuário").fill("dono");
  await em.getByLabel("Senha").fill(SENHA);
  await em.locator("dialog").getByRole("button", { name: "Entrar" }).click();
}

test("Hoje: os 20 galinheiros no mapa e os números do dia", async () => {
  await irPara("#/");
  assert.equal(await pagina.locator(".mapa .galpao").count(), 20);
  assert.match(await pagina.locator(".hoje-numeros").innerText(), /Ovos\s+[\d.]+\s+[\d.]+ caixas/);
  assert.match(await pagina.title(), /Granja IA/);
});

test("do mapa para o galinheiro, e o gráfico responde ao teclado", async () => {
  await irPara("#/");
  await pagina.locator(".galpao", { hasText: "B5" }).click();
  await pagina.getByRole("heading", { level: 1, name: "Galinheiro B5" }).waitFor();
  assert.equal(await pagina.evaluate(() => document.activeElement.tagName), "H1", "o foco vai para o título da tela nova");
  await pagina.getByRole("link", { name: "30 dias" }).click();
  await pagina.waitForFunction(() => location.hash.endsWith("dias=30"));
  // Até os 30 dias chegarem, o gráfico na tela ainda é o de antes.
  await pagina.locator(".periodos a[aria-current]", { hasText: "30 dias" }).waitFor();
  await pagina.locator(".tempo").focus();
  await pagina.keyboard.press("ArrowLeft");
  const lido = await pagina.locator(".leitura").innerText();
  assert.match(lido, /produção de 3 dias/);

  // O gráfico se redesenha quando a janela muda, e quem estava lendo um dia continua nele.
  const largura = await pagina.locator(".desenho").first().evaluate((n) => n.getBoundingClientRect().width);
  await pagina.setViewportSize({ width: 1000, height: 900 });
  await pagina.waitForFunction((antes) => document.querySelector(".desenho").getBoundingClientRect().width !== antes, largura);
  assert.equal(await pagina.locator(".leitura").innerText(), lido);
  await pagina.setViewportSize({ width: 1280, height: 900 });
});

test("visitante é convidado a entrar, e senha errada não entra", async () => {
  await irPara("#/alertas?aba=chamados");
  await pagina.getByRole("button", { name: "Abrir chamado" }).click();
  await pagina.getByLabel("Senha").fill("nao-e-essa");
  await pagina.locator("dialog").getByRole("button", { name: "Entrar" }).click();
  await pagina.getByText("Usuário ou senha não conferem.").waitFor();
  await entrar();
  await pagina.getByRole("heading", { name: "Abrir chamado" }).waitFor();
});

test("chamado com HTML no texto aparece como letra, e dá para resolver", async () => {
  const maldade = `<img src=x onerror="document.title='invadido'">`;
  await pagina.getByRole("combobox", { name: /^Galinheiro/ }).selectOption("B3");
  await pagina.getByLabel("O que precisa ser feito").fill(maldade);
  await pagina.getByLabel("Detalhes").fill(`<script>alert(1)</script>`);
  await pagina.locator("dialog").getByRole("button", { name: "Abrir chamado" }).click();
  const registro = pagina.locator(".registro", { hasText: maldade });
  await registro.waitFor();
  assert.equal(await pagina.locator("main img, main script").count(), 0);
  await registro.getByRole("button", { name: "Resolver" }).click();
  await registro.getByLabel("O que foi feito").fill("Era só um teste.");
  await registro.getByRole("button", { name: "Salvar e resolver" }).click();
  await registro.waitFor({ state: "detached" });
  await irPara("#/alertas?aba=chamados&todos=1");
  await pagina.locator(".registro.feito", { hasText: "Era só um teste." }).waitFor();
});

test("Desafio: causar um problema forte de água e a rede perceber", async (t) => {
  await irPara("#/desafio");
  await pagina.locator(".desafio-mapa .galpao", { hasText: "B5" }).click();
  await pagina.locator("label", { has: pagina.getByRole("radio", { name: /^Água/ }) }).click();
  await pagina.locator("label", { has: pagina.getByRole("radio", { name: /^Forte/ }) }).click();
  await pagina.getByRole("button", { name: "Entupir a água do B5" }).click();
  await pagina.getByRole("heading", { name: "O problema começa amanhã" }).waitFor();
  await pagina.getByRole("button", { name: "Tocar os dias" }).click();
  await pagina.getByRole("heading", { name: /^A rede percebeu no/ }).waitFor(ate(60_000));
  t.diagnostic((await pagina.locator(".rodada-veredito").innerText()).replace(/\s+/g, " "));
  assert.match(await pagina.locator(".rodadas").innerText(), /B5\s+Água\s+forte/);
  await pagina.reload();
  await pagina.getByRole("heading", { name: /^A rede percebeu no/ }).waitFor();
});

test("o alerta do desafio pode ser confirmado com a causa de verdade", async () => {
  await irPara("#/alertas");
  const alerta = pagina.locator(".registro", { has: pagina.locator(".placa", { hasText: "B5" }) });
  await alerta.getByRole("button", { name: "Era problema mesmo" }).click();
  await alerta.getByRole("combobox", { name: /^O que era de verdade/ }).selectOption("agua");
  await alerta.getByRole("button", { name: "Salvar resposta" }).click();
  await alerta.getByText(/Era problema mesmo: linha de água entupida/).waitFor();
});

test("quem respondeu \"não sei\" não vê o palpite da rede marcado ao mudar a resposta", async () => {
  await irPara("#/alertas");
  const alerta = pagina.locator(".registro", { has: pagina.locator(".placa", { hasText: "B5" }) });
  const causa = alerta.getByRole("combobox", { name: /^O que era de verdade/ });
  await alerta.getByRole("button", { name: "Mudar resposta" }).click();
  assert.equal(await causa.inputValue(), "agua", "a causa que a pessoa escolheu continua marcada");
  await causa.selectOption("");
  await alerta.getByRole("button", { name: "Salvar resposta" }).click();
  await alerta.getByRole("button", { name: "Mudar resposta" }).click();
  assert.equal(await causa.inputValue(), "");
});

test("Desafio: se alguém recomeça a granja, a rodada de quem está jogando acaba", async () => {
  const visitante = await abrirPagina({ width: 1280, height: 900 });
  await irPara("#/desafio/A5", visitante);
  await visitante.getByRole("button", { name: /A5$/ }).last().click();
  await visitante.getByRole("heading", { name: "O problema começa amanhã" }).waitFor();
  await visitante.getByRole("button", { name: "Passar um dia" }).click();
  await visitante.locator(".rodadas").getByRole("link", { name: "A5" }).waitFor();

  await noServidor("/api/simulacao/reiniciar", {});
  // Sem o canal ao vivo a página pergunta de minuto em minuto, ou quando a pessoa volta para a aba.
  await visitante.evaluate(() => document.dispatchEvent(new Event("visibilitychange")));

  await visitante.getByText("Recomeçaram a granja, e esta rodada acabou.").waitFor();
  await visitante.getByRole("heading", { name: "2. Escolha o problema" }).waitFor();
  assert.equal(await visitante.locator(".rodadas table").count(), 0);
  await visitante.context().close();
});

test("Desafio: no último dia, o visitante recomeça sem entrar", async () => {
  const visitante = await abrirPagina({ width: 1280, height: 900 });
  await visitante.route("**/api/simulacao", async (rota) => rota.fulfill({ json: { ...await (await rota.fetch()).json(), diasRestantes: 0 } }));
  let pediu = false;
  await visitante.route("**/api/simulacao/reiniciar", async (rota) => { pediu = true; await rota.fulfill({ json: await (await rota.fetch({ url: `${url}/api/granja`, method: "GET", postData: undefined })).json() }); });
  await irPara("#/desafio", visitante);
  await visitante.getByRole("button", { name: "Recomeçar a granja" }).click();
  await visitante.getByText("A granja voltou ao primeiro dia.").waitFor();
  assert.equal(pediu, true);
  assert.equal(await visitante.locator("dialog").count(), 0);
  await fecharTrocada(visitante);
});

test("lote novo: o mapa e o galinheiro dizem que a rede ainda não opina", async () => {
  const p = await abrirPagina({ width: 1280, height: 900 });
  const trocar = (g) => (g.codigo === "A5" ? { ...g, risco: null, causaProvavel: "normal", alertaAberto: false } : g);
  await p.route("**/api/granja", async (rota) => { const r = await (await rota.fetch()).json(); await rota.fulfill({ json: { ...r, galinheiros: r.galinheiros.map(trocar) } }); });
  await p.route("**/api/galinheiros/A5?dias=*", async (rota) => { const r = await (await rota.fetch()).json(); await rota.fulfill({ json: { ...r, atual: trocar(r.atual) } }); });
  await p.route(/galinheiros\/A5\/(diagnostico|previsao)/, (rota) => rota.fulfill({ status: 204 }));
  await irPara("#/", p);
  assert.match(await p.locator(".galpao", { hasText: "A5" }).innerText(), /lote novo/);
  await irPara("#/galinheiro/A5", p);
  await p.getByText("Ainda não dá para dizer.").waitFor();
  await p.locator(".desenho").waitFor();
  assert.doesNotMatch(await p.locator("main").innerText(), /NaN|undefined|null/);
  await fecharTrocada(p);
});

test("Copiloto: duas propostas de chamado viram dois cartões", async () => {
  const proposta = (galinheiro) => `event: proposta\ndata: ${JSON.stringify({ galinheiro, causa: "agua", titulo: `Ver a água do ${galinheiro}`, texto: "", urgencia: 2 })}\n\n`;
  await pagina.route("**/api/copiloto", (rota) => (rota.request().method() === "POST"
    ? rota.fulfill({ contentType: "text/event-stream", body: `event: texto\ndata: {"t":"Preparei os dois."}\n\n${proposta("B4")}${proposta("B5")}event: fim\ndata: {}\n\n` }) : rota.fallback()));
  await irPara("#/copiloto");
  await pagina.getByLabel("Sua pergunta").fill("Abra chamado para o B4 e o B5");
  await pagina.keyboard.press("Enter");
  const cartoes = pagina.locator(".fala.copiloto").last().locator(".proposta");
  await cartoes.nth(1).waitFor();
  await cartoes.first().getByRole("button", { name: "Não precisa" }).click();
  assert.match(await cartoes.first().innerText(), /Você dispensou/);
  assert.equal(await cartoes.nth(1).getByRole("button", { name: "Conferir e abrir" }).isVisible(), true, "dispensar um não mexe no outro");
  await pagina.unroute("**/api/copiloto");
  await pagina.getByRole("button", { name: "Começar outra conversa" }).click();
});

test("Copiloto: responde aos poucos e mostra o que consultou", async (t) => {
  await irPara("#/copiloto");
  await pagina.getByLabel("Sua pergunta").fill("Por que o B5 está caindo?");
  await pagina.keyboard.press("Enter");
  await pagina.getByLabel("Sua pergunta").waitFor(ate(30_000));
  const fala = pagina.locator(".fala.copiloto").last();
  assert.match(await fala.locator(".consultas").innerText(), /Consultou .*B5/);
  assert.match(await fala.innerText(), /B5/);
  assert.equal(await fala.locator(".fala-erro").count(), 0);
  if (await fala.locator(".proposta").count()) {
    await fala.getByRole("button", { name: "Conferir e abrir" }).click();
    await pagina.locator("dialog").getByRole("button", { name: "Abrir chamado" }).click();
    await fala.getByText("Chamado aberto.").waitFor();
  } else t.diagnostic("sem proposta de chamado nesta resposta");
});

test("Números: com medição e com o modelo provisório", async () => {
  const comMetricas = (metricas) => pagina.route("**/api/modelo", (rota) => rota.fulfill({ json: { ...MODELO, metricas } }));
  await comMetricas(MODELO.metricas);
  await irPara("#/numeros");
  assert.equal(await pagina.locator(".conjunto h3", { hasText: "Granjas diferentes" }).first().isVisible(), true);
  await pagina.getByRole("heading", { name: "Onde a rede perde" }).waitFor();
  await pagina.unroute("**/api/modelo");
  await comMetricas({ deteccao: [], porCausa: [], previsao: [], confusao: { classes: [], matriz: [] } });
  await irPara("#/numeros");
  await pagina.getByText("Ainda não há medição").waitFor();
  await pagina.getByText("Os dados são simulados.").waitFor();
  await pagina.unroute("**/api/modelo");
});

test("servidor fora do ar: a tela avisa e volta quando ele volta", async () => {
  await pagina.route("**/api/granja", (rota) => rota.abort());
  await pagina.goto(`${url}/#/`);
  await pagina.reload();
  await pagina.getByText("O servidor não respondeu.").waitFor();
  await pagina.unroute("**/api/granja");
  await pagina.getByRole("button", { name: "Tentar de novo" }).click();
  await pagina.locator(".mapa").waitFor();
});

test("ao vivo: um dia passado em uma página aparece na outra", async (t) => {
  const outra = await abrirPagina({ width: 1280, height: 900 });
  await irPara("#/", outra);
  await outra.waitForFunction(() => document.querySelector("#situacao").dataset.situacao);
  if (await outra.locator("#situacao").innerText() !== "Ao vivo") {
    await outra.context().close();
    return t.skip("este servidor não tem o canal ao vivo");
  }
  const antes = await outra.locator(".data").innerText();
  await noServidor("/api/simulacao/avancar", { dias: 1 });
  await outra.waitForFunction((d) => document.querySelector(".data")?.innerText !== d, antes);
  await outra.context().close();
});

test("no celular nada passa da largura e todo botão tem 44 px", async () => {
  const celular = await abrirPagina({ width: 360, height: 740 }, { hasTouch: true });
  for (const rota of TELAS) {
    await irPara(rota, celular);
    await celular.evaluate(() => document.querySelectorAll("details").forEach((d) => { d.open = true; }));
    const { sobra, cortados, atropelados, pequenos } = await celular.evaluate(() => ({
      sobra: document.documentElement.scrollWidth - innerWidth,
      // Dentro de uma área que rola de propósito (tabela larga), passar da borda é normal.
      cortados: [...document.querySelectorAll("main :is(h1, h2, h3, h4, p, li, dd, button, a)")]
        .filter((n) => n.checkVisibility() && !n.closest(".rolavel") && n.getBoundingClientRect().right > innerWidth + 1).map((n) => n.innerText.slice(0, 40)),
      atropelados: [...document.querySelectorAll(".g-titulo")]
        .filter((n) => n.getBoundingClientRect().right > n.nextElementSibling.getBoundingClientRect().left).map((n) => n.textContent),
      // Link no meio de uma frase é a exceção que a própria WCAG faz.
      pequenos: [...document.querySelectorAll("a, button, select, textarea, summary, label:has(input)")]
        .filter((n) => n.checkVisibility() && !n.closest(".pular, p, table") && !n.matches("p a"))
        .map((n) => ({ texto: n.innerText?.trim().slice(0, 30), ...n.getBoundingClientRect().toJSON() }))
        .filter((r) => r.height < 44 || r.width < 44).map((r) => `${r.texto} ${Math.round(r.width)}x${Math.round(r.height)}`),
    }));
    assert.equal(sobra, 0, `${rota} passa ${sobra}px da largura`);
    assert.deepEqual(cortados, [], `${rota} tem texto cortado`);
    assert.deepEqual(atropelados, [], `${rota} tem título de gráfico em cima do valor`);
    assert.deepEqual(pequenos, [], `${rota} tem alvo pequeno`);
  }
  await celular.context().close();
});

for (const tema of ["light", "dark"]) {
  test(`contraste AA em todas as telas, tema ${tema === "light" ? "claro" : "escuro"}`, async () => {
    const p = await abrirPagina({ width: 1280, height: 900 }, { colorScheme: tema, reducedMotion: "reduce" });
    for (const rota of TELAS) {
      await irPara(rota, p);
      assert.deepEqual(await p.evaluate(textosFracos), [], rota);
    }
    await p.context().close();
  });
}

test("nenhum erro de script, de CSP nem do servidor no caminho todo", () => assert.deepEqual(reclamacoes, []));

/** Roda dentro da página: devolve os textos com contraste abaixo do que a WCAG AA pede. */
function textosFracos() {
  const tela = document.createElement("canvas").getContext("2d", { willReadFrequently: true });
  const cor = (texto) => {
    tela.clearRect(0, 0, 1, 1);
    tela.fillStyle = texto;
    tela.fillRect(0, 0, 1, 1);
    const [r, g, b, a] = tela.getImageData(0, 0, 1, 1).data;
    return { r, g, b, a: a / 255 };
  };
  const luz = ({ r, g, b }) => [r, g, b].map((v) => v / 255).map((v) => (v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4)).reduce((s, v, i) => s + v * [0.2126, 0.7152, 0.0722][i], 0);
  const sobre = (cima, baixo) => ({ r: cima.r * cima.a + baixo.r * (1 - cima.a), g: cima.g * cima.a + baixo.g * (1 - cima.a), b: cima.b * cima.a + baixo.b * (1 - cima.a), a: 1 });
  const fundoDe = (no) => {
    const camadas = [];
    for (let n = no; n; n = n.parentElement) {
      const c = cor(getComputedStyle(n).backgroundColor);
      if (c.a > 0) camadas.push(c);
      if (c.a === 1) break;
    }
    return camadas.reduceRight((baixo, cima) => sobre(cima, baixo), { r: 255, g: 255, b: 255, a: 1 });
  };
  const fracos = [];
  const andar = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  while (andar.nextNode()) {
    const no = andar.currentNode.parentElement;
    if (!andar.currentNode.data.trim() || !no.checkVisibility() || no.closest(".so-leitor, .pular, option")) continue;
    const estilo = getComputedStyle(no), fundo = fundoDe(no);
    const letra = sobre(cor(no instanceof SVGElement ? estilo.fill : estilo.color), fundo);
    const [a, b] = [luz(letra), luz(fundo)].sort((x, y) => y - x);
    const tamanho = parseFloat(estilo.fontSize), grande = tamanho >= 24 || (tamanho >= 18.66 && Number(estilo.fontWeight) >= 700);
    const contraste = (a + 0.05) / (b + 0.05);
    if (contraste < (grande ? 3 : 4.5)) fracos.push(`${andar.currentNode.data.trim().slice(0, 30)}: ${contraste.toFixed(2)}`);
  }
  return fracos;
}
