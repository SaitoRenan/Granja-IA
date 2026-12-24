import assert from "node:assert/strict";
import { test } from "node:test";

// O módulo guarda o último dia visto. Um endereço diferente para cada teste dá um módulo novo, como abrir a página de novo.
let aberturas = 0;
async function abrirPagina() {
  const modulo = await import(`../../src/Granja.Api/wwwroot/js/tempo-real.js?abertura=${++aberturas}`);
  const dias = [];
  modulo.ouvir("dia", (resumo) => dias.push(resumo.dia));
  return { ...modulo, dias };
}

test("perguntar antes de a primeira tela carregar não inventa notícia", async () => {
  const p = await abrirPagina();
  p.diaPerguntado({ dia: "2026-12-24" });
  p.diaConhecido("2026-12-24");
  p.diaPerguntado({ dia: "2026-12-24" });
  assert.deepEqual(p.dias, []);
});

test("quando o dia muda, a pergunta seguinte avisa uma vez só", async () => {
  const p = await abrirPagina();
  p.diaPerguntado({ dia: "2026-12-24" });
  p.diaPerguntado({ dia: "2026-12-25" });
  p.diaPerguntado({ dia: "2026-12-25" });
  assert.deepEqual(p.dias, ["2026-12-25"]);
});

test("a notícia ao vivo vale mesmo antes de a tela conhecer o dia, e não se repete", async () => {
  const p = await abrirPagina();
  p.diaAvancou({ dia: "2026-12-25" });
  p.diaPerguntado({ dia: "2026-12-25" });
  assert.deepEqual(p.dias, ["2026-12-25"]);
});

test("notícia atrasada não faz o dia voltar", async () => {
  const p = await abrirPagina();
  p.diaAvancou({ dia: "2026-12-26" });
  p.diaAvancou({ dia: "2026-12-25" });
  assert.deepEqual(p.dias, ["2026-12-26"]);
});

test("recomeçar a granja tem aviso próprio, mesmo quando o dia é o mesmo", async () => {
  const p = await abrirPagina();
  const recomecos = [];
  p.ouvir("recomeco", (resumo) => recomecos.push(resumo.dia));
  p.diaConhecido("2026-12-24");
  p.granjaRecomecou({ dia: "2026-12-24" });
  assert.deepEqual(recomecos, ["2026-12-24"]);
  p.diaAvancou({ dia: "2026-12-25" });
  assert.deepEqual(p.dias, ["2026-12-24", "2026-12-25"], "e a granja nova segue andando");
});

test("sem o aviso ao vivo, o dia que voltou conta como recomeço", async () => {
  const p = await abrirPagina();
  const recomecos = [];
  p.ouvir("recomeco", (resumo) => recomecos.push(resumo.dia));
  p.diaPerguntado({ dia: "2027-01-10" });
  p.diaPerguntado({ dia: "2026-12-24" });
  assert.deepEqual([recomecos, p.dias], [["2026-12-24"], ["2026-12-24"]]);
});
