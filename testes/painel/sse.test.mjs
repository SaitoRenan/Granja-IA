import assert from "node:assert/strict";
import { test } from "node:test";
import { criarLeitor, lerEventos } from "../../src/Granja.Api/wwwroot/js/sse.js";

test("evento cortado no meio espera o resto", () => {
  const ler = criarLeitor();
  assert.deepEqual(ler('event: texto\nda'), []);
  assert.deepEqual(ler('ta: {"t":"O B4 "}\n'), []);
  assert.deepEqual(ler("\n"), [{ nome: "texto", dados: { t: "O B4 " } }]);
});

test("vários eventos de uma vez, com quebra de linha do Windows e comentário de manter vivo", () => {
  const ler = criarLeitor();
  assert.deepEqual(ler(': vivo\r\n\r\nevent: texto\r\ndata: {"t":"a"}\r\n\r\nevent: fim\r\ndata: {}\r\n\r\n'), [
    { nome: "texto", dados: { t: "a" } }, { nome: "fim", dados: {} },
  ]);
});

test("letra acentuada partida entre dois pacotes da rede chega inteira", async () => {
  const bytes = new TextEncoder().encode('event: texto\ndata: {"t":"ração"}\n\n');
  const corte = bytes.indexOf(0xc3) + 1;
  const corpo = new ReadableStream({ start(c) { c.enqueue(bytes.slice(0, corte)); c.enqueue(bytes.slice(corte)); c.close(); } });
  const eventos = [];
  for await (const e of lerEventos(corpo)) eventos.push(e);
  assert.deepEqual(eventos, [{ nome: "texto", dados: { t: "ração" } }]);
});
