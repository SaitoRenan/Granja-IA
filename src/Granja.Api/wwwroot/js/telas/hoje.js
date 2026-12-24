// A tela de abertura: a granja inteira em um olhar.
import { ler } from "../api.js";
import { el, trocar } from "../dom.js";
import { chance, comSinal, dataPorExtenso, haQuanto, listaEmFrase, nivelDoGalinheiro, nomeDaCausa, numero, plural, porcento } from "../formatos.js";
import { icone } from "../icones.js";
import { criarMapa, legendaDoMapa } from "../mapa.js";
import { carregar, lerModelo, vazio } from "../partes.js";
import { diaConhecido, ouvir } from "../tempo-real.js";

export const titulo = () => "Hoje na granja";

export function abrir(raiz, { sinal }) {
  const mapa = criarMapa();
  const buscarDeNovo = carregar(raiz, async () => {
    const [resumo, alertas, modelo] = await Promise.all([ler("/api/granja", sinal), ler("/api/alertas?abertos=true", sinal), lerModelo()]);
    diaConhecido(resumo.dia);
    return { resumo, alertas, limiar: modelo.limiar };
  }, (dados) => desenhar(raiz, mapa, dados), sinal);
  ouvir("dia", buscarDeNovo, sinal);
  ouvir("alerta", buscarDeNovo, sinal);
}

function desenhar(raiz, mapa, { resumo, alertas, limiar }) {
  mapa.atualizar(resumo.galinheiros, limiar);
  trocar(raiz,
    el("header", { class: "abertura" }, el("h1", { tabindex: "-1" }, manchete(resumo, limiar)), el("p", { class: "data" }, dataPorExtenso(resumo.dia))),
    el("div", { class: "hoje" },
      el("section", { class: "hoje-mapa", "aria-label": "Mapa" }, mapa.no, legendaDoMapa(limiar)),
      el("section", { class: "hoje-alertas" }, el("h2", null, "Alertas abertos"), listaDeAlertas(alertas, resumo.dia)),
      el("section", { class: "hoje-numeros" }, el("h2", null, "Os números do dia"), numerosDoDia(resumo)),
      convite()));
}

function manchete({ galinheiros }, limiar) {
  const ruins = galinheiros.filter((g) => nivelDoGalinheiro(g, limiar) === 2).sort((a, b) => b.risco - a.risco).map((g) => g.codigo);
  if (!galinheiros.length) return "Ainda não há galinheiros";
  if (!ruins.length) return "Nenhum galinheiro precisa de atenção";
  if (ruins.length > 4) return `${ruins.length} galinheiros precisam de atenção`;
  return `${listaEmFrase(ruins)} ${ruins.length === 1 ? "precisa" : "precisam"} de atenção`;
}

// Em dia de calor todos os galinheiros podem avisar juntos. O mapa já mostra todos; a lista fica com os mais urgentes.
const ALERTAS_NA_LISTA = 6;

function listaDeAlertas(alertas, hoje) {
  if (!alertas.length) return vazio("Nenhum alerta aberto", "Quando a chance de problema de um galinheiro passar do limite, ele aparece aqui.");
  const urgentes = alertas.toSorted((a, b) => b.risco - a.risco).slice(0, ALERTAS_NA_LISTA);
  return [el("ul", { class: "lista-alertas" }, urgentes.map((a) => el("li", null,
    el("a", { href: `#/galinheiro/${encodeURIComponent(a.galinheiro)}` },
      el("b", { class: "placa" }, a.galinheiro),
      el("span", { class: "alerta-causa" }, icone(a.causa), `Suspeita: ${nomeDaCausa(a.causa).toLowerCase()}`),
      el("span", { class: "miudo" }, `Risco de ${chance(a.risco)}. Aberto ${haQuanto(a.abertoEm, hoje)}.`))))),
    alertas.length > urgentes.length && el("a", { class: "ver-todos", href: "#/alertas" }, `Ver os ${alertas.length} alertas`)];
}

function numerosDoDia(r) {
  const diferenca = r.producao != null && r.producaoSemanaAnterior != null ? r.producao - r.producaoSemanaAnterior : null;
  const faltam = r.galinheirosTotal - r.galinheirosComRegistro;
  const linha = (nome, valor, nota) => el("div", null, el("dt", null, nome), el("dd", null, el("b", null, valor), nota && el("span", { class: "miudo" }, nota)));
  return el("dl", { class: "ficha" },
    linha("Ovos", numero(r.ovos), `${numero(r.caixas)} caixas de 360`),
    linha("Produção", porcento(r.producao), diferenca != null && `${comSinal(diferenca)} ponto${Math.abs(diferenca) >= 2 ? "s" : ""} sobre os 7 dias antes`),
    linha("Aves", numero(r.aves), plural(r.mortas, "morte no dia", "mortes no dia")),
    linha("Ração", `${numero(r.racaoKg)} kg`, r.aves > 0 && `${numero((r.racaoKg * 1000) / r.aves)} g por ave`),
    linha("Lançamentos", `${r.galinheirosComRegistro} de ${r.galinheirosTotal}`, faltam > 0 ? `${plural(faltam, "galinheiro falta", "galinheiros faltam")} anotar` : "Todos anotados"));
}

function convite() {
  return el("section", { class: "convite" },
    el("h2", null, "Quer ver a rede neural trabalhando?"),
    el("p", null, "Entupa a água de um galinheiro, passe os dias e veja em quanto tempo ela percebe, e se acerta a causa."),
    el("a", { class: "botao", href: "#/desafio" }, "Desafiar a IA"));
}
