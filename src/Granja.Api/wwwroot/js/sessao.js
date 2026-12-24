// Quem está usando o painel, e a janela de entrar.
import { ErroDaApi, ler, mandar, quandoPerderLogin } from "./api.js";
import { el, trocar } from "./dom.js";

let usuario = null;
const ouvintes = new Set();

export const quemEntrou = () => usuario;
export function aoMudarSessao(acao) { ouvintes.add(acao); return () => ouvintes.delete(acao); }

function mudar(novo) {
  if ((usuario?.nome ?? null) === (novo?.nome ?? null)) return;
  usuario = novo;
  for (const acao of ouvintes) acao(usuario);
}
quandoPerderLogin(() => mudar(null));

export async function descobrirQuemEntrou() {
  // 401 aqui é o caso comum de quem só está olhando, não um erro.
  mudar(await ler("/api/eu").catch(() => null));
}

export async function sair() {
  await mandar("/api/sair");
  mudar(null);
}

const janela = el("dialog", { class: "janela", "aria-labelledby": "entrar-titulo" });
let resolver = null;

/** Abre a janela de entrar, se precisar. Resolve com true quando a pessoa está logada. */
export function pedirLogin(motivo) {
  if (usuario) return Promise.resolve(true);
  if (!janela.isConnected) document.body.append(janela);
  trocar(janela, formulario(motivo));
  janela.showModal();
  return new Promise((ok) => { resolver = ok; });
}
janela.addEventListener("close", () => { resolver?.(Boolean(usuario)); resolver = null; });

function formulario(motivo) {
  const recado = el("p", { class: "recado-erro", role: "alert" });
  const botao = el("button", { class: "botao", type: "submit" }, "Entrar");
  const nome = el("input", { name: "usuario", autocomplete: "username", required: true, value: "dono", autocapitalize: "none" });
  const senha = el("input", { name: "senha", type: "password", autocomplete: "current-password", required: true, autofocus: true });

  async function enviar(evento) {
    evento.preventDefault();
    botao.disabled = true;
    recado.textContent = "";
    try {
      const resposta = await mandar("/api/entrar", { usuario: nome.value.trim(), senha: senha.value });
      mudar(resposta?.nome ? resposta : await ler("/api/eu"));
      janela.close();
    } catch (erro) {
      recado.textContent = erro instanceof ErroDaApi && erro.status === 401 ? "Usuário ou senha não conferem." : erro.message;
      senha.select();
    } finally {
      botao.disabled = false;
    }
  }

  return el("form", { class: "formulario", method: "dialog", onsubmit: enviar },
    el("h2", { id: "entrar-titulo" }, "Entrar"),
    motivo && el("p", null, motivo),
    el("label", null, "Usuário", nome),
    el("label", null, "Senha", senha),
    recado,
    el("p", { class: "miudo" }, "Rodando no seu computador? A senha da demonstração é granja-demo. Em um servidor, ela aparece no registro da primeira vez que ele ligou."),
    el("div", { class: "botoes" }, botao, el("button", { class: "botao discreto", type: "button", onclick: () => janela.close() }, "Agora não")));
}
