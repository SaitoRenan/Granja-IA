// Monta a página sem HTML em texto. Tudo o que vem da API entra como nó de texto, então um
// "<script>" dentro de um chamado aparece escrito na tela e não roda.

const SVG = "http://www.w3.org/2000/svg";

function preencher(no, atributos, filhos) {
  for (const [nome, valor] of Object.entries(atributos ?? {})) {
    if (valor === null || valor === undefined || valor === false) continue;
    if (nome.startsWith("on")) no.addEventListener(nome.slice(2), valor);
    // Variável de CSS vai pelo objeto style: a CSP do site proíbe estilo escrito no atributo.
    else if (nome.startsWith("--")) no.style.setProperty(nome, valor);
    else if (nome === "value" || nome === "checked") no[nome] = valor;
    else no.setAttribute(nome, valor === true ? "" : valor);
  }
  no.append(...filhos.flat(Infinity).filter((f) => f !== null && f !== undefined && f !== false));
  return no;
}

export const el = (nome, atributos, ...filhos) => preencher(document.createElement(nome), atributos, filhos);
export const svg = (nome, atributos, ...filhos) => preencher(document.createElementNS(SVG, nome), atributos, filhos);

export function trocar(no, ...filhos) {
  no.replaceChildren(...filhos.flat(Infinity).filter((f) => f !== null && f !== undefined && f !== false));
  return no;
}

export const menosMovimento = () => matchMedia("(prefers-reduced-motion: reduce)").matches;

/** Leva a tela até um pedaço da página, respeitando quem pediu menos movimento. */
export const irAte = (no) => no.scrollIntoView({ behavior: menosMovimento() ? "auto" : "smooth", block: "start" });
