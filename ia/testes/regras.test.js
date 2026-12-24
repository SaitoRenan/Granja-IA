// Prova que a tradução do CSV para a Granja em dia não muda nada: pega a granja de exemplo que já vem
// na própria logica.js, escreve como CSV, lê de volta e compara os avisos com os da granja original.

const test = require("node:test");
const assert = require("node:assert");
const { avisosDoGalinheiro, G } = require("../regras.js");

const HOJE = "2026-12-24", SEM_AVISO = [];

function comoCsv(S, local) {
  const lote = S.lotes.find((l) => l.local === local);
  return Object.entries(S.dias[local]).map(([dia, r]) => {
    const c = G.calcular(S, local, dia), texto = (v) => (v == null ? "" : String(v));
    return {
      mundo: "teste", granja: "g", galinheiro: local, dia, semana: String(c.semana), linhagem: lote.linhagem, aves_vivas: String(c.aves),
      ovos: texto(r.ovos), sujos: texto(r.sujos), mortas: texto(r.mortas), racao_kg: texto(r.racao), agua_l: texto(r.agua), tmax: texto(r.tmax), tmin: texto(r.tmin),
    };
  });
}

function compara(S, local) {
  const lidos = new Map(avisosDoGalinheiro(local, comoCsv(S, local)).map((l) => l.split(",")).map((l) => [l[3], l[4]]));
  let comAviso = 0;
  for (const dia of Object.keys(S.dias[local])) {
    const direto = G.avisos(S, local, dia).map((a) => a.tipo);
    assert.deepEqual(lidos.get(dia)?.split(" ") ?? SEM_AVISO, direto, `${local} ${dia}`);
    comAviso += direto.length > 0;
  }
  return comAviso;
}

test("os avisos lidos do CSV são os mesmos da granja de exemplo", () => {
  const S = G.exemplo(HOJE);
  const total = G.GALINHEIROS.reduce((n, g) => n + compara(S, g), 0);
  assert.ok(total > 10, `o exemplo precisa ter avisos para o teste valer (teve ${total})`);
});

test("com calor, falha de lançamento e aves retiradas continua igual", () => {
  const S = G.exemplo(HOJE), dias = Object.keys(S.dias.B1);
  S.dias.B1[dias[20]].tmax = 39;
  S.dias.B1[dias[25]].retiradas = 400;
  S.dias.B1[dias[30]].agua = null;
  S.dias.B1[dias[31]].agua = 100;
  assert.ok(compara(S, "B1") >= 2);
});

test("a causa vem do primeiro conselho da lista da Granja em dia", () => {
  const S = G.exemplo(HOJE), dias = Object.keys(S.dias.B1), dia = dias[40];
  S.dias.B1[dia].agua *= 0.5;
  const linha = avisosDoGalinheiro("B1", comoCsv(S, "B1")).map((l) => l.split(",")).find((l) => l[3] === dia);
  assert.match(linha[4], /aguaMenos/);
  assert.equal(linha[5], "agua");
});
