// O gráfico do galinheiro: várias medidas, uma embaixo da outra, no MESMO eixo de tempo.
// Empilhar mostra a ordem das coisas (a água caiu, depois a ração, depois os ovos) sem precisar
// de dois eixos no mesmo desenho, que inventam uma relação que não existe.
import { el, svg, trocar } from "./dom.js";
import { chance, dataCurta, dataPorExtenso, diasEntre, numero, porcento, somaDias } from "./formatos.js";
import { caminho, coluna, diasDoEixo, dominio, escala, faixa, marcas, meiaFaixaDoGuia } from "./contas-grafico.js";

const MARGEM = { esquerda: 40, direita: 12 };
const TITULO = 30;
const ESPACO = 12;
const EIXO = 24;

const MEDIDAS = {
  producao: { titulo: "Produção de 3 dias", unidade: "ovos por 100 aves", altura: 168, campo: "producao3d", escreve: (v) => porcento(v) },
  risco: { titulo: "Chance de problema", unidade: (dados) => `avisa em ${chance(dados.limiar)}`, altura: 84, campo: "risco", escreve: chance },
  agua: { titulo: "Água", unidade: "ml por ave", altura: 72, campo: "mlPorAve", escreve: (v) => numero(v) },
  racao: { titulo: "Ração", unidade: "g por ave", altura: 72, campo: "gramasPorAve", escreve: (v) => numero(v) },
  mortes: { titulo: "Mortes", unidade: "aves no dia", altura: 60, campo: "mortas", escreve: (v) => numero(v) },
  temperatura: { titulo: "Temperatura", unidade: "da mínima à máxima, °C", altura: 64, campo: "tmax", escreve: (v) => numero(v) },
};
export const TODAS_AS_MEDIDAS = Object.keys(MEDIDAS);

/**
 * @param dados { dias, previsao?, linhagem, semana, limiar, marcos: [{dia, texto, tipo}], medidas }
 */
export function criarLinhaDoTempo() {
  const quadro = el("div", { class: "tempo-quadro" });
  const leitura = el("div", { class: "leitura", hidden: true });
  const falada = el("p", { class: "so-leitor", "aria-live": "polite" });
  const no = el("div", { class: "tempo", tabindex: "0", role: "group", "aria-label": "Gráfico por dia. Use as setas para andar pelos dias." }, quadro, leitura, falada);
  let dados = null, medidasDaTela = null, escolhido = null, peloMouse = false, larguraDesenhada = 0;

  function desenhar() {
    if (!dados || !quadro.clientWidth) return;
    larguraDesenhada = quadro.clientWidth;
    const montado = montar(dados, quadro.clientWidth);
    medidasDaTela = montado;
    trocar(quadro, montado.desenho);
    apontar(escolhido);
  }

  function apontar(i) {
    escolhido = i;
    const mira = quadro.querySelector(".mira");
    leitura.hidden = i == null;
    mira?.setAttribute("visibility", i == null ? "hidden" : "visible");
    if (i == null || !mira) return;
    const x = medidasDaTela.x(i);
    mira.setAttribute("d", emPe(x, medidasDaTela.faixas));
    trocar(leitura, lerDia(dados, i));
    const largura = quadro.clientWidth, cabe = largura - x > leitura.offsetWidth + 20;
    leitura.style.setProperty("--x", `${Math.max(0, cabe ? x + 12 : x - leitura.offsetWidth - 12)}px`);
  }

  function andar(evento) {
    const total = medidasDaTela ? medidasDaTela.total : 0;
    const hoje = dados ? dados.dias.length - 1 : 0;
    const passos = { ArrowLeft: -1, ArrowRight: 1, PageUp: -7, PageDown: 7 };
    let novo = null;
    if (evento.key in passos) novo = escolhido == null ? hoje : escolhido + passos[evento.key];
    else if (evento.key === "Home") novo = 0;
    else if (evento.key === "End") novo = total - 1;
    else if (evento.key === "Escape") return apontar(null);
    if (novo == null) return;
    evento.preventDefault();
    peloMouse = false;
    apontar(Math.max(0, Math.min(total - 1, novo)));
    falada.textContent = leitura.textContent;
  }

  quadro.addEventListener("pointermove", (e) => {
    if (!medidasDaTela) return;
    const x = e.clientX - quadro.getBoundingClientRect().left;
    peloMouse = true;
    apontar(Math.max(0, Math.min(medidasDaTela.total - 1, Math.round(medidasDaTela.dia(x)))));
  });
  // O mouse só apaga o dia que ele mesmo escolheu: parado em cima do gráfico, ele "sai" quando a tela se mexe.
  quadro.addEventListener("pointerleave", (e) => { if (e.pointerType === "mouse" && peloMouse) apontar(null); });
  no.addEventListener("keydown", andar);
  no.addEventListener("blur", () => apontar(null));
  // O observador também avisa ao começar e quando só a altura muda; nesses casos o desenho já está certo.
  const observador = new ResizeObserver(() => { if (quadro.clientWidth !== larguraDesenhada) desenhar(); });
  observador.observe(quadro);

  return { no, atualizar(novos) { dados = novos; escolhido = null; desenhar(); }, fechar: () => observador.disconnect() };
}

