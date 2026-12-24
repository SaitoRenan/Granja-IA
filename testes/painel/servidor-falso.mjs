// Servidor falso do painel: serve o wwwroot e responde as rotas da seção 7 do design, sem dependências.
//   node testes/painel/servidor-falso.mjs            (porta 5195, ou a variável PORTA)
// O /tempo-real responde 404 de propósito: o painel tem de funcionar sem ele.
import { createServer } from "node:http";
import { readFile } from "node:fs/promises";
import { extname, join, normalize } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";
import { CAUSAS, MODELO, criarGranja } from "./granja-falsa.mjs";

const SITE = fileURLToPath(new URL("../../src/Granja.Api/wwwroot/", import.meta.url));
const TIPOS = { ".html": "text/html; charset=utf-8", ".css": "text/css", ".js": "text/javascript", ".svg": "image/svg+xml", ".woff2": "font/woff2", ".txt": "text/plain; charset=utf-8" };
// Mais apertada que a da API: se passar aqui, passa lá.
const CSP = "default-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
const SENHA = "granja-demo";
const PROBLEMAS = CAUSAS.slice(1);

class Problema extends Error {
  constructor(status, detail) { super(detail); this.status = status; }
}

export function criarServidor({ ritmoDoTexto = 18 } = {}) {
  let granja = criarGranja();
  let proximoChamado = granja.chamados.length + 1;
  const sessoes = new Set();

  const logado = (req) => sessoes.has(/granja=(\w+)/.exec(req.headers.cookie ?? "")?.[1]);
  const exigirLogin = (req) => { if (!logado(req)) throw new Problema(401, "Entre para fazer isso."); };
  const exigir = (valor, detail, status = 400) => { if (!valor) throw new Problema(status, detail); return valor; };

  const rotas = {
    "GET /api/granja": () => granja.resumo(),
    "GET /api/galinheiros/:codigo": ({ codigo, url }) => {
      const dias = Number(url.searchParams.get("dias") ?? 60);
      exigir(dias >= 7 && dias <= 180, "O número de dias vai de 7 a 180.");
      return exigir(granja.detalhe(codigo, dias), `Não existe o galinheiro ${codigo}.`, 404);
    },
    "GET /api/galinheiros/:codigo/diagnostico": ({ codigo }) => exigir(granja.diagnostico(codigo), `Não existe o galinheiro ${codigo}.`, 404),
    "GET /api/galinheiros/:codigo/previsao": ({ codigo }) => exigir(granja.previsao(codigo), `Não existe o galinheiro ${codigo}.`, 404),
    "GET /api/alertas": ({ url }) => granja.alertas.filter((a) => url.searchParams.get("abertos") !== "true" || !a.fechadoEm).reverse(),
    "POST /api/alertas/:id/retorno": ({ id, corpo, req }) => {
      exigirLogin(req);
      const alerta = exigir(granja.alertas.find((a) => a.id === Number(id)), "Alerta não encontrado.", 404);
      exigir(typeof corpo.confirmado === "boolean", "Diga se era problema mesmo.");
      alerta.retorno = { confirmado: corpo.confirmado, causaReal: corpo.causaReal ?? null, observacao: corpo.observacao ?? null, autor: "Dono", quando: new Date().toISOString() };
      return alerta;
    },
    "GET /api/chamados": ({ url }) => {
      const causa = url.searchParams.get("causa");
      return granja.chamados.filter((c) => (!causa || c.causa === causa) && (url.searchParams.get("abertos") !== "true" || !c.resolvidoEm)).reverse();
    },
    "POST /api/chamados": ({ corpo, req, res }) => {
      exigirLogin(req);
      exigir(granja.achar(corpo.galinheiro), "Escolha um galinheiro que existe.");
      exigir(corpo.titulo?.trim(), "Escreva um título.");
      const novo = { id: proximoChamado++, galinheiro: corpo.galinheiro, causa: corpo.causa ?? null, titulo: corpo.titulo, texto: corpo.texto ?? "", urgencia: corpo.urgencia ?? 1, abertoEm: granja.hoje, abertoPor: "Dono", resolvidoEm: null, solucao: null };
      granja.chamados.push(novo);
      res.statusCode = 201;
      return novo;
    },
    "POST /api/chamados/:id/resolver": ({ id, corpo, req }) => {
      exigirLogin(req);
      const chamado = exigir(granja.chamados.find((c) => c.id === Number(id)), "Chamado não encontrado.", 404);
      exigir(corpo.solucao?.trim(), "Escreva o que foi feito.");
      return Object.assign(chamado, { resolvidoEm: granja.hoje, solucao: corpo.solucao });
    },
    "GET /api/simulacao": () => ({ hoje: granja.hoje, semente: granja.semente, inicio: granja.inicio, diasRestantes: 640, problemas: granja.pedidos }),
    "POST /api/simulacao/avancar": ({ corpo }) => {
      exigir(corpo.dias >= 1 && corpo.dias <= 30, "Passe de 1 a 30 dias por vez.");
      for (let i = 0; i < corpo.dias; i++) granja.avancar();
      return granja.resumo();
    },
    "POST /api/simulacao/problema": ({ corpo }) => {
      exigir(granja.achar(corpo.galinheiro) && PROBLEMAS.includes(corpo.causa), "Escolha um galinheiro e uma causa.");
      exigir(corpo.severidade > 0 && corpo.severidade <= 1, "A força vai de 0 a 1.");
      granja.causar(corpo.galinheiro, corpo.causa, corpo.severidade);
    },
    "POST /api/simulacao/reiniciar": ({ corpo, req }) => {
      exigirLogin(req);
      granja = criarGranja({ semente: corpo.semente ?? 2026 });
      return granja.resumo();
    },
    "GET /api/simulacao/gabarito": ({ req }) => { exigirLogin(req); return granja.gabarito(); },
    "GET /api/modelo": () => MODELO,
    "GET /api/copiloto": () => ({ ligado: true, modo: "local", modelo: null }),
    "POST /api/copiloto": async ({ corpo, req, res }) => { exigirLogin(req); await conversar(corpo.mensagens ?? [], res); return undefined; },
    "GET /api/eu": ({ req }) => { exigirLogin(req); return { nome: "Dono", papel: "dono" }; },
    "POST /api/entrar": ({ corpo, res }) => {
      if (corpo.usuario !== "dono" || corpo.senha !== SENHA) throw new Problema(401, "Usuário ou senha não conferem.");
      const chave = Math.random().toString(36).slice(2);
      sessoes.add(chave);
      res.setHeader("set-cookie", `granja=${chave}; HttpOnly; SameSite=Strict; Path=/`);
      return { nome: "Dono", papel: "dono" };
    },
    "POST /api/sair": ({ res }) => { res.setHeader("set-cookie", "granja=; Max-Age=0; Path=/"); },
    "GET /saude": () => ({ situacao: "ok" }),
  };

  async function conversar(mensagens, res) {
    const pergunta = mensagens.at(-1)?.texto ?? "";
    const codigo = /\b([ab][1-9]|c[12])\b/i.exec(pergunta)?.[1].toUpperCase();
    res.writeHead(200, { "content-type": "text/event-stream", "cache-control": "no-store" });
    const manda = (evento, dados) => res.write(`event: ${evento}\ndata: ${JSON.stringify(dados)}\n\n`);
    const espera = (ms) => new Promise((ok) => setTimeout(ok, ms));
    const escreve = async (texto) => { for (const t of texto.match(/\S+\s*/g) ?? []) { manda("texto", { t }); await espera(ritmoDoTexto); } };

    if (codigo) {
      manda("ferramenta", { nome: "diagnostico_do_galinheiro", entrada: { galinheiro: codigo } });
      await espera(ritmoDoTexto * 15);
      const d = granja.diagnostico(codigo);
      manda("resultado", { nome: "diagnostico_do_galinheiro", resumo: `Chance de problema: ${Math.round(d.risco * 100)}%` });
      await escreve(`${d.explicacao}\n\n${d.oQueConferir.length ? `O que conferir agora:\n${d.oQueConferir.map((x) => `- ${x}`).join("\n")}` : "Não precisa fazer nada agora."}`);
      if (d.risco >= d.limiar) manda("proposta", { galinheiro: codigo, causa: d.causaProvavel, titulo: `Conferir o ${codigo}`, texto: d.oQueConferir.join(" "), urgencia: 2 });
    } else {
      manda("ferramenta", { nome: "resumo_da_granja", entrada: {} });
      await espera(ritmoDoTexto * 15);
      const r = granja.resumo(), ruins = r.galinheiros.filter((g) => g.alertaAberto);
      manda("resultado", { nome: "resumo_da_granja", resumo: `${r.ovos} ovos em ${r.galinheirosTotal} galinheiros` });
      await escreve(`Hoje a granja botou ${r.ovos.toLocaleString("pt-BR")} ovos. ${ruins.length ? `Precisam de atenção: ${ruins.map((g) => g.codigo).join(" e ")}.` : "Nenhum galinheiro com alerta aberto."}`);
    }
    manda("fim", {});
    res.end();
  }

  function achar(metodo, caminho) {
    for (const [chave, acao] of Object.entries(rotas)) {
      const [m, molde] = chave.split(" ");
      if (m !== metodo) continue;
      const partes = molde.split("/"), dadas = caminho.split("/");
      if (partes.length !== dadas.length) continue;
      if (partes.every((p, i) => p[0] === ":" || p === dadas[i])) {
        return { acao, parametros: Object.fromEntries(partes.flatMap((p, i) => (p[0] === ":" ? [[p.slice(1), decodeURIComponent(dadas[i])]] : []))) };
      }
    }
    return null;
  }

  async function lerCorpo(req) {
    let texto = "";
    for await (const parte of req) texto += parte;
    return texto ? JSON.parse(texto) : {};
  }

  async function arquivo(caminho, res) {
    const local = normalize(join(SITE, caminho === "/" ? "index.html" : caminho));
    if (!local.startsWith(normalize(SITE))) throw new Problema(404, "Não existe.");
    const dados = await readFile(local).catch(() => { throw new Problema(404, "Não existe."); });
    res.setHeader("content-type", TIPOS[extname(local)] ?? "application/octet-stream");
    res.end(dados);
  }

  return createServer(async (req, res) => {
    const url = new URL(req.url, "http://localhost");
    res.setHeader("content-security-policy", CSP);
    res.setHeader("x-content-type-options", "nosniff");
    res.setHeader("cache-control", "no-store");
    try {
      const rota = achar(req.method, url.pathname);
      if (!rota) {
        if (req.method === "GET" && !url.pathname.startsWith("/api") && url.pathname !== "/tempo-real/negotiate") return await arquivo(url.pathname, res);
        throw new Problema(404, "Não existe.");
      }
      const corpo = req.method === "POST" ? await lerCorpo(req) : null;
      const resposta = await rota.acao({ ...rota.parametros, corpo, url, req, res });
      if (res.headersSent) return;
      if (resposta === undefined) res.writeHead(204).end();
      else res.setHeader("content-type", "application/json; charset=utf-8").end(JSON.stringify(resposta));
    } catch (erro) {
      if (res.headersSent) return void res.end();
      const status = erro.status ?? 500;
      res.writeHead(status, { "content-type": "application/problem+json; charset=utf-8" });
      res.end(JSON.stringify({ title: status === 500 ? "Erro no servidor falso" : "Pedido não aceito", status, detail: erro.message }));
    }
  });
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const porta = Number(process.env.PORTA ?? 5195);
  criarServidor().listen(porta, "127.0.0.1", () => console.log(`Painel com dados falsos em http://localhost:${porta} (dono / ${SENHA})`));
}
