import { test } from "node:test";
import assert from "node:assert/strict";
import { organizar } from "../../src/Granja.Api/wwwroot/js/organizar-texto.js";

const so = (texto) => ({ texto, forte: false });
const forte = (texto) => ({ texto, forte: true });

test("parágrafos, lista e negrito viram blocos", () => {
  assert.deepEqual(organizar("O **B4** caiu.\n\n- água: menos 30%\n- ração: menos 15%\n\nConfira a linha."), [
    { tipo: "paragrafo", linhas: [[so("O "), forte("B4"), so(" caiu.")]] },
    { tipo: "lista", linhas: [[so("água: menos 30%")], [so("ração: menos 15%")]] },
    { tipo: "paragrafo", linhas: [[so("Confira a linha.")]] },
  ]);
});

test("negrito pela metade, como chega no meio do texto ao vivo, aparece como está", () => {
  assert.deepEqual(organizar("O **B4"), [{ tipo: "paragrafo", linhas: [[so("O **B4")]] }]);
});

test("HTML continua sendo só letra", () => {
  const maldade = "<img src=x onerror=alert(1)>";
  assert.deepEqual(organizar(maldade), [{ tipo: "paragrafo", linhas: [[so(maldade)]] }]);
});
