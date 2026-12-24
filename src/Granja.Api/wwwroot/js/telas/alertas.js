// Alertas (o que a rede avisou) e chamados (o que as pessoas mandaram fazer).
// A resposta de cada alerta é o que permite treinar a rede de novo com casos de verdade.
import { ler, mandar } from "../api.js";
import { abrirFormularioDeChamado, escolhaDeCausa, itemDeChamado } from "../chamados.js";
import { el, trocar } from "../dom.js";
import { chance, CAUSAS, fraseDaCausa, haQuanto, nomeDaCausa } from "../formatos.js";
import { icone } from "../icones.js";
import { carregar, recado, semAtropelar, vazio } from "../partes.js";
import { pedirLogin } from "../sessao.js";
import { ouvir } from "../tempo-real.js";

export const titulo = () => "Alertas e chamados";

export function abrir(raiz, { consulta, sinal }) {
  const filtro = { aba: consulta.get("aba") === "chamados" ? "chamados" : "alertas", todos: consulta.get("todos") === "1", causa: consulta.get("causa") ?? "" };
  const buscarDeNovo = carregar(raiz, async () => {
    const abertos = !filtro.todos;
    const [resumo, alertas, chamados] = await Promise.all([
      ler("/api/granja", sinal), ler(`/api/alertas?abertos=${abertos}`, sinal),
      ler(`/api/chamados?abertos=${abertos}${filtro.causa ? `&causa=${encodeURIComponent(filtro.causa)}` : ""}`, sinal),
    ]);
    return { hoje: resumo.dia, alertas, chamados };
  }, (dados) => desenhar(raiz, filtro, dados, () => buscarDeNovo()), sinal);
  ouvir("dia", semAtropelar(raiz, buscarDeNovo), sinal);
  ouvir("alerta", semAtropelar(raiz, buscarDeNovo), sinal);
}

function endereco(filtro, mudancas) {
  const f = { ...filtro, ...mudancas };
  const partes = [f.aba === "chamados" && "aba=chamados", f.todos && "todos=1", f.causa && `causa=${f.causa}`].filter(Boolean);
  return `#/alertas${partes.length ? `?${partes.join("&")}` : ""}`;
}

function desenhar(raiz, filtro, { hoje, alertas, chamados }, buscarDeNovo) {
  const aba = (nome, rotulo, quantos) => el("a", { href: endereco(filtro, { aba: nome, causa: "" }), "aria-current": filtro.aba === nome ? "page" : null }, rotulo, " ", el("span", { class: "conta" }, quantos));
  const situacao = (todos, rotulo) => el("a", { href: endereco(filtro, { todos }), "aria-current": filtro.todos === todos ? "true" : null }, rotulo);
  trocar(raiz,
    el("header", { class: "abertura" }, el("h1", { tabindex: "-1" }, "Alertas e chamados"), el("p", null, filtro.aba === "alertas" ? "Diga se o alerta estava certo. A sua resposta fica guardada para ensinar a rede de novo." : "O que precisa ser consertado, e o que já foi.")),
    el("nav", { class: "abas", "aria-label": "O que mostrar" }, aba("alertas", "Alertas", alertas.filter((a) => !a.fechadoEm).length), aba("chamados", "Chamados", chamados.filter((c) => !c.resolvidoEm).length)),
    el("div", { class: "filtros" }, el("div", { class: "periodos" }, situacao(false, "Abertos"), situacao(true, "Todos")),
      filtro.aba === "chamados" && filtroDeCausa(filtro),
      filtro.aba === "chamados" && el("button", { class: "botao", type: "button", onclick: () => abrirFormularioDeChamado({ aoSalvar: buscarDeNovo }) }, "Abrir chamado")),
    filtro.aba === "alertas" ? listaDeAlertas(alertas, filtro, hoje, buscarDeNovo) : listaDeChamados(chamados, filtro, hoje, buscarDeNovo));
}

function filtroDeCausa(filtro) {
  const lista = escolhaDeCausa("causa", filtro.causa, "Todas as causas");
  lista.addEventListener("change", () => { location.hash = endereco(filtro, { causa: lista.value }); });
  return el("label", { class: "filtro-causa" }, el("span", { class: "so-leitor" }, "Causa"), lista);
}

function listaDeAlertas(alertas, filtro, hoje, buscarDeNovo) {
  if (!alertas.length) {
    return vazio(filtro.todos ? "Nenhum alerta até hoje" : "Nenhum alerta aberto", "O alerta abre sozinho quando a chance de problema passa do limite, e fecha depois de 4 dias tranquilos.",
      !filtro.todos && el("a", { class: "botao discreto", href: endereco(filtro, { todos: true }) }, "Ver os antigos"));
  }
  return el("ul", { class: "registros" }, alertas.map((a) => itemDeAlerta(a, hoje, buscarDeNovo)));
}