function montar(dados, largura) {
  const { dias, previsao, medidas = TODAS_AS_MEDIDAS } = dados;
  const primeiro = dias[0].dia, total = dias.length + (previsao?.pontos.length ?? 0);
  // Um dia de folga nas pontas para a primeira e a última coluna não saírem do quadro.
  const x = escala([-0.5, total - 0.5], [MARGEM.esquerda, largura - MARGEM.direita]);
  const dia = escala([MARGEM.esquerda, largura - MARGEM.direita], [-0.5, total - 0.5]);
  const passo = x(1) - x(0);
  const partes = [], faixas = [];
  let y = 0;
  for (const nome of medidas) {
    const m = MEDIDAS[nome], topo = y + TITULO, base = topo + m.altura;
    partes.push(titulo(m, dados, dias, y + 15, largura), DESENHOS[nome]({ dados, dias, m, x, passo, topo, base, largura, previsao }));
    faixas.push([topo, base]);
    y = base + ESPACO;
  }
  const fundo = y - ESPACO + 2;
  partes.push(eixo(primeiro, total, x, largura, fundo), marcos(dados, primeiro, x, faixas), svg("path", { class: "mira", visibility: "hidden" }));
  const altura = fundo + EIXO;
  return { desenho: svg("svg", { class: "desenho", width: largura, height: altura, viewBox: `0 0 ${largura} ${altura}`, "aria-hidden": "true" }, partes), x, dia, total, faixas };
}

function titulo(m, dados, dias, y, largura) {
  const ultimo = dias.at(-1)[m.campo];
  return [
    svg("text", { class: "g-titulo", x: 0, y }, m.titulo, svg("tspan", { class: "g-unidade", dx: 6 }, typeof m.unidade === "function" ? m.unidade(dados) : m.unidade)),
    svg("text", { class: "g-agora", x: largura - MARGEM.direita, y, "text-anchor": "end" }, m.escreve(ultimo)),
  ];
}

function grade(valores, y, largura, escreve = numero) {
  return valores.map((v) => [
    svg("path", { class: "g-grade", d: `M${MARGEM.esquerda} ${y(v)}H${largura - MARGEM.direita}` }),
    svg("text", { class: "g-marca", x: MARGEM.esquerda - 6, y: y(v) + 4, "text-anchor": "end" }, escreve(v)),
  ]);
}

