// O que a política de segurança do site (CSP) exige do painel, conferido no próprio código.
import assert from "node:assert/strict";
import { readFile, readdir } from "node:fs/promises";
import { test } from "node:test";

const site = new URL("../../src/Granja.Api/wwwroot/", import.meta.url);
const arquivos = (await readdir(site, { recursive: true })).map((a) => a.replaceAll("\\", "/"));
const nossos = arquivos.filter((a) => /\.(js|css|html)$/.test(a) && !a.startsWith("bibliotecas/"));
const textos = await Promise.all(nossos.map(async (a) => [a, await readFile(new URL(a, site), "utf8")]));

test("nenhum texto entra na página como HTML", () => {
  assert.ok(textos.length > 10);
  for (const [nome, texto] of textos) assert.doesNotMatch(texto, /innerHTML|outerHTML|insertAdjacentHTML|document\.write|DOMParser/, nome);
});

test("sem script nem estilo embutido, e nada vem de fora do site", () => {
  for (const [nome, texto] of textos) {
    assert.doesNotMatch(texto, /\bstyle="|\son\w+="|javascript:/, nome);
    const enderecos = (texto.match(/https?:\/\/[^\s"'`)]+/g) ?? []).filter((u) => !u.startsWith("http://www.w3.org/"));
    assert.deepEqual(enderecos, [], nome);
  }
});

test("fonte e biblioteca vão com a licença", () => {
  assert.ok(arquivos.includes("fontes/LICENCA.txt"));
  assert.ok(arquivos.includes("bibliotecas/signalr/LICENCA.txt"));
});