function itemDeAlerta(a, hoje, buscarDeNovo) {
  const lugar = el("div", { class: "registro-acao" });
  trocar(lugar, a.retorno ? respostaDada(a, () => responder(lugar, a, buscarDeNovo)) : el("div", { class: "botoes" },
    el("button", { class: "botao", type: "button", onclick: () => responder(lugar, a, buscarDeNovo, true) }, "Era problema mesmo"),
    el("button", { class: "botao discreto", type: "button", onclick: () => responder(lugar, a, buscarDeNovo, false) }, "Foi alarme falso")));
  return el("li", { class: `registro${a.fechadoEm ? " feito" : ""}` },
    el("a", { class: "placa", href: `#/galinheiro/${encodeURIComponent(a.galinheiro)}` }, a.galinheiro),
    el("div", { class: "registro-corpo" },
      el("h3", null, icone(CAUSAS[a.causa] ? a.causa : "alerta"), `Parece ${fraseDaCausa(a.causa)}`),
      el("p", { class: "miudo" }, `${chance(a.risco)} de chance de problema. Aberto ${haQuanto(a.abertoEm, hoje)}. ${a.fechadoEm ? `Fechado ${haQuanto(a.fechadoEm, hoje)}.` : "Ainda aberto."}`),
      el("p", { class: "texto-livre" }, a.texto), lugar));
}

function respostaDada({ retorno: r }, mudar) {
  // A pessoa vai no fim: o nome de usuário vem em minúsculas e ficaria estranho abrindo a frase.
  const texto = r.confirmado ? `Era problema mesmo${r.causaReal ? `: ${fraseDaCausa(r.causaReal)}` : ""}. Resposta de ${r.autor}.` : `Foi alarme falso. Resposta de ${r.autor}.`;
  return el("div", { class: "resposta" }, icone(r.confirmado ? "certo" : "fechar"), el("p", null, texto, r.observacao && el("span", { class: "texto-livre" }, ` ${r.observacao}`)), el("button", { class: "ligacao", type: "button", onclick: mudar }, "Mudar resposta"));
}

/** O palpite da rede só vem marcado para quem ainda não confirmou o alerta. */
const causaParaMarcar = ({ retorno, causa }) => (retorno?.confirmado ? retorno.causaReal : causa);

async function responder(lugar, alerta, buscarDeNovo, confirmado = alerta.retorno?.confirmado ?? true) {
  if (!(await pedirLogin("Para responder um alerta é preciso entrar."))) return;
  const erro = el("p", { class: "recado-erro", role: "alert" });
  // Quem já respondeu "não sei" não pode voltar ao formulário com o palpite da rede marcado: ele seria gravado como verdade.
  const causa = escolhaDeCausa("causaReal", causaParaMarcar(alerta), "Outra coisa, ou não sei");
  const blocoDaCausa = el("label", { hidden: !confirmado }, "O que era de verdade", causa);
  const opcao = (valor, nome) => el("label", null, el("input", { type: "radio", name: "confirmado", value: valor ? "sim" : "nao", checked: confirmado === valor, onchange: () => { blocoDaCausa.hidden = !valor; } }), el("span", null, nome));

  async function salvar(evento) {
    evento.preventDefault();
    const campos = new FormData(evento.target), sim = campos.get("confirmado") === "sim";
    evento.submitter.disabled = true;
    try {
      await mandar(`/api/alertas/${alerta.id}/retorno`, { confirmado: sim, causaReal: sim ? causa.value || null : null, observacao: campos.get("observacao").trim() || null });
      recado(sim ? `Anotado: era ${causa.value ? nomeDaCausa(causa.value).toLowerCase() : "problema mesmo"} no ${alerta.galinheiro}.` : `Anotado: alarme falso no ${alerta.galinheiro}.`);
      buscarDeNovo();
    } catch (e) {
      erro.textContent = e.message;
      evento.submitter.disabled = false;
    }
  }
  trocar(lugar, el("form", { class: "formulario", onsubmit: salvar },
    el("fieldset", { class: "escolha" }, el("legend", null, "O alerta estava certo?"), opcao(true, "Era problema mesmo"), opcao(false, "Foi alarme falso")),
    blocoDaCausa,
    el("label", null, "Observação (se quiser)", el("textarea", { name: "observacao", rows: 2, maxlength: 500, value: alerta.retorno?.observacao ?? "" })),
    erro, el("div", { class: "botoes" }, el("button", { class: "botao", type: "submit" }, "Salvar resposta"), el("button", { class: "botao discreto", type: "button", onclick: buscarDeNovo }, "Cancelar"))));
  lugar.querySelector("input:checked").focus();
}

function listaDeChamados(chamados, filtro, hoje, buscarDeNovo) {
  if (!chamados.length) return vazio(filtro.causa ? "Nenhum chamado com essa causa" : filtro.todos ? "Nenhum chamado até hoje" : "Nenhum chamado aberto", "Abra um chamado quando algo precisar de conserto, para ninguém esquecer.");
  return el("ul", { class: "registros" }, chamados.map((c) => itemDeChamado(c, { hoje, aoMudar: buscarDeNovo })));
}
