// "Desafie a IA": a pessoa causa um problema escondido e vê quantos dias a rede leva para perceber.
// A rede não recebe nenhum aviso: ela só vê os números que o funcionário lançaria.
import { codigoNaUrl, ler, mandar } from "../api.js";
import { quandoPercebeu, mediaAntes } from "../contas-grafico.js";
import { el, irAte, menosMovimento, trocar } from "../dom.js";
import { CAUSAS, chance, dataCurta, diasEntre, fraseDaCausa, nomeDaCausa, numero, plural, porcento, somaDias } from "../formatos.js";
import { icone } from "../icones.js";
import { criarLinhaDoTempo } from "../linha-do-tempo.js";
import { criarMapa } from "../mapa.js";
import { botaoQueEspera, carregar, lerModelo, recado } from "../partes.js";
import { pedirLogin } from "../sessao.js";
import { diaAvancou, granjaRecomecou, ouvir } from "../tempo-real.js";

export const titulo = () => "Desafie a IA";

const RITMO_MS = 1_200;
const DESISTE_EM = 40;
const DIAS_NO_GRAFICO = 28;
const FORCAS = [
  { valor: 0.3, nome: "Fraca", texto: "Quase impossível de ver, de propósito." },
  { valor: 0.6, nome: "Média", texto: "O mais comum em granja." },
  { valor: 0.9, nome: "Forte", texto: "Aparece nos números em poucos dias." },
];
const ACOES = { agua: "Entupir a água do", calor: "Esquentar o", doenca: "Adoecer o", racao: "Estragar a ração do", luz: "Desregular a luz do", acaro: "Soltar ácaros no" };
const nomeDaForca = (severidade) => FORCAS.reduce((a, b) => (Math.abs(b.valor - severidade) < Math.abs(a.valor - severidade) ? b : a)).nome.toLowerCase();

// As rodadas ficam nesta aba do navegador: recarregar a página não apaga o placar.
const GUARDADO = "granja-ia.rodadas";
const lerRodadas = () => { try { return JSON.parse(sessionStorage.getItem(GUARDADO)) ?? []; } catch { return []; } };
const guardarRodadas = (lista) => { try { sessionStorage.setItem(GUARDADO, JSON.stringify(lista)); } catch { /* navegação anônima sem espaço: só perde o placar */ } };
const mesmaRodada = (a, b) => a.galinheiro === b.galinheiro && a.inicio === b.inicio;

export function abrir(raiz, { codigo, sinal }) {
  carregar(raiz, async () => {
    const [resumo, simulacao, modelo] = await Promise.all([ler("/api/granja", sinal), ler("/api/simulacao", sinal), lerModelo()]);
    return { resumo, simulacao, limiar: modelo.limiar };
  }, (dados) => montarTela(raiz, { ...dados, codigo, sinal }), sinal);
}

