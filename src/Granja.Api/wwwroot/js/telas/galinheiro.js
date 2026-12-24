// Um galinheiro de perto: o que a rede acha, o que conferir, e os números que levaram a isso.
import { codigoNaUrl, ler } from "../api.js";
import { el, trocar } from "../dom.js";
import { chance, fraseDaCausa, LINHAGENS, nivelDoGalinheiro, nomeDaCausa, numero, plural, porcento } from "../formatos.js";
import { icone } from "../icones.js";
import { criarLinhaDoTempo, tabelaDosDias } from "../linha-do-tempo.js";
import { abrirFormularioDeChamado, itemDeChamado } from "../chamados.js";
import { carregar, lerModelo, medidor, selo, semAtropelar, vazio } from "../partes.js";
import { ouvir } from "../tempo-real.js";

export const titulo = ({ codigo }) => `Galinheiro ${codigo}`;
const PERIODOS = [30, 60, 90, 180];

export function abrir(raiz, { codigo, consulta, sinal }) {
  const linhaDoTempo = criarLinhaDoTempo();
  sinal.addEventListener("abort", linhaDoTempo.fechar);
  const dias = PERIODOS.includes(Number(consulta.get("dias"))) ? Number(consulta.get("dias")) : 60;
  const u = codigoNaUrl(codigo);

  const buscarDeNovo = carregar(raiz, async () => {
    const [detalhe, diagnostico, previsao, alertas, chamados, resumo, modelo] = await Promise.all([
      ler(`/api/galinheiros/${u}?dias=${dias}`, sinal), ler(`/api/galinheiros/${u}/diagnostico`, sinal), ler(`/api/galinheiros/${u}/previsao`, sinal),
      ler("/api/alertas?abertos=false", sinal), ler("/api/chamados?abertos=false", sinal), ler("/api/granja", sinal), lerModelo(),
    ]);
    const daqui = (lista) => lista.filter((x) => x.galinheiro === codigo);
    return { detalhe, diagnostico, previsao, alertas: daqui(alertas), chamados: daqui(chamados), resumo, modelo };
  }, (dados) => desenhar({ raiz, codigo, dias, linhaDoTempo, buscarDeNovo: () => buscarDeNovo(), ...dados }), sinal);
  ouvir("dia", semAtropelar(raiz, buscarDeNovo), sinal);
}

function desenhar(t) {
  const { raiz, codigo, detalhe, diagnostico, linhaDoTempo, modelo: { limiar } } = t;
  const g = detalhe.atual, nivel = nivelDoGalinheiro(g, limiar);
  trocar(raiz,
    el("header", { class: "abertura" },
      el("div", { class: "abertura-linha" }, el("h1", { tabindex: "-1" }, `Galinheiro ${codigo}`), diagnostico ? selo(nivel) : selo(nivel, "Lote novo"), vizinhos(t)),
      el("p", null, `${numero(g.avesVivas)} aves de ${LINHAGENS[g.linhagem] ?? g.linhagem}, com ${g.semana} semanas. Produção de 3 dias em ${porcento(g.producao3d)}${g.esperado != null ? `; o guia espera ${porcento(g.esperado)}` : ""}.`)),
    el("div", { class: "galinheiro" },
      el("section", { class: "diagnostico" }, diagnostico ? painelDoDiagnostico(t, nivel) : semDiagnostico(t)),
      el("section", { class: "historia" }, cabecalhoDaHistoria(t), detalhe.dias.length ? [linhaDoTempo.no, legenda(t), tabelaDosDias(detalhe.dias)] : vazio("Nenhum dia lançado", "Os gráficos aparecem depois do primeiro lançamento.")),
      !diagnostico || estaCalmo(diagnostico) ? null : el("section", { class: "porque" }, oQuePesou(diagnostico)),
      el("section", { class: "chamados-daqui" }, chamadosDaqui(t))));
  if (detalhe.dias.length) {
    linhaDoTempo.atualizar({
      dias: detalhe.dias, previsao: t.previsao, linhagem: g.linhagem, semana: g.semana, limiar,
      marcos: [...t.alertas.map((a) => ({ dia: a.abertoEm, tipo: "alerta", texto: "Alerta aberto" })), ...t.chamados.map((c) => ({ dia: c.abertoEm, tipo: "chamado", texto: `Chamado: ${c.titulo}` }))],
    });
  }
}

function vizinhos({ codigo, resumo }) {
  const codigos = resumo.galinheiros.map((g) => g.codigo), i = codigos.indexOf(codigo);
  const ir = (outro, nome, rotulo) => el("a", { class: "so-icone", href: `#/galinheiro/${encodeURIComponent(outro)}`, "aria-label": `${rotulo}: ${outro}` }, icone(nome));
  return el("nav", { class: "vizinhos", "aria-label": "Outros galinheiros" },
    ir(codigos.at(i - 1), "antes", "Galinheiro anterior"), ir(codigos[(i + 1) % codigos.length], "depois", "Próximo galinheiro"));
}

/** Longe do limite não há o que explicar: listar causas de um risco de 2% só assusta. */
const estaCalmo = (d) => d.risco < d.limiar / 2;

