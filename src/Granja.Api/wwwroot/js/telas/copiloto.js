// Conversa com o copiloto. Ele lê a granja e propõe; quem grava é sempre a pessoa, no botão.
import { abrirFluxo, ler } from "../api.js";
import { abrirFormularioDeChamado } from "../chamados.js";
import { el, trocar } from "../dom.js";
import { nomeDaCausa, URGENCIAS } from "../formatos.js";
import { icone } from "../icones.js";
import { organizar } from "../organizar-texto.js";
import { carregar } from "../partes.js";
import { aoMudarSessao, pedirLogin, quemEntrou } from "../sessao.js";
import { lerEventos } from "../sse.js";

export const titulo = () => "Copiloto";

const GUARDADA = "granja-ia.conversa";
const MENSAGENS_POR_PEDIDO = 20;
const LETRAS_POR_MENSAGEM = 4_000; // o copiloto também corta aqui; a API recusa o pedido inteiro acima de 8.000
const LETRAS_POR_PERGUNTA = 2000;

const FERRAMENTAS = {
  resumo_da_granja: () => "os números do dia",
  detalhe_do_galinheiro: (e) => `o dia a dia do ${e.galinheiro}`,
  diagnostico_do_galinheiro: (e) => `o diagnóstico do ${e.galinheiro}`,
  previsao_do_galinheiro: (e) => `a previsão do ${e.galinheiro}`,
  listar_alertas: () => "os alertas",
  chamados_resolvidos: () => "o que já resolveu antes",
  comparar_galinheiros: (e) => `a comparação de ${(e.galinheiros ?? []).join(", ")}`,
};
const nomeDaFerramenta = (nome, entrada) => FERRAMENTAS[nome]?.(entrada ?? {}) ?? nome.replaceAll("_", " ");

function lerConversa() {
  try { return JSON.parse(sessionStorage.getItem(GUARDADA)) ?? []; } catch { return []; }
}
function guardarConversa(lista) {
  try { sessionStorage.setItem(GUARDADA, JSON.stringify(lista)); } catch { /* sem espaço: a conversa só não sobrevive ao recarregar */ }
}

export function abrir(raiz, { consulta, sinal }) {
  carregar(raiz, async () => {
    const [situacao, resumo] = await Promise.all([ler("/api/copiloto", sinal), ler("/api/granja", sinal)]);
    return { situacao, resumo };
  }, (dados) => montar(raiz, dados, consulta.get("pergunta") ?? "", sinal), sinal);
}