function montarTela(raiz, { resumo, simulacao, limiar, codigo, sinal }) {
  const problemas = [...simulacao.problemas];
  const e = { resumo, limiar, codigo: codigo ?? sugerir(resumo, problemas), causa: "agua", forca: 0.6, problema: null, detalhe: null, percebeu: null, tocando: false, recomecos: 0, recomecando: false };
  e.problema = acharProblema(problemas, e.codigo, resumo.dia);

  const mapa = criarMapa({ deitado: true, aoEscolher: (novo) => { location.hash = `#/desafio/${encodeURIComponent(novo)}`; if (matchMedia("(max-width: 899px)").matches) irAte(palco); } });
  const tituloDoMapa = el("h2");
  const palco = el("section", { class: "palco", "aria-label": "A rodada" });
  const placar = el("section", { class: "rodadas" });
  const acompanhamento = criarAcompanhamento();
  sinal.addEventListener("abort", () => { e.tocando = false; acompanhamento.fechar(); });

  trocar(raiz,
    el("header", { class: "abertura" }, el("h1", { tabindex: "-1" }, "Desafie a IA"),
      el("p", null, "Cause um problema em um galinheiro e passe os dias. A rede neural não é avisada: ela só vê os números que o funcionário anotaria. Em quantos dias ela percebe, e acerta o que é?")),
    el("div", { class: `desafio${e.problema ? " rodando" : ""}` },
      el("section", { class: "desafio-mapa" }, tituloDoMapa, mapa.no), palco, placar, oficina(e, sinal)));

  mapa.atualizar(resumo.galinheiros, limiar, e.codigo);
  desenharPlacar(placar);
  const avisar = (erro) => { if (erro.name !== "AbortError") recado(erro.message, "erro"); };
  if (e.problema) mostrarRodada().catch(avisar); else desenharEscolhas();

  // Um único caminho de atualização, venha o dia novo deste botão ou de outra pessoa (tempo real).
  let ultima = { dia: resumo.dia, pronta: Promise.resolve() };
  function atualizar(novo) {
    if (novo.dia !== ultima.dia) ultima = { dia: novo.dia, pronta: aplicar(novo) };
    return ultima.pronta;
  }
  ouvir("dia", (novo) => atualizar(novo).catch(avisar), sinal);
  ouvir("recomeco", esquecerTudo, sinal);

  async function aplicar(novo) {
    e.resumo = novo;
    mapa.atualizar(novo.galinheiros, limiar, e.codigo);
    if (e.problema) await lerRodada();
  }

  /** Recomeçaram a granja, aqui ou em outra aba: o problema desta rodada não existe mais, e as datas do placar também não. */
  function esquecerTudo(novo) {
    const tinhaRodada = Boolean(e.problema);
    Object.assign(e, { resumo: novo, tocando: false, recomecos: e.recomecos + 1 });
    ultima = { dia: novo.dia, pronta: Promise.resolve() };
    problemas.length = 0;
    guardarRodadas([]);
    desenharPlacar(placar);
    if (tinhaRodada) {
      novaRodada();
      if (!e.recomecando) recado("Recomeçaram a granja, e esta rodada acabou. Escolha outro problema.", "alerta");
    } else {
      mapa.atualizar(novo.galinheiros, limiar, e.codigo);
      desenharEscolhas();
    }
  }

  function desenharEscolhas() {
    tituloDoMapa.textContent = "1. Escolha o galinheiro";
    const g = e.resumo.galinheiros.find((x) => x.codigo === e.codigo);
    const causar = botaoQueEspera(`${ACOES[e.causa]} ${e.codigo}`, async () => {
      await mandar("/api/simulacao/problema", { galinheiro: e.codigo, causa: e.causa, severidade: e.forca }, sinal);
      e.problema = { galinheiro: e.codigo, causa: e.causa, severidade: e.forca, inicio: somaDias(e.resumo.dia, 1) };
      problemas.push(e.problema);
      await mostrarRodada();
      palco.querySelector(".controles .botao")?.focus({ preventScroll: true });
    }, { classe: "botao grande" });
    const opcao = (grupo, valor, atual, aoMudar, ...conteudo) => el("label", null, el("input", { type: "radio", name: grupo, value: valor, checked: valor === atual, onchange: () => { aoMudar(valor); causar.textContent = `${ACOES[e.causa]} ${e.codigo}`; } }), el("span", { class: "cartela" }, conteudo));
    trocar(palco,
      el("fieldset", { class: "causas" }, el("legend", null, el("h2", null, "2. Escolha o problema")), Object.entries(CAUSAS).map(([causa, c]) => opcao("causa", causa, e.causa, (v) => { e.causa = v; }, icone(causa), el("b", null, c.nome), el("small", null, c.efeito)))),
      el("fieldset", { class: "forcas" }, el("legend", null, el("h2", null, "3. Escolha a força")), FORCAS.map((f) => opcao("forca", f.valor, e.forca, (v) => { e.forca = v; }, el("b", null, f.nome), el("small", null, f.texto)))),
      g?.alertaAberto && el("p", { class: "ressalva" }, icone("alerta"), `O ${e.codigo} já está com alerta aberto. Para um teste limpo, escolha um galinheiro tranquilo.`),
      g && g.risco == null && el("p", { class: "ressalva" }, icone("alerta"), `O lote do ${e.codigo} é novo, e a rede só opina depois de 28 dias. Escolha outro galinheiro.`),
      causar);
  }

  async function mostrarRodada() {
    tituloDoMapa.textContent = "A granja agora";
    raiz.querySelector(".desafio").classList.add("rodando");
    trocar(palco, acompanhamento.no);
    desenharControles();
    await lerRodada();
  }

  async function lerRodada() {
    const { problema: p } = e;
    const passados = diasEntre(p.inicio, e.resumo.dia) + 1;
    const dias = Math.max(DIAS_NO_GRAFICO, Math.min(180, passados + 14));
    e.detalhe = await ler(`/api/galinheiros/${codigoNaUrl(p.galinheiro)}?dias=${dias}`, sinal);
    if (e.problema !== p) return; // a rodada acabou enquanto a resposta vinha
    e.percebeu ??= quandoPercebeu(e.detalhe.dias, p.inicio, limiar);
    acompanhamento.atualizar(e, passados);
    desenharControles();
    anotarRodada(e, passados);
    desenharPlacar(placar);
  }

  async function passarUmDia() {
    const { recomecos } = e;
    const novo = await mandar("/api/simulacao/avancar", { dias: 1 }, sinal);
    if (e.recomecos !== recomecos) return;
    // Se outra pessoa avançou logo depois, a notícia dela pode ter chegado antes desta resposta, que já está velha.
    if (novo.dia > ultima.dia) atualizar(novo);
    await ultima.pronta;
    diaAvancou(novo);
  }

  async function tocar() {
    e.tocando = true;
    desenharControles();
    const jaSabia = Boolean(e.percebeu);
    try {
      while (e.tocando && !sinal.aborted) {
        await passarUmDia();
        if (!e.problema) break;
        const acabou = (e.percebeu && !jaSabia) || diasEntre(e.problema.inicio, e.resumo.dia) + 1 >= DESISTE_EM;
        if (acabou) break;
        await new Promise((ok) => setTimeout(ok, RITMO_MS));
      }
    } catch (erro) {
      avisar(erro);
    } finally {
      e.tocando = false;
      if (!sinal.aborted) desenharControles();
    }
  }

  function novaRodada() {
    Object.assign(e, { problema: null, percebeu: null, detalhe: null });
    raiz.querySelector(".desafio").classList.remove("rodando");
    e.codigo = sugerir(e.resumo, problemas);
    mapa.atualizar(e.resumo.galinheiros, limiar, e.codigo);
    desenharEscolhas();
    irAte(raiz);
  }

  function desenharControles() {
    const tinhaFoco = acompanhamento.controles.contains(document.activeElement);
    const botao = (rotulo, nome, acao, classe, espera) => (espera ? botaoQueEspera([icone(nome), rotulo], acao, { classe }) : el("button", { type: "button", class: classe, onclick: acao }, icone(nome), rotulo));
    trocar(acompanhamento.controles,
      e.tocando ? botao("Pausar", "pausar", () => { e.tocando = false; }, "botao")
        : e.percebeu ? botao("Nova rodada", "desafio", novaRodada, "botao")
          : botao("Tocar os dias", "tocar", tocar, "botao"),
      !e.tocando && botao("Passar um dia", "adiante", passarUmDia, "botao discreto", true),
      !e.tocando && !e.percebeu && botao("Nova rodada", "desafio", novaRodada, "botao discreto"));
    if (tinhaFoco) acompanhamento.controles.querySelector("button")?.focus({ preventScroll: true });
  }
}