function painelDoDiagnostico(t, nivel) {
  const { diagnostico: d, codigo } = t;
  // Abaixo do limiar a API responde "normal": ainda não há suspeita para mostrar.
  const suspeita = d.causaProvavel === "normal" ? null : d.causaProvavel;
  const calmo = estaCalmo(d);
  return [
    el("h2", null, "O que a rede acha"),
    el("div", { class: "veredito" },
      el("p", { class: "veredito-numero" }, el("b", null, chance(d.risco)), " de chance de problema"),
      medidor(d.risco, { limiar: d.limiar, nivel }),
      el("p", { class: "miudo" }, `O alerta abre a partir de ${chance(d.limiar)}.`)),
    suspeita && el("p", { class: "suspeita" }, icone(suspeita), el("span", null, "Causa mais provável: ", el("b", null, fraseDaCausa(suspeita)))),
    el("p", null, d.explicacao),
    !calmo && d.oQueConferir.length > 0 && [el("h3", null, "O que conferir"), el("ul", { class: "conferir" }, d.oQueConferir.map((x) => el("li", null, x)))],
    oQueFazer(t, { causa: suspeita, texto: calmo ? "" : d.oQueConferir.join(" ") }),
  ];
}

/** Com menos de 28 dias do lote a API não manda diagnóstico nem previsão (204). */
function semDiagnostico(t) {
  return [
    el("h2", null, "O que a rede acha"),
    el("p", null, el("b", null, "Ainda não dá para dizer.")),
    el("p", null, `As aves deste lote são novas aqui, e a rede só opina depois de ${t.modelo.dias} dias de números. Até lá, compare a produção com a faixa do guia no gráfico.`),
    oQueFazer(t, {}),
  ];
}

function oQueFazer({ codigo, buscarDeNovo }, inicial) {
  return el("div", { class: "botoes" },
    el("button", { class: "botao", type: "button", onclick: () => abrirFormularioDeChamado({ inicial: { galinheiro: codigo, ...inicial }, aoSalvar: buscarDeNovo }) }, "Abrir chamado"),
    el("a", { class: "botao discreto", href: `#/copiloto?pergunta=${encodeURIComponent(`O que está acontecendo no ${codigo}?`)}` }, "Perguntar ao copiloto"));
}

function oQuePesou(d) {
  return [
    d.contribuicoes.length > 0 && [el("h2", null, "O que mais pesou"), el("p", { class: "miudo" }, "Quanto a chance cairia se aquela medida estivesse no normal do galinheiro."),
      barras(d.contribuicoes.map((c) => ({ nome: c.medida, valor: c.peso, texto: c.peso >= 0.005 ? plural(Math.round(c.peso * 100), "ponto", "pontos") : "nada", nota: c.observacao })))],
    el("h2", null, "Chance de cada causa"), barras(d.causas.map((c) => ({ nome: nomeDaCausa(c.causa), valor: c.probabilidade, icone: c.causa === "normal" ? "certo" : c.causa }))),
  ];
}

function barras(linhas) {
  return el("ul", { class: "barras" }, [...linhas].sort((a, b) => b.valor - a.valor).map((l) => el("li", null,
    el("span", { class: "barra-nome" }, l.icone && icone(l.icone), l.nome), el("span", { class: "barra-valor" }, l.texto ?? chance(l.valor)),
    el("span", { class: "barra", "--valor": `${Math.max(0, Math.min(1, l.valor)) * 100}%`, "aria-hidden": "true" }, el("i")),
    l.nota && el("span", { class: "miudo barra-nota" }, l.nota))));
}

function cabecalhoDaHistoria({ codigo, dias }) {
  return el("div", { class: "historia-topo" }, el("h2", null, "Dia a dia"),
    el("nav", { class: "periodos", "aria-label": "Período do gráfico" }, PERIODOS.map((n) => el("a", { href: `#/galinheiro/${encodeURIComponent(codigo)}?dias=${n}`, "aria-current": n === dias ? "true" : null }, `${n} dias`))));
}

function legenda({ alertas, chamados }) {
  const amostra = (classe, texto) => el("li", null, el("i", { class: `chave ${classe}` }), texto);
  return el("ul", { class: "legenda" },
    amostra("linha", "o que aconteceu"), amostra("guia", "faixa do guia da linhagem"), amostra("leque", "previsão de 7 dias: em 8 de cada 10 vezes cai aí dentro"),
    alertas.length > 0 && amostra("alerta", "alerta aberto"), chamados.length > 0 && amostra("chamado", "chamado aberto"));
}

function chamadosDaqui({ chamados, codigo, resumo, buscarDeNovo }) {
  return [el("h2", null, "Chamados deste galinheiro"),
    chamados.length ? el("ul", { class: "registros" }, chamados.map((c) => itemDeChamado(c, { hoje: resumo.dia, aoMudar: buscarDeNovo, comGalinheiro: false }))) : vazio("Nenhum chamado", `Quando alguém registrar um conserto no ${codigo}, ele fica guardado aqui.`)];
}