function montar(raiz, { situacao, resumo }, perguntaDaUrl, sinal) {
  const conversa = lerConversa();
  let parar = null;
  const lista = el("div", { class: "falas", role: "log", "aria-label": "Conversa" });
  const sugestoes = el("div", { class: "sugestoes" });
  const rodape = el("div", { class: "escrever" });

  trocar(raiz,
    el("header", { class: "abertura" }, el("h1", { tabindex: "-1" }, "Copiloto"),
      el("p", null, "Pergunte sobre a granja. Ele consulta os mesmos números desta tela e diz de onde tirou a resposta.")),
    avisoDoModo(situacao),
    situacao.ligado && el("div", { class: "conversa" }, lista, sugestoes, rodape));
  if (!situacao.ligado) return;

  const largarSessao = aoMudarSessao(() => { if (!parar) desenharRodape(rodape.querySelector("textarea")?.value ?? perguntaDaUrl); });
  sinal.addEventListener("abort", () => { parar?.abort(); largarSessao(); });

  for (const m of conversa) lista.append(criarFala(m, guardar).no);
  desenharSugestoes();
  desenharRodape(perguntaDaUrl);
  if (conversa.length) rolarAteOFim();

  function guardar() { guardarConversa(conversa); }

  function desenharSugestoes() {
    if (conversa.length) return trocar(sugestoes);
    const pior = [...resumo.galinheiros].sort((a, b) => b.risco - a.risco)[0]?.codigo ?? "B4";
    const perguntas = ["Quem precisa de atenção hoje?", `Por que o ${pior} está assim?`, `Como fica a produção do ${pior} nos próximos dias?`, "O que resolveu da última vez que faltou água?"];
    return trocar(sugestoes, el("h2", null, "Para começar"),
      el("ul", null, perguntas.map((p) => el("li", null, el("button", { type: "button", onclick: () => perguntar(p) }, p)))));
  }

  function desenharRodape(texto = "") {
    if (!quemEntrou()) {
      trocar(rodape, el("p", null, "Para conversar é preciso entrar: cada resposta usa um pouco do servidor."),
        el("button", { class: "botao", type: "button", onclick: () => pedirLogin("Entre para conversar com o copiloto.") }, "Entrar para perguntar"));
      return;
    }
    const campo = el("textarea", { rows: 1, "aria-label": "Sua pergunta", placeholder: "Escreva sua pergunta", maxlength: LETRAS_POR_PERGUNTA, value: texto });
    const crescer = () => { campo.style.height = "auto"; campo.style.height = `${Math.min(180, campo.scrollHeight + 2)}px`; };
    campo.addEventListener("input", crescer);
    campo.addEventListener("keydown", (e) => {
      if (e.key !== "Enter" || e.shiftKey || e.isComposing) return;
      e.preventDefault();
      campo.form.requestSubmit();
    });
    const enviar = (e) => { e.preventDefault(); if (campo.value.trim()) perguntar(campo.value.trim()); };
    trocar(rodape,
      el("form", { onsubmit: enviar }, campo, el("button", { class: "botao", type: "submit" }, icone("enviar"), "Perguntar")),
      conversa.length > 0 && el("button", { class: "ligacao", type: "button", onclick: comecarOutra }, "Começar outra conversa"));
    if (texto) { crescer(); campo.focus({ preventScroll: true }); }
  }

  function comecarOutra() {
    conversa.length = 0;
    guardar();
    trocar(lista);
    desenharSugestoes();
    desenharRodape();
  }

  async function perguntar(texto) {
    if (parar || !(await pedirLogin("Entre para conversar com o copiloto."))) return;
    const pergunta = { papel: "pessoa", texto: texto.slice(0, LETRAS_POR_PERGUNTA) };
    const resposta = { papel: "copiloto", texto: "", consultas: [], propostas: [], erro: null };
    const corpo = { mensagens: paraEnviar([...conversa, pergunta]) };
    conversa.push(pergunta, resposta);
    const fala = criarFala(resposta, guardar);
    trocar(sugestoes);
    lista.append(criarFala(pergunta, guardar).no, fala.no);
    lista.setAttribute("aria-busy", "true");
    parar = new AbortController();
    trocar(rodape, el("p", { role: "status" }, "Consultando a granja…"),
      el("button", { class: "botao discreto", type: "button", onclick: () => parar?.abort() }, icone("pausar"), "Parar"));
    rolarAteOFim();
    try {
      for await (const { nome, dados } of lerEventos(await abrirFluxo("/api/copiloto", corpo, parar.signal))) {
        const noFim = estaNoFim();
        receber(resposta, nome, dados);
        fala.atualizar();
        if (noFim) rolarAteOFim();
      }
      if (!resposta.texto && !resposta.erro && !resposta.propostas.length) resposta.erro = "O copiloto não respondeu. Tente de novo.";
    } catch (erro) {
      resposta.erro = erro.name === "AbortError" ? "Resposta interrompida." : erro.message;
    }
    parar = null;
    guardar();
    if (sinal.aborted) return;
    fala.atualizar();
    lista.removeAttribute("aria-busy");
    desenharRodape();
    rodape.querySelector("textarea")?.focus({ preventScroll: true });
  }
}

function avisoDoModo({ ligado, modo, modelo }) {
  if (!ligado) {
    return el("div", { class: "vazio" }, el("p", { class: "vazio-titulo" }, "O copiloto está desligado"),
      el("p", null, "Quem cuida do servidor desligou esta parte. O resto do painel funciona igual."));
  }
  const [titulo, texto] = modo === "local"
    ? ["Modo local. ", "Sem chave de API, ele reconhece algumas perguntas e responde com frases prontas. Os números são os mesmos do painel."]
    : [`Respondendo com ${modelo ?? "o Claude"}. `, "Ele pode errar: confira os números antes de mexer no galinheiro."];
  return el("aside", { class: "modo" }, icone("copiloto"), el("p", null, el("b", null, titulo), texto));
}