/** O galinheiro mais tranquilo, sem alerta nem problema causado há pouco. */
function sugerir(resumo, problemas) {
  const ocupados = new Set(problemas.filter((p) => diasEntre(p.inicio, resumo.dia) < DESISTE_EM).map((p) => p.galinheiro));
  // Sem risco é lote novo: a rede ainda não opina, então a rodada não daria em nada.
  const livres = resumo.galinheiros.filter((g) => !g.alertaAberto && g.risco != null && !ocupados.has(g.codigo));
  return [...(livres.length ? livres : resumo.galinheiros)].sort((a, b) => a.risco - b.risco)[0]?.codigo;
}

function acharProblema(problemas, codigo, hoje) {
  return problemas.filter((p) => p.galinheiro === codigo && diasEntre(p.inicio, hoje) < DESISTE_EM).sort((a, b) => (a.inicio < b.inicio ? 1 : -1))[0] ?? null;
}

function criarAcompanhamento() {
  const resumo = el("p", { class: "rodada-resumo" });
  const dia = el("p", { class: "rodada-dia", "aria-hidden": "true" });
  const veredito = el("div", { class: "rodada-veredito", role: "status", "aria-live": "polite" });
  const controles = el("div", { class: "controles" });
  const medidas = criarMedidasVivas();
  const linha = criarLinhaDoTempo();
  const no = el("div", { class: "rodada" }, resumo, el("div", { class: "rodada-palco" }, dia, veredito), controles, medidas.no, linha.no);

  function atualizar(e, passados) {
    const { problema: p, detalhe, percebeu, limiar } = e;
    const g = detalhe.atual;
    trocar(resumo, icone(p.causa), `${nomeDaCausa(p.causa)} no ${p.galinheiro}, força ${nomeDaForca(p.severidade)}. ${passados > 0 ? `Começou em ${dataCurta(p.inicio)}.` : `Começa em ${dataCurta(p.inicio)}.`}`);
    trocar(dia, el("span", null, "dia"), el("b", null, Math.max(0, passados)));
    no.dataset.fase = percebeu ? (percebeu.causa === p.causa ? "acertou" : "percebeu") : "esperando";
    trocar(veredito, textoDoVeredito(p, percebeu, passados, g.risco, limiar));
    medidas.atualizar(detalhe.dias, p.inicio, passados);
    linha.atualizar({
      dias: detalhe.dias, linhagem: g.linhagem, semana: g.semana, limiar, medidas: ["risco", "producao", "agua", "racao", "mortes"],
      marcos: [{ dia: p.inicio, tipo: "comeco", texto: "O problema começou" }, ...(percebeu ? [{ dia: percebeu.dia, tipo: "percebeu", texto: "A rede percebeu" }] : [])],
    });
  }
  return { no, controles, atualizar, fechar: linha.fechar };
}

