// O mapa da granja: cada galinheiro no lugar em que fica, visto de cima. Bloco B em cima, A embaixo,
// C ao lado. No celular o mapa deita (B na esquerda, A na direita) para cada galinheiro caber no dedo.
import { el, svg, trocar } from "./dom.js";
import { chance, fraseDaCausa, nivelDoGalinheiro, nomeDaCausa, NIVEIS, porcento } from "./formatos.js";
import { tracoDoGalinheiro } from "./contas-grafico.js";
import { icone } from "./icones.js";
import { medidor } from "./partes.js";

const TRACO = { largura: 100, altura: 44 };

export function traco(producao, esperado) {
  const { linha, guia, fim } = tracoDoGalinheiro(producao, esperado, TRACO);
  return svg("svg", { class: "traco", viewBox: `0 0 ${TRACO.largura} ${TRACO.altura}`, preserveAspectRatio: "none", "aria-hidden": "true" },
    guia != null && svg("path", { class: "traco-guia", d: `M0 ${guia}H${TRACO.largura}` }),
    svg("path", { class: "traco-linha", d: linha }),
    // Um traço de comprimento zero com ponta redonda continua redondo quando o desenho estica.
    fim && svg("path", { class: "traco-fim", d: `M${fim[0]} ${fim[1]}h.01` }));
}

// Lote com menos de 28 dias: a rede ainda não opina, e "risco 0%" seria mentira.
const semOpiniao = (g) => g.risco == null;

function falado(g, nivel) {
  if (semOpiniao(g) && nivel === 0) return `${g.codigo}: lote novo, a rede ainda não opina, produção ${porcento(g.producao3d)}`;
  const suspeita = nivel === 2 && g.causaProvavel !== "normal" ? `, suspeita de ${fraseDaCausa(g.causaProvavel)}` : "";
  return `${g.codigo}: ${NIVEIS[nivel].toLowerCase()}, chance de problema ${chance(g.risco)}${suspeita}, produção ${porcento(g.producao3d)}`;
}

function conteudo(g, nivel, limiar) {
  const certeza = nivel === 2 && g.causaProvavel !== "normal";
  return [
    el("span", { class: "galpao-topo" }, el("b", null, g.codigo), nivel > 0 && icone(nivel === 2 ? "alerta" : "olho")),
    traco(g.producao14d, g.esperado),
    el("span", { class: "galpao-pe" }, nivel === 2 && el("span", { class: "galpao-causa" }, certeza ? `${nomeDaCausa(g.causaProvavel)}?` : "Conferir"), el("span", { class: "galpao-risco" }, semOpiniao(g) ? "lote novo" : ["risco ", el("b", null, chance(g.risco))])),
    !semOpiniao(g) && medidor(g.risco, { limiar, nivel }),
  ];
}

/**
 * Cria o mapa e devolve { no, atualizar }. Com `aoEscolher` os galinheiros viram botões de escolha;
 * sem ele são links para a tela do galinheiro.
 */
export function criarMapa({ aoEscolher, deitado = false } = {}) {
  const lugares = new Map();
  const no = el("div", { class: `mapa${deitado ? " deitado" : ""}`, role: "group", "aria-label": "Mapa da granja" },
    ["B", "A", "C"].map((bloco) => el("p", { class: `mapa-bloco bloco-${bloco}`, "aria-hidden": "true" }, `Bloco ${bloco}`)),
    el("div", { class: "mapa-rua", "aria-hidden": "true" }));

  function criarGalpao(g) {
    const posicao = { "data-bloco": g.codigo[0], "--n": Number.parseInt(g.codigo.slice(1), 10) || 1 };
    const galpao = aoEscolher
      ? el("button", { type: "button", "aria-pressed": "false", onclick: () => aoEscolher(g.codigo), ...posicao })
      : el("a", { href: `#/galinheiro/${encodeURIComponent(g.codigo)}`, ...posicao });
    no.append(galpao);
    lugares.set(g.codigo, galpao);
    return galpao;
  }

  function atualizar(galinheiros, limiar, escolhido = null) {
    for (const g of galinheiros) {
      const galpao = lugares.get(g.codigo) ?? criarGalpao(g);
      const nivel = nivelDoGalinheiro(g, limiar);
      const acabouDeSubir = galpao.dataset.nivel !== undefined && Number(galpao.dataset.nivel) < 2 && nivel === 2;
      galpao.className = `galpao nivel-${nivel}${acabouDeSubir ? " acabou-de-subir" : ""}`;
      galpao.dataset.nivel = nivel;
      galpao.setAttribute("aria-label", falado(g, nivel));
      if (aoEscolher) galpao.setAttribute("aria-pressed", String(g.codigo === escolhido));
      trocar(galpao, conteudo(g, nivel, limiar));
    }
  }
  return { no, atualizar };
}

export function legendaDoMapa(limiar) {
  return el("div", { class: "legenda-mapa" },
    el("p", null, svg("svg", { class: "amostra", viewBox: "0 0 34 16", "aria-hidden": "true" }, svg("path", { class: "traco-guia", d: "M0 6H34" }), svg("path", { class: "traco-linha", d: "M1 6 8 5 15 7 22 6 32 13" })),
      "Produção dos últimos 14 dias. A linha fina é o que o guia da linhagem espera."),
    el("p", null, icone("olho"), "De olho: chegando perto do aviso."),
    el("p", null, icone("alerta"), `Precisa de atenção: chance de problema de ${chance(limiar)} ou mais, ou alerta ainda aberto.`));
}
