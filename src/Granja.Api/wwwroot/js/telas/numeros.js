// O resultado do experimento, sem enfeite: rede contra as regras de hoje, inclusive onde ela perde.
import { el, trocar } from "../dom.js";
import { chance, dataCompleta, nomeDaCausa, numero, plural, porcento, umaChanceEm } from "../formatos.js";
import { icone } from "../icones.js";
import { carregar, lerModelo } from "../partes.js";
import { achados, emGranjasDiferentes, emUmaFrase } from "../resultados.js";

export const titulo = () => "A IA em números";

const CONJUNTOS = {
  teste: { nome: "Granjas parecidas com as do treino", curto: "Granjas parecidas", explica: "Granjas que a rede nunca viu, sorteadas do mesmo jeito que as do treino." },
  teste_alterado: { nome: "Granjas diferentes das do treino", curto: "Granjas diferentes", explica: "Outro clima, outro ritmo de problema e mais dias esquecidos. Mostra se a rede aprendeu ou só decorou." },
};
// O terceiro é a mesma rede avisando por menos. O painel não usa: entra só como detalhe da comparação.
const SENSIVEL = "rede, limiar baixo";
const SISTEMAS = { rede: "Rede neural", regras: "Regras de hoje", [SENSIVEL]: "Rede avisando por menos" };
const CURTOS = { rede: "Rede", regras: "Regras", persistencia: "Igual", guia: "Guia" };
const MEDIDAS = [
  { campo: "recall", nome: "Problemas percebidos", ajuda: "De todos os problemas que aconteceram, quantos geraram alarme. Mais é melhor.", escreve: (v) => porcento(v * 100, 0), teto: 1, ic: "recallIc" },
  { campo: "episodiosFalsosPor100Dias", nome: "Alarmes falsos", ajuda: "A cada 100 dias sem problema em um galinheiro. Menos é melhor.", escreve: (v) => numero(v, 1) },
  { campo: "atrasoMediano", nome: "Dias até perceber", ajuda: "Metade dos problemas foi percebida em até tantos dias. Menos é melhor.", escreve: (v) => numero(v, v % 1 ? 1 : 0) },
  { campo: "causaCerta", nome: "Causa certa", ajuda: "Entre os problemas percebidos, quantas vezes a causa apontada era a de verdade. Mais é melhor.", escreve: (v) => porcento(v * 100, 0), teto: 1 },
];

export function abrir(raiz, { consulta, sinal }) {
  carregar(raiz, lerModelo, (modelo) => desenhar(raiz, modelo, consulta.get("conjunto")), sinal);
}

function desenhar(raiz, modelo, pedido) {
  const m = { deteccao: [], porCausa: [], previsao: [], confusao: null, ...modelo.metricas };
  const medido = m.deteccao?.length > 0;
  trocar(raiz,
    el("header", { class: "abertura" }, el("h1", { tabindex: "-1" }, "A IA em números"), medido ? el("p", { class: "chamada" }, destaque(m.deteccao)) : el("p", null, "Aqui aparece a comparação entre a rede neural e as regras de aviso do Granja em dia.")),
    el("aside", { class: "simulado" }, icone("alerta"), el("p", null, el("b", null, "Os dados são simulados. "), "Tudo aqui vale para uma granja inventada no computador. Em granja de verdade ela ainda não foi testada.")),
    medido ? [comparacao(m.deteccao), ondePerde(m), porCausa(m.porCausa ?? [], pedido), previsao(m.previsao ?? []), confusao(m.confusao)] : provisorio(),
    comoFoiMedido(modelo));
}

function provisorio() {
  return el("div", { class: "vazio" }, el("p", { class: "vazio-titulo" }, "Ainda não há medição"), el("p", null, "O modelo que está rodando é provisório. Depois do treino completo, os resultados dos dois testes aparecem aqui."));
}

const doSistema = (lista, conjunto, sistema, causa) => lista.find((x) => x.conjunto === conjunto && x.sistema === sistema && (causa === undefined || x.causa === causa));
const conjuntosDe = (lista) => Object.keys(CONJUNTOS).filter((c) => lista.some((x) => x.conjunto === c));