function textoDoVeredito(p, percebeu, passados, risco, limiar) {
  const dizer = (frase, ...detalhes) => [el("h2", null, frase), el("p", null, detalhes)];
  if (percebeu) {
    const acertou = percebeu.causa === p.causa;
    const opiniao = !percebeu.causa || percebeu.causa === "normal" ? "Ela viu que algo estava errado, mas não soube dizer o quê." : [`Ela achou que era ${fraseDaCausa(percebeu.causa)}, com ${chance(percebeu.risco)} de chance de problema. `, el("b", { class: "resultado" }, icone(acertou ? "certo" : "fechar"), acertou ? "Acertou a causa." : `Errou a causa: era ${fraseDaCausa(p.causa)}.`)];
    return dizer(percebeu.levou === 1 ? "A rede percebeu no primeiro dia" : `A rede percebeu no dia ${percebeu.levou}`, opiniao);
  }
  if (passados <= 0) return dizer("O problema começa amanhã", "Passe os dias e acompanhe a chance de problema subir. A rede não sabe de nada.");
  if (passados >= DESISTE_EM) return dizer(`${passados} dias, e a rede não percebeu`, "Problema fraco se confunde com o balanço normal do galinheiro. A tela dos números mostra com que frequência isso acontece.");
  if (risco == null) return dizer("A rede ainda não opina aqui", "O lote deste galinheiro é novo. Ela precisa de 28 dias de números antes de dar uma opinião.");
  return dizer("A rede ainda não percebeu", `Por enquanto ela dá ${chance(risco)} de chance de problema. O alerta abre em ${chance(limiar)}.`);
}

const VIVAS = [
  { campo: "mlPorAve", nome: "Água", unidade: "ml por ave", escreve: (v) => numero(v) },
  { campo: "gramasPorAve", nome: "Ração", unidade: "g por ave", escreve: (v) => numero(v) },
  { campo: "producao3d", nome: "Produção", unidade: "ovos por 100 aves", escreve: (v) => porcento(v) },
  { campo: "mortas", nome: "Mortes", unidade: "no dia", escreve: (v) => numero(v), semPorcento: true },
];

/** Quatro números que mudam a cada dia, ao lado do que eram antes do problema. */
function criarMedidasVivas() {
  const nos = VIVAS.map((m) => {
    const valor = el("b"), nota = el("span", { class: "miudo" });
    return { ...m, valor, nota, atual: null, caixa: el("div", null, el("dt", null, m.nome, " ", el("span", { class: "miudo" }, m.unidade)), el("dd", null, valor, nota)) };
  });
  function atualizar(dias, inicio, passados) {
    for (const m of nos) {
      const agora = dias.at(-1)?.[m.campo] ?? null, antes = mediaAntes(dias, m.campo, inicio);
      contarAte(m, agora);
      const dif = agora != null && antes ? agora / antes - 1 : null;
      m.caixa.classList.toggle("mudou", passados > 0 && dif !== null && (m.semPorcento ? agora - antes >= 3 : Math.abs(dif) >= 0.08));
      m.nota.textContent = agora == null || antes == null ? "" : `era ${m.escreve(antes)}${m.semPorcento || Math.abs(dif) < 0.01 ? "" : `, ${dif < 0 ? "caiu" : "subiu"} ${Math.round(Math.abs(dif) * 100)}%`}`;
    }
  }
  return { no: el("dl", { class: "vivas" }, nos.map((m) => m.caixa)), atualizar };
}

