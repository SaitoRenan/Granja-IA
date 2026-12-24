import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { test } from "node:test";
import * as c from "../../src/Granja.Api/wwwroot/js/contas-grafico.js";

test("escala leva as pontas para as pontas e aguenta domínio de um valor só", () => {
  const y = c.escala([0, 100], [200, 0]);
  assert.equal(y(0), 200);
  assert.equal(y(25), 150);
  assert.equal(y(100), 0);
  assert.equal(c.escala([5, 5], [0, 10])(5), 0);
});

test("domínio ignora dia sem dado e respeita os limites", () => {
  assert.deepEqual(c.dominio([10, null, 20, undefined, NaN], { folga: 0.1 }), [9, 21]);
  assert.deepEqual(c.dominio([90, 99], { folga: 0.5, maximo: 100 }), [85.5, 100]);
  assert.deepEqual(c.dominio([3, 10], { folga: 0, incluirZero: true }), [0, 10]);
  assert.deepEqual(c.dominio([null, null]), [0, 1]);
  assert.deepEqual(c.dominio([94, 96], { folga: 0, largura: 10 }), [90, 100], "balanço pequeno não enche o quadro");
});

test("todos os valores iguais ainda dão um domínio com altura", () => {
  const [a, b] = c.dominio([0, 0, 0], { incluirZero: true });
  assert.ok(b > a);
});

test("marcas do eixo são números redondos dentro do domínio", () => {
  assert.deepEqual(c.marcas([0, 100], 4), [0, 50, 100]);
  assert.deepEqual(c.marcas([71, 99], 3), [80, 90]);
  assert.deepEqual(c.marcas([92, 98.5], 3), [92, 94, 96, 98], "com o passo 5 sobraria uma marca só");
  assert.deepEqual(c.marcas([0, 1], 4), [0, 0.5, 1]);
});

test("a linha quebra no dia que não foi lançado", () => {
  assert.equal(c.caminho([[0, 1], [1, 2], [2, null], [3, 4], [4, 5]]), "M0 1L1 2M3 4L4 5");
  assert.equal(c.caminho([null, [1, null]]), "");
});

test("a área fecha em volta e se divide onde falta dado", () => {
  assert.equal(c.faixa([[0, 1, 5], [1, 2, 6]]), "M0 1L1 2L1 6L0 5Z");
  assert.equal(c.faixa([[0, 1, 5], [1, 2, 6], [2, null, null], [3, 1, 2], [4, 1, 2]]).match(/M/g).length, 2);
  assert.equal(c.faixa([[0, 1, 5]]), "", "um dia só não faz área");
});

test("coluna de valor zero não tem altura nem ponta", () => {
  assert.equal(c.coluna(0, 50, 10, 50), "M0 50V50Q0 50 0 50H10Q10 50 10 50V50Z");
});

test("o eixo de datas sempre mostra o último dia e não encosta os textos", () => {
  const dias = c.diasDoEixo("2026-10-26", "2026-12-24", 300);
  assert.equal(dias.at(-1), 59);
  assert.ok(dias.length <= 300 / 52 + 1);
  assert.ok(dias.every((d) => d >= 0));
});

test("traço do galinheiro: em cima do guia quando está como devia, abaixo quando cai", () => {
  const forma = { largura: 100, altura: 40 };
  const bem = c.tracoDoGalinheiro([95, 95], 95, forma);
  assert.equal(bem.fim[1], bem.guia);
  const mal = c.tracoDoGalinheiro([95, 80], 95, forma);
  assert.ok(mal.fim[1] > mal.guia, "na tela, para baixo é número maior");
  const sumiu = c.tracoDoGalinheiro([95, 10], 95, forma);
  assert.ok(sumiu.fim[1] <= 38, "queda enorme não sai do desenho");
  assert.deepEqual(c.tracoDoGalinheiro([null, null], 95, forma), { linha: "", guia: null, fim: null });
});

test("sem guia, o traço usa a média do próprio galinheiro", () => {
  const t = c.tracoDoGalinheiro([50, 50], null, { largura: 100, altura: 40 });
  assert.equal(t.fim[1], t.guia);
});

test("a largura da faixa do guia é a mesma do CurvaDeProducao.cs", async () => {
  const cs = await readFile(new URL("../../src/Granja.Dominio/CurvaDeProducao.cs", import.meta.url), "utf8");
  for (const linhagem of ["vermelha", "branca"]) {
    const nome = linhagem[0].toUpperCase() + linhagem.slice(1);
    const trecho = cs.slice(cs.indexOf(`)[] ${nome} =`)).split("];")[0];
    const doDominio = [...trecho.matchAll(/\((\d+), ([\d.]+), ([\d.]+)\)/g)].map(([, s, min, max]) => [Number(s), Number(((max - min) / 2).toFixed(2))]);
    assert.ok(doDominio.length > 15, "leu a tabela do C#");
    assert.deepEqual(c.MEIA_FAIXA[linhagem].map(([s, m]) => [s, m]), doDominio);
  }
  assert.equal(c.meiaFaixaDoGuia("vermelha", 25), (2.3 + 2.45) / 2);
  assert.equal(c.meiaFaixaDoGuia("branca", 200), 1.7);
});

const dias = [
  { dia: "2026-12-20", risco: 0.9, mlPorAve: 200 }, { dia: "2026-12-21", risco: 0.1, mlPorAve: null },
  { dia: "2026-12-22", risco: 0.2, mlPorAve: 220 }, { dia: "2026-12-23", risco: 0.41, mlPorAve: 150 }, { dia: "2026-12-24", risco: 0.42, causaProvavel: "agua", mlPorAve: 140 },
];

test("quando a rede percebeu: conta do começo do problema, e o limiar já vale", () => {
  assert.deepEqual(c.quandoPercebeu(dias, "2026-12-22", 0.42), { dia: "2026-12-24", risco: 0.42, causa: "agua", levou: 3 });
  assert.equal(c.quandoPercebeu(dias, "2026-12-22", 0.5), null);
});

test("a média de antes não usa os dias do problema nem os vazios", () => {
  assert.equal(c.mediaAntes(dias, "mlPorAve", "2026-12-23"), 210);
  assert.equal(c.mediaAntes(dias, "mlPorAve", "2026-12-20"), null);
});