function destaque(deteccao) {
  const conjunto = conjuntosDe(deteccao)[0];
  return emUmaFrase(doSistema(deteccao, conjunto, "rede"), doSistema(deteccao, conjunto, "regras"))
    + emGranjasDiferentes(doSistema(deteccao, "teste_alterado", "rede"), doSistema(deteccao, "teste_alterado", "regras"));
}

const legenda = (sistemas) => el("ul", { class: "legenda" }, sistemas.map((s) => el("li", null, el("i", { class: `chave sistema-${s}` }), SISTEMAS[s])));

function comparacao(deteccao) {
  const conjuntos = conjuntosDe(deteccao);
  return el("section", { class: "comparacao" }, el("h2", null, "A rede contra as regras de hoje"), legenda(["rede", "regras"]),
    el("div", { class: "comparacao-grade", "data-colunas": conjuntos.length }, conjuntos.map((c) => el("div", { class: "conjunto" }, el("h3", null, CONJUNTOS[c].nome), el("p", { class: "miudo" }, CONJUNTOS[c].explica), MEDIDAS.map((medida) => umaMedida(medida, deteccao, c)), acaso(deteccao, c)))),
    avisandoPorMenos(deteccao, conjuntos));
}

function avisandoPorMenos(deteccao, conjuntos) {
  if (!deteccao.some((x) => x.sistema === SENSIVEL)) return null;
  const linhas = conjuntos.flatMap((c) => Object.keys(SISTEMAS).map((s) => doSistema(deteccao, c, s)).filter(Boolean));
  return el("details", { class: "tabela-gemea" }, el("summary", null, "E se a rede avisasse por menos?"),
    el("p", null, "Dá para baixar o ponto de aviso até a rede dar tantos alarmes falsos quanto as regras. O painel não faz isso: alarme falso todo dia faz a pessoa parar de olhar."),
    el("div", { class: "rolavel", tabindex: "0", role: "region", "aria-label": "Os três jeitos de avisar" }, el("table", null,
      el("thead", null, el("tr", null, ["Teste", "Quem avisa", ...MEDIDAS.map((m) => m.nome)].map((t) => el("th", { scope: "col" }, t)))),
      el("tbody", null, linhas.map((x) => el("tr", null, el("td", null, CONJUNTOS[x.conjunto].curto), el("th", { scope: "row" }, SISTEMAS[x.sistema]), MEDIDAS.map((m) => el("td", null, x[m.campo] == null ? "sem dado" : m.escreve(x[m.campo])))))))));
}

function umaMedida(medida, deteccao, conjunto) {
  // O teto é o mesmo nos dois testes: a mesma barra quer dizer a mesma coisa nos dois lados.
  const teto = medida.teto ?? Math.max(...deteccao.map((x) => x[medida.campo] ?? 0), 0.1) * 1.15;
  return el("div", { class: "medida" }, el("h4", null, medida.nome), el("p", { class: "miudo" }, medida.ajuda),
    ["rede", "regras"].map((s) => barraDe(doSistema(deteccao, conjunto, s), s, medida, teto)));
}

function barraDe(linha, sistema, medida, teto) {
  const v = linha?.[medida.campo], ic = medida.ic && linha?.[medida.ic];
  const nota = ic ? `Pode ser de ${medida.escreve(ic[0])} a ${medida.escreve(ic[1])}` : null;
  return el("div", { class: `barra-sistema sistema-${sistema}`, title: nota },
    el("span", null, CURTOS[sistema]),
    el("span", { class: "trilho", "aria-hidden": "true", "--valor": `${((v ?? 0) / teto) * 100}%`, "--de": ic ? `${(ic[0] / teto) * 100}%` : null, "--ate": ic ? `${(ic[1] / teto) * 100}%` : null }, el("i"), ic && el("u")),
    el("b", null, v == null ? "sem dado" : medida.escreve(v)), nota && el("span", { class: "so-leitor" }, ` ${nota}`));
}

