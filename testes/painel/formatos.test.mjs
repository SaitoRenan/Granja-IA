import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { test } from "node:test";
import * as f from "../../src/Granja.Api/wwwroot/js/formatos.js";

test("números em português, e falta de dado dita por extenso", () => {
  assert.equal(f.numero(59040), "59.040");
  assert.equal(f.numero(7463.62, 1), "7.463,6");
  assert.equal(f.numero(null), "sem dado");
  assert.equal(f.porcento(87.968), "88,0%");
  assert.equal(f.porcento(undefined), "sem dado");
});

test("a chance nunca aparece como 0% nem 100%", () => {
  assert.equal(f.chance(0.001), "1%");
  assert.equal(f.chance(0.999), "99%");
  assert.equal(f.chance(0.914), "91%");
});

test("diferença com sinal, sem '+0'", () => {
  assert.equal(f.comSinal(2.34), "+2,3");
  assert.equal(f.comSinal(-2.34), "−2,3");
  assert.equal(f.comSinal(-0.04), "0,0");
});

test("datas não escorregam um dia por causa do fuso horário", () => {
  assert.equal(f.dataCurta("2026-12-24"), "24/12");
  assert.equal(f.dataCompleta("2026-01-01"), "01/01/2026");
  assert.match(f.dataPorExtenso("2026-12-24"), /quinta-feira, 24 de dezembro/);
  assert.equal(f.somaDias("2026-12-31", 1), "2027-01-01");
  assert.equal(f.diasEntre("2026-12-24", "2027-01-03"), 10);
  assert.equal(f.haQuanto("2026-12-23", "2026-12-24"), "ontem");
  assert.equal(f.haQuanto("2026-12-20", "2026-12-24"), "há 4 dias");
});

test("frases", () => {
  assert.equal(f.plural(1, "alerta", "alertas"), "1 alerta");
  assert.equal(f.plural(0, "alerta", "alertas"), "0 alertas");
  assert.equal(f.listaEmFrase(["B4", "A7", "C1"]), "B4, A7 e C1");
  assert.equal(f.umaChanceEm(0.2), "1 chance em 5");
  assert.equal(f.umaChanceEm(0.155), "1 chance em 6");
});

test("nível do galinheiro: alerta aberto vale mesmo com o risco já baixo", () => {
  assert.equal(f.nivelDoGalinheiro({ risco: 0.05, alertaAberto: false }, 0.4), 0);
  assert.equal(f.nivelDoGalinheiro({ risco: 0.2, alertaAberto: false }, 0.4), 1);
  assert.equal(f.nivelDoGalinheiro({ risco: 0.4, alertaAberto: false }, 0.4), 2);
  assert.equal(f.nivelDoGalinheiro({ risco: 0.05, alertaAberto: true }, 0.4), 2);
});

test("toda causa do domínio tem nome na tela", async () => {
  const cs = await readFile(new URL("../../src/Granja.Dominio/Dados.cs", import.meta.url), "utf8");
  const causas = [...cs.split("enum Causa")[1].split("}")[0].matchAll(/^\s+(\w+) = \d/gm)].map((m) => m[1].toLowerCase());
  assert.deepEqual(causas, ["normal", ...Object.keys(f.CAUSAS)]);
});
