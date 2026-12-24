// O copiloto escreve parágrafos, listas com "- " e **negrito**. Isto vira uma lista de blocos,
// e a tela cria os elementos um por um. Nada do que ele escreve é lido como HTML.

const MARCADOR = /^\s*(?:[-*•]|\d+[.)])\s+/;

function pedacos(linha) {
  return linha.split(/(\*\*[^*]+\*\*)/).filter(Boolean).map((p) =>
    p.length > 4 && p.startsWith("**") && p.endsWith("**") ? { texto: p.slice(2, -2), forte: true } : { texto: p, forte: false });
}

/** @returns {{ tipo: "paragrafo" | "lista", linhas: { texto: string, forte: boolean }[][] }[]} */
export function organizar(texto) {
  const blocos = [];
  for (const linha of texto.split("\n")) {
    const limpa = linha.replace(/^#+\s*/, "");
    if (!limpa.trim()) { blocos.push(null); continue; }
    const tipo = MARCADOR.test(limpa) ? "lista" : "paragrafo";
    if (blocos.at(-1)?.tipo !== tipo) blocos.push({ tipo, linhas: [] });
    blocos.at(-1).linhas.push(pedacos(tipo === "lista" ? limpa.replace(MARCADOR, "") : limpa));
  }
  return blocos.filter(Boolean);
}
