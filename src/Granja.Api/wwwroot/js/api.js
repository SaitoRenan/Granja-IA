// Toda conversa com o servidor passa por aqui, para o erro chegar igual em todas as telas.

export class ErroDaApi extends Error {
  constructor(mensagem, { status = 0, semConexao = false } = {}) {
    super(mensagem);
    this.status = status;
    this.semConexao = semConexao;
  }
}

const aoSair = new Set();
/** Avisa quando o servidor diz que a pessoa não está mais logada. */
export const quandoPerderLogin = (acao) => aoSair.add(acao);

async function chamar(caminho, { metodo = "GET", corpo, sinal, aceita = "application/json" } = {}) {
  let resposta;
  try {
    resposta = await fetch(caminho, {
      method: metodo, signal: sinal, credentials: "same-origin",
      headers: { accept: aceita, ...(corpo === undefined ? {} : { "content-type": "application/json" }) },
      body: corpo === undefined ? undefined : JSON.stringify(corpo),
    });
  } catch (erro) {
    if (erro.name === "AbortError") throw erro;
    throw new ErroDaApi("O servidor não respondeu. Confira a internet e tente de novo.", { semConexao: true });
  }
  if (!resposta.ok) throw await lerErro(resposta);
  return resposta;
}

async function lerErro(resposta) {
  const { status } = resposta;
  if (status === 401) for (const acao of aoSair) acao();
  if (status === 429) {
    const segundos = Number(resposta.headers.get("retry-after"));
    return new ErroDaApi(segundos ? `Muitos pedidos seguidos. Espere ${segundos} segundos e tente de novo.` : "Muitos pedidos seguidos. Espere um pouco e tente de novo.", { status });
  }
  const problema = await resposta.json().catch(() => null);
  const dosCampos = problema?.errors && Object.values(problema.errors).flat()[0];
  const mensagem = dosCampos || problema?.detail || (status >= 500 ? "O servidor teve um problema. Tente de novo daqui a pouco." : problema?.title);
  return new ErroDaApi(mensagem || `O servidor não aceitou o pedido (código ${status}).`, { status });
}

export async function ler(caminho, sinal) {
  const resposta = await chamar(caminho, { sinal });
  return resposta.status === 204 ? null : resposta.json();
}

export async function mandar(caminho, corpo = {}, sinal) {
  const resposta = await chamar(caminho, { metodo: "POST", corpo, sinal });
  const texto = await resposta.text();
  return texto ? JSON.parse(texto) : null;
}

/** Devolve o corpo da resposta ainda chegando, para ler aos poucos. */
export async function abrirFluxo(caminho, corpo, sinal) {
  return (await chamar(caminho, { metodo: "POST", corpo, sinal, aceita: "text/event-stream" })).body;
}

export const codigoNaUrl = (codigo) => encodeURIComponent(codigo);