function acaso(deteccao, conjunto) {
  const a = doSistema(deteccao, conjunto, "rede")?.recallIc, b = doSistema(deteccao, conjunto, "regras")?.recallIc;
  if (!a || !b) return null;
  const encostam = a[0] <= b[1] && b[0] <= a[1];
  return el("p", { class: "miudo" }, "O risco fino em cima da barra é a margem de erro (95%). ", encostam ? "Aqui as margens se encostam: a diferença nos problemas percebidos pode ser sorte." : "Aqui as margens não se encostam: a diferença nos problemas percebidos dificilmente é sorte.");
}

function ondePerde(m) {
  const perdas = achados(m);
  return el("section", { class: "perdas" }, el("h2", null, "Onde a rede perde"),
    perdas.length ? el("ul", null, perdas.map((p) => el("li", null, el("b", null, `${p.oQue}, em ${CONJUNTOS[p.conjunto].curto.toLowerCase()}: `), p.texto))) : el("p", null, "Nesta medição, ela não ficou atrás das regras em nenhum item. Isso vale para a granja simulada."));
}

function porCausa(lista, pedido) {
  const conjuntos = conjuntosDe(lista);
  if (!conjuntos.length) return null;
  const conjunto = conjuntos.includes(pedido) ? pedido : conjuntos[0];
  const causas = [...new Set(lista.filter((x) => x.conjunto === conjunto).map((x) => x.causa))];
  const dias = (x) => (x?.atrasoMediano == null ? "não percebeu" : x.atrasoMediano === 0 ? "no mesmo dia" : plural(x.atrasoMediano, "dia", "dias"));
  return el("section", { class: "por-causa" }, el("h2", null, "Problema por problema"),
    el("nav", { class: "periodos", "aria-label": "Qual teste mostrar" }, conjuntos.map((c) => el("a", { href: `#/numeros?conjunto=${c}`, "aria-current": c === conjunto ? "true" : null }, CONJUNTOS[c].curto))),
    legenda(["rede", "regras"]),
    el("div", { class: "rolavel" }, el("table", { class: "pontos" },
      el("caption", { class: "so-leitor" }, `Problemas percebidos por causa. ${CONJUNTOS[conjunto].nome}.`),
      el("thead", null, el("tr", null, ["Causa", "Percebidos", "Rede", "Regras", "Dias da rede", "Dias das regras"].map((t, i) => el("th", { scope: "col", class: i === 1 ? "coluna-grafico" : null }, i === 1 ? escalaDosPontos() : t)))),
      el("tbody", null, causas.map((causa) => {
        const rede = doSistema(lista, conjunto, "rede", causa), regras = doSistema(lista, conjunto, "regras", causa);
        return el("tr", null, el("th", { scope: "row" }, icone(causa), nomeDaCausa(causa)), el("td", { class: "coluna-grafico" }, pontos(rede?.recall, regras?.recall)),
          el("td", null, porcento(rede?.recall * 100, 0)), el("td", null, porcento(regras?.recall * 100, 0)), el("td", null, dias(rede)), el("td", null, dias(regras)));
      })))));
}

const NA_REGUA = (v) => `${v * 100}%`;
const escalaDosPontos = () => el("span", { class: "regua" }, el("span", { class: "so-leitor" }, "Percebidos"), [0, 0.5, 1].map((v) => el("i", { "--x": NA_REGUA(v), "aria-hidden": "true" }, NA_REGUA(v))));

/** A distância entre as duas marcas é a diferença entre a rede e as regras. */
function pontos(rede, regras) {
  const tem = [rede, regras].filter((v) => v != null);
  return el("span", { class: "ponto-a-ponto", "aria-hidden": "true" },
    tem.length === 2 && el("i", { class: "ligadura", "--de": NA_REGUA(Math.min(...tem)), "--ate": NA_REGUA(Math.max(...tem)) }),
    // Formas diferentes, para dar para separar sem depender da cor.
    regras != null && el("i", { class: "ponto sistema-regras", "--x": NA_REGUA(regras) }), rede != null && el("i", { class: "ponto sistema-rede", "--x": NA_REGUA(rede) }));
}

