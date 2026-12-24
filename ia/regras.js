// A linha de base: roda as regras de verdade da Granja em dia em cima dos dados simulados.
// O arquivo referencia/logica.js é uma cópia sem mudança. Aqui só se monta o estado que ele espera.
//
// uso: node regras.js <dados.csv> <saida.csv> <mundo,mundo...> [processos]

const fs = require("node:fs");
const { Worker, isMainThread, parentPort, workerData } = require("node:worker_threads");
const G = require("./referencia/logica.js");

const MEDIDAS = { ovos: "ovos", sujos: "sujos", mortas: "mortas", racao: "racao_kg", agua: "agua_l", tmax: "tmax", tmin: "tmin" };

// A lista "o que conferir" da Granja em dia começa pelo mais provável. Serve de causa apontada pelas regras.
const CAUSA_DO_CONSELHO = [
  ["Água:", "agua"], ["Calor:", "calor"], ["Ração:", "racao"], ["Luz:", "luz"], ["Ácaro", "acaro"],
  ["Aves:", "doenca"], ["Avise a IDARON", "doenca"], ["Chame o veterinário", "doenca"],
];

function lerCsv(caminho, mundos) {
  const linhas = fs.readFileSync(caminho, "utf8").trimEnd().split(/\r?\n/), nomes = linhas.shift().split(",");
  const granjas = new Map();
  for (const linha of linhas) {
    const v = linha.split(","), l = Object.fromEntries(nomes.map((n, i) => [n, v[i]]));
    if (!mundos.includes(l.mundo)) continue;
    const chave = `${l.mundo},${l.granja}`;
    if (!granjas.has(chave)) granjas.set(chave, new Map());
    const casa = granjas.get(chave);
    if (!casa.has(l.galinheiro)) casa.set(l.galinheiro, []);
    casa.get(l.galinheiro).push(l);
  }
  return [...granjas];
}

const numero = (texto) => texto === "" || texto === undefined ? null : Number(texto);

function lancamento(linha) {
  const r = Object.fromEntries(Object.entries(MEDIDAS).map(([campo, coluna]) => [campo, numero(linha[coluna])]));
  return Object.values(r).every((v) => v === null) ? null : r;
}

// O CSV diz a idade em semanas; a Granja em dia guarda o nascimento. A data mais nova que serve para todos os dias é a certa.
const nascimento = (linhas) => linhas.map((l) => G.somaDias(l.dia, -7 * Number(l.semana))).reduce((a, b) => (a < b ? a : b));

// Um galinheiro pode trocar de lote no meio: a idade volta para trás.
function separarLotes(linhas) {
  const lotes = [];
  for (const l of linhas) {
    const atual = lotes.at(-1);
    if (atual && Number(l.semana) >= Number(atual.at(-1).semana)) atual.push(l); else lotes.push([l]);
  }
  return lotes;
}

function avisosDoGalinheiro(local, linhas) {
  linhas.sort((a, b) => (a.dia < b.dia ? -1 : 1));
  const S = { lotes: [], dias: { [local]: {} }, cfg: {}, trat: [] }, saida = [];

  for (const lote of separarLotes(linhas)) {
    S.lotes.push({
      local, inicio: lote[0].dia, fim: lote.at(-1).dia, nasc: nascimento(lote),
      aves: Number(lote[0].aves_vivas), linhagem: lote[0].linhagem.toLowerCase(),
    });
    lote.forEach((linha, i) => {
      const r = lancamento(linha), seguinte = lote[i + 1];
      if (r && seguinte) {
        // Aves que saíram sem morrer. Na Granja em dia elas ficam no campo "retiradas".
        const fora = Number(linha.aves_vivas) - (r.mortas || 0) - Number(seguinte.aves_vivas);
        if (fora) r.retiradas = fora;
      }
      // Um dia por vez: a regra é avaliada só com o que já tinha acontecido.
      S.dias[local][linha.dia] = r;
      const c = G.calcular(S, local, linha.dia);
      if (c.aves !== Number(linha.aves_vivas) || c.semana !== Number(linha.semana)) {
        throw new Error(`${linha.granja} ${local} ${linha.dia}: a conta deu ${c.aves} aves e ${c.semana} semanas, o CSV diz ${linha.aves_vivas} e ${linha.semana}`);
      }
      const avisos = G.avisos(S, local, linha.dia);
      if (!avisos.length) return;
      const conselho = G.conferir(S, local, linha.dia)[0] || "";
      const causa = CAUSA_DO_CONSELHO.find(([comeco]) => conselho.startsWith(comeco))?.[1] || "";
      saida.push([linha.mundo, linha.granja, local, linha.dia, avisos.map((a) => a.tipo).join(" "), causa].join(","));
    });
  }
  return saida;
}

function processar(granjas) {
  return granjas.flatMap(([, casa]) => [...casa].flatMap(([local, linhas]) => avisosDoGalinheiro(local, linhas)));
}

async function principal([entrada, saida, mundos, processos = "4"]) {
  const granjas = lerCsv(entrada, mundos.split(",")), n = Math.min(Number(processos), granjas.length);
  const partes = Array.from({ length: n }, (_, k) => granjas.filter((_, i) => i % n === k));
  const resultados = await Promise.all(partes.map((parte) => new Promise((certo, errado) => {
    const w = new Worker(__filename, { workerData: parte });
    w.on("message", certo).on("error", errado);
  })));
  fs.writeFileSync(saida, ["mundo,granja,galinheiro,dia,avisos,causa", ...resultados.flat()].join("\n") + "\n");
}

if (!isMainThread) parentPort.postMessage(processar(workerData));
else if (require.main === module) principal(process.argv.slice(2));
else module.exports = { avisosDoGalinheiro, CAUSA_DO_CONSELHO, G };