const DESENHOS = {
  producao({ dados, dias, x, topo, base, largura, previsao }) {
    const meia = dias.map((d, i) => meiaFaixaDoGuia(dados.linhagem, dados.semana - Math.floor((dias.length - 1 - i) / 7)));
    const guia = dias.map((d, i) => (d.esperado == null ? [null, null] : [d.esperado + meia[i], d.esperado - meia[i]]));
    const [a, b] = dominio([...dias.map((d) => d.producao3d), ...guia.flat(), ...(previsao?.pontos ?? []).flatMap((p) => [p.p10, p.p90])], { maximo: 100, folga: 0.06, largura: 18 });
    const y = escala([a, b], [base, topo]);
    const ultimo = dias.length - 1;
    return [
      grade(marcas([a, b], 4), y, largura),
      svg("path", { class: "g-guia", d: faixa(dias.map((d, i) => [x(i), guia[i][0] == null ? null : y(guia[i][0]), guia[i][1] == null ? null : y(guia[i][1])])) }),
      previsao && leque({ previsao, dias, x, y, ultimo, topo, base, largura }),
      svg("path", { class: "g-linha", d: caminho(dias.map((d, i) => [x(i), d.producao3d == null ? null : y(d.producao3d)])) }),
      ponto(dias, "producao3d", x, y),
    ];
  },
  risco({ dados, dias, x, passo, topo, base, largura }) {
    const y = escala([0, 1], [base, topo]), grossura = Math.max(2, Math.min(22, passo - 2));
    return [
      grade([0, 0.5, 1], y, largura, (v) => `${v * 100}%`),
      dias.map((d, i) => d.risco != null && svg("path", { class: d.risco >= dados.limiar ? "g-coluna alta" : "g-coluna", d: coluna(x(i) - grossura / 2, Math.min(base - 1.5, y(d.risco)), grossura, base) })),
      svg("path", { class: "g-limite", d: `M${MARGEM.esquerda} ${y(dados.limiar)}H${largura - MARGEM.direita}` }),
    ];
  },
  agua: linhaSimples,
  racao: linhaSimples,
  mortes({ dias, x, passo, topo, base, largura }) {
    const [a, b] = dominio([...dias.map((d) => d.mortas), 4], { incluirZero: true, folga: 0.05 });
    const y = escala([a, b], [base, topo]), grossura = Math.max(2, Math.min(22, passo - 2));
    return [grade(marcas([0, b], 2), y, largura), dias.map((d, i) => d.mortas > 0 && svg("path", { class: "g-coluna", d: coluna(x(i) - grossura / 2, y(d.mortas), grossura, base) }))];
  },
  temperatura({ dias, x, topo, base, largura }) {
    const [a, b] = dominio(dias.flatMap((d) => [d.tmax, d.tmin]), { largura: 12 });
    const y = escala([a, b], [base, topo]);
    const lugar = (v) => (v == null ? null : y(v));
    return [grade(marcas([a, b], 2), y, largura), svg("path", { class: "g-temperatura", d: faixa(dias.map((d, i) => [x(i), lugar(d.tmax), lugar(d.tmin)])) }), svg("path", { class: "g-linha", d: caminho(dias.map((d, i) => [x(i), lugar(d.tmax)])) }), ponto(dias, "tmax", x, y)];
  },
};

const maiorDe = (valores) => Math.max(...valores.filter((v) => v != null));

function linhaSimples({ dias, m, x, topo, base, largura }) {
  const valores = dias.map((d) => d[m.campo]);
  if (valores.every((v) => v == null)) return svg("text", { class: "g-nota", x: MARGEM.esquerda, y: (topo + base) / 2 }, `${m.titulo} sem medição neste galinheiro.`);
  const [a, b] = dominio(valores, { folga: 0.12, largura: 0.35 * maiorDe(valores) });
  const y = escala([a, b], [base, topo]);
  return [grade(marcas([a, b], 2), y, largura), svg("path", { class: "g-linha", d: caminho(valores.map((v, i) => [x(i), v == null ? null : y(v)])) }), ponto(dias, m.campo, x, y)];
}

function ponto(dias, campo, x, y) {
  const i = dias.findLastIndex((d) => d[campo] != null);
  return i >= 0 && svg("circle", { class: "g-ponto", cx: x(i), cy: y(dias[i][campo]), r: 4 });
}

function leque({ previsao, dias, x, y, ultimo, topo, base, largura }) {
  const agora = dias[ultimo].producao3d;
  const saida = agora == null ? [] : [[x(ultimo), y(agora), y(agora)]];
  const pontos = previsao.pontos.map((p, i) => ({ x: x(ultimo + 1 + i), ...p }));
  return [
    svg("path", { class: "g-hoje", d: `M${x(ultimo)} ${topo - 4}V${base}` }),
    svg("path", { class: "g-leque", d: faixa([...saida, ...pontos.map((p) => [p.x, y(p.p90), y(p.p10)])]) }),
    svg("path", { class: "g-previsto", d: caminho([...saida, ...pontos.map((p) => [p.x, y(p.p50)])]) }),
    largura > 560 && svg("text", { class: "g-nota", x: x(ultimo) + 5, y: base - 6 }, "previsão"),
  ];
}