function previsao(lista) {
  const conjuntos = conjuntosDe(lista);
  if (!conjuntos.length) return null;
  const teto = Math.max(...lista.map((x) => x.mae ?? 0), 0.1) * 1.15;
  const medida = { campo: "mae", escreve: (v) => numero(v, 1) };
  return el("section", { class: "comparacao" }, el("h2", null, "A previsão de 7 dias"), el("p", null, "Quantos pontos de produção a previsão erra, em média. Menos é melhor."), el("p", { class: "miudo" }, "“Igual” é supor que nada muda. “Guia” é seguir a curva da linhagem."),
    el("div", { class: "comparacao-grade", "data-colunas": conjuntos.length }, conjuntos.map((c) => {
      const cobertura = doSistema(lista, c, "rede")?.cobertura80;
      return el("div", { class: "conjunto" }, el("h3", null, CONJUNTOS[c].nome), el("div", { class: "medida" }, ["rede", "persistencia", "guia"].filter((s) => doSistema(lista, c, s)).map((s) => barraDe(doSistema(lista, c, s), s, medida, teto))),
        cobertura != null && el("p", { class: "miudo" }, `O valor de verdade caiu dentro da faixa prevista em ${porcento(cobertura * 100, 0)} das vezes. O certo seria 80%.`));
    })));
}

function confusao(c) {
  if (!c?.matriz?.length || !c.classes?.length) return null;
  return el("section", { class: "confusao" }, el("h2", null, "Quando ela percebe, o que ela acha que é"),
    el("p", null, "Cada linha é o que aconteceu de verdade; cada coluna, o que a rede disse. A diagonal são os acertos."),
    el("div", { class: "rolavel", tabindex: "0", role: "region", "aria-label": "Tabela de acertos por causa" }, el("table", { class: "calor" },
      el("thead", null, el("tr", null, el("th", { scope: "col" }, "Era"), c.classes.map((x) => el("th", { scope: "col" }, nomeDaCausa(x))))),
      el("tbody", null, c.matriz.map((linha, i) => {
        const total = linha.reduce((a, b) => a + b, 0);
        return el("tr", null, el("th", { scope: "row" }, nomeDaCausa(c.classes[i])), linha.map((n, j) => {
          const parte = total ? n / total : 0;
          return el("td", { class: i === j ? "diagonal" : null, "--parte": `${Math.round(parte * 100)}%`, title: `${numero(n)} de ${numero(total)}` }, n ? porcento(parte * 100, 0) : "");
        }));
      })))));
}

function comoFoiMedido(modelo) {
  const item = (nome, valor) => el("div", null, el("dt", null, nome), el("dd", null, valor));
  return el("section", { class: "metodo" }, el("h2", null, "Como foi medido"),
    el("ul", null,
      el("li", null, "As regras são o código do Granja em dia, o sistema que veio antes deste, sem mudar nada. Não é uma imitação feita para perder."),
      el("li", null, "Quase todo alarme falso das regras vem de dois avisos: o de calor e o de produção abaixo do guia. Eles dependem de números escolhidos no simulador. Sem os dois, a vantagem da rede nos alarmes falsos quase some, e o que sobra é ela achar mais problemas."),
      el("li", null, "O ponto em que a rede avisa foi escolhido em granjas separadas das do teste: é o mais alto em que ela ainda acha tantos problemas quanto as regras. Depois disso não mudou."),
      el("li", null, `Ela avisa já em ${chance(modelo.limiar)}, ou ${umaChanceEm(modelo.limiar)}, porque ir olhar à toa custa uma caminhada. Esperar a certeza custa ovos e aves.`),
      el("li", null, "Os testes foram usados uma vez só, no fim."),
      el("li", null, "A margem de erro sorteia granjas inteiras, porque dias da mesma granja são parecidos demais para contar como provas separadas.")),
    el("dl", { class: "ficha curta" }, item("Versão", modelo.versao === "provisorio" ? "Provisória" : modelo.versao), item("Treinada em", dataCompleta(modelo.treinadoEm)), item("O que ela olha", `${modelo.dias} dias de ${modelo.canais?.length ?? 10} medidas`), item("Avisa a partir de", chance(modelo.limiar))));
}