/** Só o que tem texto: uma resposta que falhou viraria assunto da próxima pergunta. */
function paraEnviar(conversa) {
  return conversa.filter((m) => m.texto).map(({ papel, texto }) => ({ papel, texto: texto.slice(0, LETRAS_POR_MENSAGEM) })).slice(-MENSAGENS_POR_PEDIDO);
}

function receber(resposta, nome, dados) {
  if (nome === "texto") resposta.texto += dados.t;
  // Uma pergunta sobre dois galinheiros pode render dois chamados.
  else if (nome === "proposta") resposta.propostas.push({ ...dados, situacao: "nova" });
  else if (nome === "erro") resposta.erro = dados.mensagem;
  // A proposta tem o próprio cartão; mostrar também "consultou propor chamado" só confunde.
  else if (nome === "ferramenta" && dados.nome !== "propor_chamado") {
    resposta.consultas.push({ chave: dados.nome, nome: nomeDaFerramenta(dados.nome, dados.entrada), resumo: null });
  } else if (nome === "resultado") {
    const consulta = resposta.consultas.find((c) => c.chave === dados.nome && c.resumo === null);
    if (consulta) consulta.resumo = dados.resumo;
  }
}

function criarFala(m, guardar) {
  const no = el("article", { class: `fala ${m.papel}` });
  function atualizar() {
    trocar(no,
      el("h2", { class: "so-leitor" }, m.papel === "pessoa" ? "Você" : "Copiloto"),
      m.consultas?.length > 0 && el("ul", { class: "consultas" }, m.consultas.map((c) =>
        el("li", null, icone("ferramenta"), el("span", null, `Consultou ${c.nome}`, c.resumo && el("small", null, c.resumo))))),
      m.papel === "pessoa" ? el("p", { class: "texto-livre" }, m.texto) : organizar(m.texto).map(desenharBloco),
      m.propostas?.map((p) => cartaoDaProposta(p, (situacao) => { p.situacao = situacao; guardar(); atualizar(); })),
      m.erro && el("p", { class: "fala-erro" }, icone("alerta"), m.erro));
  }
  atualizar();
  return { no, atualizar };
}

const comNegrito = (linha) => linha.map((p) => (p.forte ? el("b", null, p.texto) : p.texto));

function desenharBloco({ tipo, linhas }) {
  if (tipo === "lista") return el("ul", null, linhas.map((l) => el("li", null, comNegrito(l))));
  return el("p", null, linhas.map((l, i) => [i > 0 && el("br"), comNegrito(l)]));
}

function cartaoDaProposta(p, decidir) {
  const botoes = () => el("div", { class: "botoes" },
    el("button", { class: "botao", type: "button", onclick: () => abrirFormularioDeChamado({ inicial: p, aoSalvar: () => decidir("aberta") }) }, "Conferir e abrir"),
    el("button", { class: "botao discreto", type: "button", onclick: () => decidir("recusada") }, "Não precisa"));
  const decidida = () => el("p", { class: "solucao" }, icone(p.situacao === "aberta" ? "certo" : "fechar"), p.situacao === "aberta" ? "Chamado aberto." : "Você dispensou esta proposta.");
  return el("section", { class: "proposta" },
    el("h3", null, "Proposta de chamado"),
    el("p", { class: "proposta-titulo" }, el("b", { class: "placa" }, p.galinheiro), el("b", null, p.titulo)),
    el("p", { class: "miudo" }, `${p.causa ? `${nomeDaCausa(p.causa)}. ` : ""}${URGENCIAS[p.urgencia] ?? "Sem urgência definida"}.`),
    p.texto && el("p", { class: "texto-livre" }, p.texto),
    p.situacao === "nova" ? botoes() : decidida());
}

const estaNoFim = () => document.documentElement.scrollHeight - innerHeight - scrollY < 140;
const rolarAteOFim = () => requestAnimationFrame(() => scrollTo({ top: document.documentElement.scrollHeight }));
