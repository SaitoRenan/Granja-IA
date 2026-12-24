// Chamados aparecem em três telas (galinheiro, alertas e copiloto), sempre do mesmo jeito.
import { ler, mandar } from "./api.js";
import { el, trocar } from "./dom.js";
import { CAUSAS, haQuanto, nomeDaCausa, URGENCIAS } from "./formatos.js";
import { icone } from "./icones.js";
import { recado } from "./partes.js";
import { pedirLogin } from "./sessao.js";

export function escolhaDeCausa(nome, valor, semCausa) {
  const lista = el("select", { name: nome }, el("option", { value: "" }, semCausa), Object.entries(CAUSAS).map(([causa, c]) => el("option", { value: causa }, `${c.nome}: ${c.frase}`)));
  lista.value = valor ?? "";
  return lista;
}

function escolhaDeUrgencia(atual) {
  return el("fieldset", { class: "escolha" }, el("legend", null, "Urgência"), Object.entries(URGENCIAS).map(([valor, nome]) =>
    el("label", null, el("input", { type: "radio", name: "urgencia", value: valor, checked: Number(valor) === atual }), el("span", null, nome))));
}

export async function abrirFormularioDeChamado({ inicial = {}, aoSalvar }) {
  if (!(await pedirLogin("Para abrir um chamado é preciso entrar."))) return;
  const { galinheiros } = await ler("/api/granja").catch(() => ({ galinheiros: [] }));
  const janela = el("dialog", { class: "janela", "aria-labelledby": "chamado-titulo" });
  const erro = el("p", { class: "recado-erro", role: "alert" });
  const onde = el("select", { name: "galinheiro", required: true }, galinheiros.map((g) => el("option", { value: g.codigo }, g.codigo)));
  if (inicial.galinheiro) onde.value = inicial.galinheiro;

  async function salvar(evento) {
    evento.preventDefault();
    const campos = new FormData(evento.target), botao = evento.submitter;
    botao.disabled = true;
    try {
      const novo = await mandar("/api/chamados", {
        galinheiro: campos.get("galinheiro"), causa: campos.get("causa") || null, titulo: campos.get("titulo").trim(),
        texto: campos.get("texto").trim(), urgencia: Number(campos.get("urgencia")),
      });
      janela.close();
      recado(`Chamado aberto no ${novo.galinheiro}.`);
      aoSalvar?.(novo);
    } catch (e) {
      erro.textContent = e.message;
      botao.disabled = false;
    }
  }

  trocar(janela, el("form", { class: "formulario", onsubmit: salvar },
    el("h2", { id: "chamado-titulo" }, "Abrir chamado"),
    el("div", { class: "lado-a-lado" }, el("label", null, "Galinheiro", onde), el("label", null, "Causa", escolhaDeCausa("causa", inicial.causa, "Não sei ainda"))),
    el("label", null, "O que precisa ser feito", el("input", { name: "titulo", required: true, maxlength: 80, value: inicial.titulo ?? "", autofocus: true })),
    el("label", null, "Detalhes", el("textarea", { name: "texto", rows: 4, maxlength: 1000, value: inicial.texto ?? "" })),
    escolhaDeUrgencia(inicial.urgencia ?? 2), erro,
    el("div", { class: "botoes" }, el("button", { class: "botao", type: "submit" }, "Abrir chamado"), el("button", { class: "botao discreto", type: "button", onclick: () => janela.close() }, "Cancelar"))));
  janela.addEventListener("close", () => janela.remove());
  document.body.append(janela);
  janela.showModal();
}

export function itemDeChamado(c, { hoje, aoMudar, comGalinheiro = true }) {
  const lugar = el("div", { class: "registro-acao" });
  if (!c.resolvidoEm) trocar(lugar, el("button", { class: "botao discreto", type: "button", onclick: () => comecarAResolver(lugar, c, aoMudar) }, "Resolver"));
  return el("li", { class: `registro${c.resolvidoEm ? " feito" : ""}` },
    comGalinheiro && el("a", { class: "placa", href: `#/galinheiro/${encodeURIComponent(c.galinheiro)}` }, c.galinheiro),
    el("div", { class: "registro-corpo" },
      el("h3", null, c.titulo),
      el("p", { class: "miudo" }, c.causa && [icone(c.causa), `${nomeDaCausa(c.causa)}. `], `${URGENCIAS[c.urgencia] ?? "Sem urgência definida"}. Aberto ${haQuanto(c.abertoEm, hoje)} por ${c.abertoPor}.`),
      c.texto && el("p", { class: "texto-livre" }, c.texto),
      c.resolvidoEm && el("p", { class: "solucao" }, icone("certo"), el("span", null, `Resolvido ${haQuanto(c.resolvidoEm, hoje)}: ${c.solucao}`)),
      lugar));
}

async function comecarAResolver(lugar, chamado, aoMudar) {
  if (!(await pedirLogin("Para resolver um chamado é preciso entrar."))) return;
  const erro = el("p", { class: "recado-erro", role: "alert" });
  const solucao = el("textarea", { name: "solucao", rows: 2, required: true, maxlength: 1000 });
  async function salvar(evento) {
    evento.preventDefault();
    evento.submitter.disabled = true;
    try {
      const pronto = await mandar(`/api/chamados/${chamado.id}/resolver`, { solucao: solucao.value.trim() });
      recado(`Chamado do ${pronto.galinheiro} resolvido.`);
      aoMudar?.(pronto);
    } catch (e) {
      erro.textContent = e.message;
      evento.submitter.disabled = false;
    }
  }
  trocar(lugar, el("form", { class: "formulario", onsubmit: salvar }, el("label", null, "O que foi feito", solucao), erro, el("div", { class: "botoes" }, el("button", { class: "botao", type: "submit" }, "Salvar e resolver"))));
  solucao.focus();
}
