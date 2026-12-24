// Ponto de partida: topo da página, tema, rotas por hash e tempo real.
import { el, trocar } from "./dom.js";
import { dataCompleta, nomeDaCausa } from "./formatos.js";
import { icone } from "./icones.js";
import { avisoDeErro, botaoQueEspera, recado } from "./partes.js";
import { aoMudarSessao, descobrirQuemEntrou, pedirLogin, quemEntrou, sair } from "./sessao.js";
import { ligarTempoReal, ouvir } from "./tempo-real.js";

const ROTAS = [
  { molde: /^\/?$/, aba: "hoje", tela: () => import("./telas/hoje.js") },
  { molde: /^\/galinheiro\/(?<codigo>[^/]+)$/, aba: "hoje", tela: () => import("./telas/galinheiro.js") },
  { molde: /^\/alertas$/, aba: "alertas", tela: () => import("./telas/alertas.js") },
  { molde: /^\/desafio(?:\/(?<codigo>[^/]+))?$/, aba: "desafio", tela: () => import("./telas/desafio.js") },
  { molde: /^\/numeros$/, aba: "numeros", tela: () => import("./telas/numeros.js") },
  { molde: /^\/copiloto$/, aba: "copiloto", tela: () => import("./telas/copiloto.js") },
];

const tela = document.querySelector("#tela");
let atual = null;

function lerEndereco() {
  const [caminho, consulta = ""] = location.hash.replace(/^#/, "").split("?");
  for (const rota of ROTAS) {
    const achou = rota.molde.exec(caminho);
    if (!achou) continue;
    try {
      const codigo = achou.groups?.codigo && decodeURIComponent(achou.groups.codigo).toUpperCase();
      return { ...rota, codigo, consulta: new URLSearchParams(consulta) };
    } catch {
      return null; // um "%" solto no endereço
    }
  }
  return null;
}

/** Troca de tela. Cada tela recebe um sinal que é cancelado quando a pessoa sai dela. */
async function navegar() {
  const primeira = atual === null;
  atual?.abort();
  atual = new AbortController();
  const sinal = atual.signal;
  const rota = lerEndereco();
  for (const link of document.querySelectorAll("[data-aba]")) {
    if (link.dataset.aba === rota?.aba) link.setAttribute("aria-current", "page");
    else link.removeAttribute("aria-current");
  }
  if (rota) await abrirTela(rota, sinal);
  else mostrarPerdido();
  if (primeira || sinal.aborted) return;
  scrollTo({ top: 0 });
  focarNoTitulo(sinal);
}

async function abrirTela(rota, sinal) {
  try {
    const modulo = await rota.tela();
    if (sinal.aborted) return;
    document.title = `${modulo.titulo(rota)} - Granja IA`;
    trocar(tela);
    tela.className = `tela-${rota.aba}`;
    modulo.abrir(tela, { ...rota, sinal });
  } catch {
    if (sinal.aborted) return;
    trocar(tela, avisoDeErro({ semConexao: !navigator.onLine, message: "Uma parte da página não chegou. Confira a internet e tente de novo." }, () => location.reload()));
  }
}

/** Quem usa leitor de tela precisa saber que a tela trocou: o foco vai para o título assim que ele existir. */
function focarNoTitulo(sinal) {
  const focar = () => {
    const titulo = tela.querySelector("h1");
    titulo?.focus({ preventScroll: true });
    return Boolean(titulo);
  };
  if (focar()) return;
  const vigia = new MutationObserver(() => { if (focar()) vigia.disconnect(); });
  vigia.observe(tela, { childList: true });
  sinal.addEventListener("abort", () => vigia.disconnect());
}

function mostrarPerdido() {
  document.title = "Página não encontrada - Granja IA";
  trocar(tela, el("div", { class: "vazio" }, el("h1", { tabindex: "-1" }, "Esta página não existe"), el("a", { class: "botao", href: "#/" }, "Ver a granja hoje")));
}

function desenharConta() {
  const usuario = quemEntrou();
  const aoSair = async () => { await sair(); recado("Você saiu."); };
  trocar(document.querySelector("#conta"), usuario
    ? botaoQueEspera([icone("pessoa"), el("span", null, "Sair")], aoSair, { classe: "botao-topo", "aria-label": `Sair (${usuario.nome})` })
    : el("button", { class: "botao-topo", type: "button", onclick: () => pedirLogin() }, icone("pessoa"), el("span", null, "Entrar")));
}

function ligarTema() {
  const raiz = document.documentElement, noSistema = matchMedia("(prefers-color-scheme: dark)");
  const botao = document.querySelector("#tema");
  const estaEscuro = () => (raiz.dataset.tema ? raiz.dataset.tema === "escuro" : noSistema.matches);
  const contar = () => botao.setAttribute("aria-label", estaEscuro() ? "Usar tema claro" : "Usar tema escuro");
  botao.append(icone("tema"));
  botao.addEventListener("click", () => {
    raiz.dataset.tema = estaEscuro() ? "claro" : "escuro";
    try { localStorage.setItem("granja-ia.tema", raiz.dataset.tema); } catch { /* sem armazenamento, o tema vale só para esta visita */ }
    contar();
  });
  noSistema.addEventListener("change", contar);
  contar();
}

const SITUACOES = { "ao-vivo": "Ao vivo", "sem-vivo": "Atualiza a cada minuto", "sem-conexao": "Sem conexão" };
function mostrarSituacao(situacao) {
  const lugar = document.querySelector("#situacao");
  lugar.dataset.situacao = situacao;
  lugar.textContent = SITUACOES[situacao] ?? "";
}

// No desafio a pessoa está passando os dias de propósito: avisar cada um seria barulho.
const noDesafio = () => location.hash.startsWith("#/desafio");

for (const link of document.querySelectorAll("[data-aba]")) link.prepend(icone(link.dataset.aba));
document.querySelector(".pular").addEventListener("click", (e) => { e.preventDefault(); tela.focus(); });
ligarTema();
desenharConta();
aoMudarSessao(desenharConta);
descobrirQuemEntrou();
ouvir("situacao", mostrarSituacao);
ouvir("dia", (resumo) => { if (!noDesafio()) recado(`A granja passou para ${dataCompleta(resumo.dia)}.`); });
ouvir("alerta", (a) => {
  if (noDesafio()) return;
  recado(`Alerta novo no ${a.galinheiro}: ${nomeDaCausa(a.causa).toLowerCase()}.`, "alerta", { ir: `#/galinheiro/${encodeURIComponent(a.galinheiro)}`, rotulo: "Ver" });
});
addEventListener("hashchange", navegar);
navegar();
ligarTempoReal();