function eixo(primeiro, total, x, largura, y) {
  const ultimo = somaDias(primeiro, total - 1);
  return [
    svg("path", { class: "g-base", d: `M${MARGEM.esquerda} ${y}H${largura - MARGEM.direita}` }),
    diasDoEixo(primeiro, ultimo, largura - MARGEM.esquerda - MARGEM.direita).map((n) => {
      const ponta = x(n) > largura - MARGEM.direita - 18 ? "end" : "middle";
      return svg("text", { class: "g-marca", x: ponta === "end" ? largura - MARGEM.direita : x(n), y: y + 17, "text-anchor": ponta }, dataCurta(somaDias(primeiro, n)));
    }),
  ];
}

/** Uma linha vertical que pula os títulos, para não riscar o número de hoje. */
const emPe = (x, faixas) => faixas.map(([topo, base]) => `M${x} ${topo}V${base}`).join("");

/** Linhas verticais no dia em que algo aconteceu: o problema começou, a rede percebeu, abriu alerta. */
function marcos({ marcos: lista = [], dias }, primeiro, x, faixas) {
  return lista.filter((m) => m.dia >= primeiro && m.dia <= dias.at(-1).dia).map((m) => {
    const i = diasEntre(primeiro, m.dia);
    return svg("g", { class: `marco ${m.tipo}` }, svg("path", { d: emPe(x(i), faixas) }), svg("path", { class: "marco-ponta", d: `M${x(i) - 5} ${TITULO - 6}h10l-5 7z` }));
  });
}

function lerDia(dados, i) {
  const d = dados.dias[i];
  const par = (nome, valor) => el("div", null, el("dd", null, valor), el("dt", null, nome));
  if (!d) {
    const p = dados.previsao.pontos[i - dados.dias.length];
    return [el("p", null, dataPorExtenso(p.dia)), el("dl", null, par("previsão do meio", porcento(p.p50)), par("em 8 de cada 10 vezes", `${numero(p.p10, 1)} a ${porcento(p.p90)}`))];
  }
  const acontecimentos = (dados.marcos ?? []).filter((m) => m.dia === d.dia).map((m) => el("p", { class: "leitura-marco" }, m.texto));
  if (d.ovos == null && d.mortas == null && d.racaoKg == null) return [el("p", null, dataPorExtenso(d.dia)), acontecimentos, el("p", null, "Dia sem lançamento.")];
  return [
    el("p", null, dataPorExtenso(d.dia)), acontecimentos,
    el("dl", null,
      par("produção de 3 dias", porcento(d.producao3d)), d.esperado != null && par("meio do guia", porcento(d.esperado)),
      par("chance de problema", chance(d.risco)), par("ml de água por ave", numero(d.mlPorAve)), par("g de ração por ave", numero(d.gramasPorAve)),
      par("mortes", numero(d.mortas)), par("temperatura", d.tmax == null ? "sem dado" : `${numero(d.tmin)} a ${numero(d.tmax)} °C`)),
  ];
}

/** Os mesmos números em tabela, para quem não enxerga o gráfico ou quer o valor exato. */
export function tabelaDosDias(dias) {
  const colunas = [["Dia", (d) => dataCurta(d.dia)], ["Aves", (d) => numero(d.avesVivas)], ["Ovos", (d) => numero(d.ovos)], ["Produção 3 dias", (d) => porcento(d.producao3d)], ["Guia", (d) => porcento(d.esperado)], ["Chance de problema", (d) => chance(d.risco)], ["Água (ml/ave)", (d) => numero(d.mlPorAve)], ["Ração (g/ave)", (d) => numero(d.gramasPorAve)], ["Mortes", (d) => numero(d.mortas)], ["Mín. e máx. (°C)", (d) => (d.tmax == null ? "sem dado" : `${numero(d.tmin)} a ${numero(d.tmax)}`)]];
  return el("details", { class: "tabela-gemea" }, el("summary", null, "Ver estes números em tabela"),
    el("div", { class: "rolavel", tabindex: "0", role: "region", "aria-label": "Tabela dos dias" },
      el("table", null, el("thead", null, el("tr", null, colunas.map(([nome]) => el("th", { scope: "col" }, nome)))),
        el("tbody", null, dias.toReversed().map((d) => el("tr", null, colunas.map(([, valor], i) => el(i ? "td" : "th", i ? null : { scope: "row" }, valor(d)))))))));
}