function contarAte(m, ate) {
  const de = m.atual;
  m.atual = ate;
  if (ate == null || de == null || menosMovimento()) { m.valor.textContent = m.escreve(ate); return; }
  const comeco = performance.now();
  const quadro = (agora) => {
    if (m.atual !== ate) return;
    const f = Math.min(1, (agora - comeco) / 450);
    m.valor.textContent = m.escreve(de + (ate - de) * (1 - (1 - f) ** 3));
    if (f < 1) requestAnimationFrame(quadro);
  };
  requestAnimationFrame(quadro);
}

function anotarRodada({ problema: p, percebeu }, passados) {
  if (passados <= 0) return;
  const rodada = { ...p, achou: percebeu?.causa ?? null, levou: percebeu?.levou ?? null, passados };
  guardarRodadas([rodada, ...lerRodadas().filter((r) => !mesmaRodada(r, p))].slice(0, 12));
}

function desenharPlacar(placar) {
  const rodadas = lerRodadas();
  if (!rodadas.length) return trocar(placar);
  const certas = rodadas.filter((r) => r.achou === r.causa).length, vistas = rodadas.filter((r) => r.levou).length;
  trocar(placar, el("h2", null, "Suas rodadas"), el("p", null, `A rede percebeu ${vistas} de ${plural(rodadas.length, "problema", "problemas")} e acertou a causa em ${certas}.`),
    el("div", { class: "rolavel", tabindex: "0", role: "region", "aria-label": "Suas rodadas" }, el("table", null,
      el("thead", null, el("tr", null, ["Galinheiro", "Problema", "Força", "Percebeu", "Achou que era"].map((t) => el("th", { scope: "col" }, t)))),
      el("tbody", null, rodadas.map((r) => el("tr", null, el("th", { scope: "row" }, el("a", { href: `#/desafio/${encodeURIComponent(r.galinheiro)}` }, r.galinheiro)), el("td", null, nomeDaCausa(r.causa)), el("td", null, nomeDaForca(r.severidade)),
        el("td", null, r.levou ? `no dia ${r.levou}` : `não, em ${plural(r.passados, "dia", "dias")}`),
        el("td", null, r.levou ? el("span", { class: "resultado" }, icone(r.achou === r.causa ? "certo" : "fechar"), r.achou && r.achou !== "normal" ? nomeDaCausa(r.achou) : "Não soube dizer") : "")))))));
}

/** O que só quem entrou pode: ver o gabarito e recomeçar a granja. */
function oficina(e, sinal) {
  const lugar = el("div");
  async function gabarito() {
    if (!(await pedirLogin("O gabarito mostra os problemas de verdade. Entre para ver."))) return;
    const lista = await ler("/api/simulacao/gabarito", sinal);
    trocar(lugar, el("div", { class: "rolavel", tabindex: "0", role: "region", "aria-label": "Gabarito" }, el("table", null,
      el("thead", null, el("tr", null, ["Galinheiro", "Problema", "Força", "Começo", "Fim"].map((t) => el("th", { scope: "col" }, t)))),
      el("tbody", null, lista.toSorted((a, b) => (a.inicio < b.inicio ? 1 : -1)).map((i) => el("tr", null, el("th", { scope: "row" }, i.galinheiro), el("td", null, nomeDaCausa(i.causa)), el("td", null, nomeDaForca(i.severidade)), el("td", null, dataCurta(i.inicio)), el("td", null, dataCurta(i.fim))))))));
  }
  async function recomecar() {
    // No último dia da demonstração ninguém consegue avançar, então recomeçar fica livre para todos.
    const { diasRestantes } = await ler("/api/simulacao", sinal);
    if (diasRestantes > 0 && !(await pedirLogin("Recomeçar apaga os dias passados e os problemas causados. Entre para continuar."))) return;
    e.recomecando = true;
    try { granjaRecomecou(await mandar("/api/simulacao/reiniciar", {}, sinal)); } finally { e.recomecando = false; }
    recado("A granja voltou ao primeiro dia.");
    location.hash = "#/desafio?nova=" + Date.now();
  }
  return el("section", { class: "oficina" }, el("h2", null, "A granja é a mesma para todos"),
    el("p", null, "Quem abre esta página mexe na mesma granja inventada, então os dias podem andar sem você. Quem entra pode ver o gabarito e recomeçar do zero."),
    el("div", { class: "botoes" }, botaoQueEspera("Ver o gabarito", gabarito, { classe: "botao discreto" }), botaoQueEspera("Recomeçar a granja", recomecar, { classe: "botao discreto" })), lugar);
}
