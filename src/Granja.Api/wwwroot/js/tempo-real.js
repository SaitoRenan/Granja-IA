// Notícias da granja sem recarregar a página. O caminho normal é o SignalR; enquanto ele não
// conecta (rede ruim, servidor reiniciando), a página pergunta o resumo de minuto em minuto.
import { ler } from "./api.js";

const ESPERAS = [0, 2_000, 5_000, 10_000, 30_000];
const DE_MINUTO_EM_MINUTO = 60_000;

const noticias = new EventTarget();
let situacao = "ligando";
let ultimoDia = null;
let relogio = null;

/** Eventos: "dia" (ResumoGranja), "recomeco" (ResumoGranja, sempre antes do "dia"), "alerta" (AlertaVista) e "situacao" ("ao-vivo", "sem-vivo", "sem-conexao"). */
export function ouvir(nome, acao, sinal) {
  noticias.addEventListener(nome, (e) => acao(e.detail), { signal: sinal });
}
const avisar = (nome, detalhe) => noticias.dispatchEvent(new CustomEvent(nome, { detail: detalhe }));

function mudarSituacao(nova) {
  if (nova === situacao) return;
  situacao = nova;
  avisar("situacao", situacao);
  clearInterval(relogio);
  if (situacao !== "ao-vivo") relogio = setInterval(perguntar, DE_MINUTO_EM_MINUTO);
}

/**
 * Quem avançou o dia nesta página conta aqui, para a mesma notícia não chegar duas vezes.
 * Um dia mais velho do que o conhecido é notícia atrasada e não conta: recomeçar a granja tem aviso próprio.
 */
export function diaAvancou(resumo) {
  if (ultimoDia !== null && resumo.dia <= ultimoDia) return;
  ultimoDia = resumo.dia;
  avisar("dia", resumo);
}

/** Recomeçaram a granja: tudo o que a página sabia dela deixou de valer, mesmo que o dia seja o mesmo. */
export function granjaRecomecou(resumo) {
  ultimoDia = resumo.dia;
  avisar("recomeco", resumo);
  avisar("dia", resumo);
}
export const diaConhecido = (dia) => { ultimoDia ??= dia; };

/**
 * A primeira resposta de quem pergunta é só o ponto de partida: sem um dia para comparar, não há notícia.
 * Depois dela, se o dia voltou, é porque recomeçaram a granja enquanto esta página estava sem o aviso ao vivo.
 */
export function diaPerguntado(resumo) {
  if (ultimoDia === null) diaConhecido(resumo.dia);
  else if (resumo.dia < ultimoDia) granjaRecomecou(resumo);
  else diaAvancou(resumo);
}

async function perguntar() {
  if (document.hidden) return;
  const diaDaPergunta = ultimoDia;
  try {
    const resumo = await ler("/api/granja");
    if (situacao === "sem-conexao") mudarSituacao("sem-vivo");
    // Se um dia novo chegou por outro caminho enquanto esta resposta vinha, ela já está velha.
    if (ultimoDia === diaDaPergunta) diaPerguntado(resumo);
  } catch (erro) {
    if (erro.semConexao) mudarSituacao("sem-conexao");
  }
}

function carregarBiblioteca() {
  return new Promise((ok, falhou) => {
    const script = document.createElement("script");
    script.src = "bibliotecas/signalr/signalr.min.js";
    script.onload = () => ok(window.signalR);
    script.onerror = falhou;
    document.head.append(script);
  });
}

export async function ligarTempoReal() {
  addEventListener("offline", () => mudarSituacao("sem-conexao"));
  addEventListener("online", perguntar);
  document.addEventListener("visibilitychange", () => { if (situacao !== "ao-vivo") perguntar(); });

  const signalR = await carregarBiblioteca().catch(() => null);
  if (!signalR) return mudarSituacao("sem-vivo");

  const conexao = new signalR.HubConnectionBuilder()
    .withUrl("tempo-real")
    .withAutomaticReconnect({ nextRetryDelayInMilliseconds: ({ previousRetryCount }) => ESPERAS[previousRetryCount] ?? 30_000 })
    .configureLogging(signalR.LogLevel.None)
    .build();
  conexao.on("diaAvancou", diaAvancou);
  conexao.on("granjaRecomecou", granjaRecomecou);
  conexao.on("alertaNovo", (alerta) => avisar("alerta", alerta));
  conexao.onreconnecting(() => mudarSituacao(navigator.onLine ? "sem-vivo" : "sem-conexao"));
  // Enquanto a conexão estava fora, dias podem ter passado: pergunta uma vez ao voltar.
  conexao.onreconnected(() => { mudarSituacao("ao-vivo"); perguntar(); });

  // withAutomaticReconnect só cuida de conexão que já existiu. A primeira tentativa é por nossa conta.
  for (let tentativa = 1; ; tentativa++) {
    try {
      await conexao.start();
      return mudarSituacao("ao-vivo");
    } catch {
      mudarSituacao(navigator.onLine ? "sem-vivo" : "sem-conexao");
      await new Promise((ok) => setTimeout(ok, ESPERAS[tentativa] ?? 60_000));
    }
  }
}
