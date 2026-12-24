// Pedaços de tela que aparecem em mais de um lugar.
import { el, trocar } from "./dom.js";
import { NIVEIS } from "./formatos.js";
import { icone } from "./icones.js";
import { ler } from "./api.js";

let modelo = null;
/** O modelo.json não muda enquanto a página está aberta, então basta pedir uma vez. */
export function lerModelo() {
  modelo ??= ler("/api/modelo").catch((erro) => { modelo = null; throw erro; });
  return modelo;
}

export function selo(nivel, texto = NIVEIS[nivel]) {
  return el("span", { class: `selo nivel-${nivel}` }, icone(["certo", "olho", "alerta"][nivel]), texto);
}

export function vazio(titulo, texto, ...acoes) {
  return el("div", { class: "vazio" }, el("p", { class: "vazio-titulo" }, titulo), texto && el("p", null, texto), ...acoes);
}

export function avisoDeErro(erro, tentar) {
  return el("div", { class: "falha", role: "alert" },
    el("p", { class: "vazio-titulo" }, erro.semConexao ? "Sem conexão" : "Não deu para carregar"),
    el("p", null, erro.message),
    tentar && el("button", { class: "botao", type: "button", onclick: tentar }, "Tentar de novo"));
}

/**
 * Busca os dados e desenha. Na primeira vez mostra "carregando"; nas seguintes mantém o desenho
 * anterior, mais apagado, para a página não pular. Devolve a função que busca de novo.
 */
export function carregar(raiz, buscar, desenhar, sinal) {
  let jaDesenhou = false;
  let rodada = 0;
  async function buscarDeNovo() {
    const minha = ++rodada;
    const tinhaFoco = raiz.contains(document.activeElement);
    raiz.setAttribute("aria-busy", "true");
    if (!jaDesenhou) trocar(raiz, el("p", { class: "carregando", role: "status" }, "Carregando…"));
    try {
      const dados = await buscar(sinal);
      if (sinal.aborted || minha !== rodada) return;
      desenhar(dados);
      jaDesenhou = true;
      // Se o botão em que a pessoa estava sumiu, o teclado volta para o começo da tela e não para o da página.
      if (tinhaFoco && !raiz.contains(document.activeElement)) raiz.querySelector("h1")?.focus({ preventScroll: true });
    } catch (erro) {
      if (erro.name === "AbortError" || sinal.aborted || minha !== rodada) return;
      if (jaDesenhou && erro.semConexao) recado(erro.message, "erro");
      else { jaDesenhou = false; trocar(raiz, avisoDeErro(erro, buscarDeNovo)); }
    } finally {
      if (minha === rodada) raiz.removeAttribute("aria-busy");
    }
  }
  buscarDeNovo();
  return buscarDeNovo;
}

/** Notícia chegando não pode apagar um formulário pela metade: nesse caso a tela espera. */
export const semAtropelar = (raiz, buscarDeNovo) => () => { if (!raiz.querySelector("form")) buscarDeNovo(); };

const recados = el("div", { class: "recados", role: "status", "aria-live": "polite" });
/** Um aviso curto no canto da tela, que some sozinho. */
export function recado(texto, tipo = "certo", { ir, rotulo } = {}) {
  if (!recados.isConnected) document.body.append(recados);
  const fechar = () => caixa.remove();
  const caixa = el("div", { class: `recado ${tipo}` }, icone(tipo === "certo" ? "certo" : "alerta"), el("p", null, texto),
    ir && el("a", { href: ir, onclick: fechar }, rotulo),
    el("button", { type: "button", class: "so-icone", "aria-label": "Fechar aviso", onclick: fechar }, icone("fechar")));
  recados.append(caixa);
  while (recados.children.length > 3) recados.firstChild.remove();
  setTimeout(fechar, tipo === "certo" ? 5_000 : 9_000);
}

/** Uma barra de 0 a 100% com o traço de onde o aviso dispara. */
export function medidor(valor, { limiar, nivel = 0 } = {}) {
  return el("div", { class: `medidor nivel-${nivel}`, "--valor": `${Math.max(0, Math.min(1, valor)) * 100}%`, "--limiar": limiar === undefined ? null : `${limiar * 100}%`, "aria-hidden": "true" },
    el("i"), limiar !== undefined && el("b"));
}

/** Botão que trava e mostra o erro enquanto a ação acontece. */
export function botaoQueEspera(rotulo, acao, { classe = "botao", ...resto } = {}) {
  const botao = el("button", { class: classe, type: "button", ...resto }, rotulo);
  botao.addEventListener("click", async () => {
    botao.disabled = true;
    try { await acao(); } catch (erro) { if (erro.name !== "AbortError") recado(erro.message, "erro"); } finally { botao.disabled = false; }
  });
  return botao;
}
