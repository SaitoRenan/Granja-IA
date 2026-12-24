// Uma granja de mentira só para desenvolver e testar o painel sem ligar a API.
// Não é o simulador do projeto (esse é o src/Granja.Simulador) e a "rede" daqui é uma conta simples:
// ela existe para a tela receber números no formato certo e que se mexem de um jeito plausível.

export const CAUSAS = ["normal", "agua", "calor", "doenca", "racao", "luz", "acaro"];
export const LIMIAR = 0.2;

const DIA_MS = 86_400_000;
const arredonda = (v, casas) => Math.round(v * 10 ** casas) / 10 ** casas;
export const somaDias = (dia, n) => new Date(Date.parse(dia) + n * DIA_MS).toISOString().slice(0, 10);
const distancia = (a, b) => Math.round((Date.parse(b) - Date.parse(a)) / DIA_MS);

// Sorteio que depende só do texto: o mesmo galinheiro no mesmo dia dá sempre o mesmo número.
function sorteio(texto) {
  let h = 2166136261;
  for (const c of texto) h = Math.imul(h ^ c.charCodeAt(0), 16777619);
  h = Math.imul(h ^ (h >>> 15), 2246822507);
  h = Math.imul(h ^ (h >>> 13), 3266489909);
  return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
}
const maisProvavel = (causas) => causas.slice(1).reduce((a, b) => (b.probabilidade > a.probabilidade ? b : a)).causa;
const balanco = (texto) => sorteio(texto + "a") + sorteio(texto + "b") - 1;

const GUIA = {
  vermelha: [[18, 7], [20, 54], [22, 89], [26, 96], [35, 95.2], [45, 93.8], [55, 91.6], [65, 88.4], [75, 84.9], [90, 78.7]],
  branca: [[18, 6], [20, 43], [22, 83.5], [26, 94.4], [35, 95.9], [45, 94.1], [55, 92.4], [65, 90.7], [75, 88.7], [90, 83.5]],
};
function esperado(linhagem, semana) {
  const pontos = GUIA[linhagem];
  if (semana < 18 || semana > 90) return null;
  const i = Math.max(1, pontos.findIndex((p) => p[0] >= semana));
  const [a, b] = [pontos[i - 1], pontos[i]];
  return a[1] + ((b[1] - a[1]) * (semana - a[0])) / (b[0] - a[0]);
}

// Quanto cada causa mexe em cada medida com força 1, em quantos dias chega lá e quanto dura.
const EFEITOS = {
  agua: { agua: -0.42, racao: -0.2, ovos: -0.24, mortes: 2.2, sobe: 2, dura: 9 },
  calor: { agua: 0.35, racao: -0.24, ovos: -0.16, mortes: 6, sobe: 2, dura: 7 },
  doenca: { agua: -0.18, racao: -0.24, ovos: -0.34, mortes: 9, sobe: 8, dura: 20 },
  racao: { agua: -0.03, racao: -0.22, ovos: -0.22, mortes: 0.6, sobe: 4, dura: 14 },
  luz: { agua: -0.02, racao: -0.06, ovos: -0.26, mortes: 0, sobe: 5, dura: 16 },
  acaro: { agua: 0.02, racao: 0.07, ovos: -0.2, mortes: 1.4, sobe: 22, dura: 50 },
};

const CONFERIR = {
  agua: ["Veja se a água chega até o fim de todas as linhas.", "Procure bico entupido ou vazando.", "Limpe ou troque o filtro."],
  calor: ["Confira ventiladores, cortinas e nebulização.", "Deixe água fresca e dê a ração nas horas mais frescas."],
  doenca: ["Procure aves quietas, com falta de ar, diarreia ou crista roxa.", "Separe as mortas e anote onde estavam.", "Chame o veterinário hoje e conte estes números."],
  racao: ["Veja se mudou a fórmula ou o fornecedor.", "Cheire a ração: mofo e umidade fazem a ave recusar."],
  luz: ["Veja se queimou lâmpada ou faltou energia.", "Confira o relógio das luzes: são 16 horas de luz por dia."],
  acaro: ["Olhe as penas perto da cloaca de algumas aves.", "Procure nas frestas das gaiolas, de preferência à noite."],
  normal: [],
};
const NOME = { normal: "nada fora do normal", agua: "linha de água entupida", calor: "calor demais", doenca: "começo de doença", racao: "problema na ração", luz: "falha na luz", acaro: "ácaro ou piolho" };
const AVISOS = {
  agua: "Pode ser falta de água. Confira a linha, o filtro e os bicos.",
  calor: "Pode ser estresse por calor. Confira os ventiladores, a nebulização e se a água está fresca.",
  doenca: "Pode ser começo de doença. Olhe as aves de perto e chame o veterinário.",
  racao: "Pode ser a ração. Confira cheiro, mofo e a última entrega.",
  luz: "Pode ser falha na luz. Confira o relógio e as lâmpadas.",
  acaro: "Pode ser ácaro. À noite, olhe os ninhos, as frestas e a pele das aves.",
};

export function criarGranja({ hoje = "2026-12-24", semente = 2026, diasDeHistoria = 90 } = {}) {
  const inicio = somaDias(hoje, 1 - diasDeHistoria);
  const codigos = [..."123456789"].map((n) => `B${n}`).concat([..."123456789"].map((n) => `A${n}`), "C1", "C2");
  const galinheiros = codigos.map((codigo, i) => {
    const s = (nome) => sorteio(`${semente}/${codigo}/${nome}`);
    return {
      codigo, bloco: `Bloco ${codigo[0]}`, linhagem: i % 3 === 1 ? "branca" : "vermelha",
      idadeNoInicio: codigo === "A5" ? 116 : Math.round((22 + s("idade") * 44) * 7),
      aves: 3000 + Math.round(s("aves") * 900), producao: 0.955 + s("prod") * 0.05,
      gramas: 109 + s("racao") * 9, ml: 198 + s("agua") * 30, semMedidor: codigo === "A3" || codigo === "B8",
      vivas: 0, sobra: 0, dias: [],
    };
  });
  for (const g of galinheiros) g.vivas = g.aves;

  const incidentes = [
    { galinheiro: "B2", causa: "calor", severidade: 0.75, inicio: somaDias(hoje, -52) },
    { galinheiro: "A6", causa: "racao", severidade: 0.7, inicio: somaDias(hoje, -33) },
    { galinheiro: "B4", causa: "agua", severidade: 0.72, inicio: somaDias(hoje, -3) },
    { galinheiro: "A7", causa: "doenca", severidade: 0.62, inicio: somaDias(hoje, -8) },
    { galinheiro: "C1", causa: "luz", severidade: 0.27, inicio: somaDias(hoje, -6) },
  ];
  const pedidos = [];
  const alertas = [];
  const chamados = [
    { id: 1, galinheiro: "B2", causa: "calor", titulo: "Ventilador do fundo parado", texto: "Desarma depois de meia hora ligado.", urgencia: 3, abertoEm: somaDias(hoje, -51), abertoPor: "Dono", resolvidoEm: somaDias(hoje, -50), solucao: "Trocado o capacitor." },
    { id: 2, galinheiro: "A6", causa: "racao", titulo: "Ração com cheiro de mofo", texto: "Silo pegou chuva pela tampa.", urgencia: 2, abertoEm: somaDias(hoje, -30), abertoPor: "Dono", resolvidoEm: somaDias(hoje, -28), solucao: "Ração descartada, tampa vedada." },
    { id: 3, galinheiro: "B7", causa: null, titulo: "Porta de tela rasgada", texto: "Pardal entrando pelo canto da porta.", urgencia: 1, abertoEm: somaDias(hoje, -5), abertoPor: "Dono", resolvidoEm: null, solucao: null },
    { id: 4, galinheiro: "A7", causa: "doenca", titulo: "Aves quietas no fundo", texto: "Umas dez aves paradas, com a crista pálida.", urgencia: 2, abertoEm: somaDias(hoje, -2), abertoPor: "Dono", resolvidoEm: null, solucao: null },
  ];
  let dia = somaDias(inicio, -1);
  let proximoAlerta = 1;

  const ativos = (codigo) => [...incidentes, ...pedidos].filter((x) => x.galinheiro === codigo);

  function forca(problema, quando) {
    const passou = distancia(problema.inicio, quando);
    const e = EFEITOS[problema.causa];
    if (passou < 0) return 0;
    const chegada = Math.min(1, (passou + 1) / e.sobe);
    const saida = passou <= e.dura ? 1 : Math.max(0, 1 - (passou - e.dura) / 5);
    return problema.severidade * chegada * saida;
  }

  function umDia(g) {
    const d = (nome) => balanco(`${semente}/${g.codigo}/${dia}/${nome}`);
    const clima = 31 + 2.2 * Math.sin(distancia("2026-01-01", dia) / 9) + 1.6 * balanco(`${semente}/clima/${dia}`);
    const semana = Math.floor((g.idadeNoInicio + distancia(inicio, dia)) / 7);
    const guia = esperado(g.linhagem, semana);
    const m = { agua: 1, racao: 1, ovos: 1, mortes: 0, calor: 0 };
    for (const p of ativos(g.codigo)) {
      const f = forca(p, dia), e = EFEITOS[p.causa];
      m.agua += e.agua * f; m.racao += e.racao * f; m.ovos += e.ovos * f; m.mortes += e.mortes * f;
      if (p.causa === "calor") m.calor += 5 * f;
    }
    const reais = (g.vivas * (guia ?? 80) * g.producao * m.ovos * (1 + 0.012 * d("ovos"))) / 100 + g.sobra;
    const ovos = Math.floor(reais / 360) * 360;
    g.sobra = reais - ovos;
    const mortas = Math.max(0, Math.round((1 + m.mortes) * (0.9 + 1.4 * d("mortes")) ));
    const esqueceu = sorteio(`${semente}/${g.codigo}/${dia}/esqueceu`) < 0.015 && dia !== hoje;
    const tmax = arredonda(clima + m.calor + d("tmax") * 0.8, 1);
    g.dias.push({
      dia, avesVivas: g.vivas, semana, esperado: guia && arredonda(guia, 1),
      ovos: esqueceu ? null : ovos, sujos: esqueceu ? null : Math.round(ovos * 0.018 / 30) * 30, mortas: esqueceu ? null : mortas,
      racaoKg: esqueceu ? null : arredonda((g.vivas * g.gramas * m.racao * (1 + 0.025 * d("racao"))) / 1000, 1),
      aguaL: esqueceu || g.semMedidor ? null : Math.round((g.vivas * g.ml * m.agua * (1 + 0.03 * d("agua")) * (1 + (tmax - 31) * 0.012)) / 1000),
      tmax: esqueceu ? null : tmax, tmin: esqueceu ? null : arredonda(tmax - 9 - d("tmin") * 1.5, 1),
    });
    g.vivas -= mortas;
    avaliar(g);
  }

  // A "rede": um número que cresce com o efeito de verdade, mais um balanço pequeno.
  function avaliar(g) {
    const quando = g.dias.at(-1).dia;
    const pior = ativos(g.codigo).map((p) => ({ causa: p.causa, f: forca(p, quando), p })).sort((a, b) => b.f - a.f)[0];
    const f = pior?.f ?? 0;
    const risco = 1 / (1 + Math.exp(-(9 * f - 3.6 + 0.9 * balanco(`${semente}/${g.codigo}/${quando}/risco`))));
    const certeza = pior ? Math.min(0.88, 0.3 + f * 0.8) : 0;
    const pesos = CAUSAS.slice(1).map((c) => (pior?.causa === c ? certeza : 0) + (1 - certeza) * (0.5 + sorteio(`${semente}/${g.codigo}/${quando}/${c}`)) / 6);
    const soma = pesos.reduce((a, b) => a + b, 0);
    const causas = [{ causa: "normal", probabilidade: 1 - risco }, ...pesos.map((p, i) => ({ causa: CAUSAS[i + 1], probabilidade: (risco * p) / soma }))];
    // Igual à API: acima do limiar a causa nunca é "normal", mesmo que "normal" tenha a maior chance sozinha.
    g.avaliacao = { risco, causas, causaProvavel: risco < LIMIAR ? "normal" : maisProvavel(causas) };
    Object.assign(g.dias.at(-1), { risco, causaProvavel: g.avaliacao.causaProvavel });
  }

  function cuidarDosAlertas(g) {
    const { risco, causas } = g.avaliacao;
    const causa = maisProvavel(causas);
    const aberto = alertas.find((a) => a.galinheiro === g.codigo && !a.fechadoEm);
    const texto = AVISOS[causa] ?? "Os números saíram do normal. Vá ver o galinheiro.";
    if (aberto) {
      if (risco >= LIMIAR) Object.assign(aberto, { risco, causa, texto });
      if (g.dias.slice(-4).every((d) => d.risco < LIMIAR)) aberto.fechadoEm = dia;
      return null;
    }
    if (risco < LIMIAR) return null;
    const novo = { id: proximoAlerta++, galinheiro: g.codigo, abertoEm: dia, fechadoEm: null, risco, causa, texto, retorno: null };
    alertas.push(novo);
    return novo;
  }

  function producao3d(g, i) {
    if (g.dias[i].ovos == null) return null;
    const tres = g.dias.slice(Math.max(0, i - 2), i + 1).filter((d) => d.ovos != null);
    return (100 * tres.reduce((a, d) => a + d.ovos, 0)) / tres.reduce((a, d) => a + d.avesVivas, 0);
  }

  function naLista(g) {
    const i = g.dias.length - 1;
    return {
      codigo: g.codigo, bloco: g.bloco, linhagem: g.linhagem, semana: g.dias[i].semana, avesVivas: g.vivas,
      producao3d: producao3d(g, i), esperado: g.dias[i].esperado, risco: g.avaliacao.risco, causaProvavel: g.avaliacao.causaProvavel,
      alertaAberto: alertas.some((a) => a.galinheiro === g.codigo && !a.fechadoEm),
      producao14d: g.dias.slice(-14).map((_, k) => producao3d(g, Math.max(0, g.dias.length - 14) + k)),
    };
  }

  const api = {
    get hoje() { return dia; }, semente, inicio, alertas, chamados, pedidos,
    achar: (codigo) => galinheiros.find((g) => g.codigo === codigo),
    avancar() {
      dia = somaDias(dia, 1);
      const novos = [];
      for (const g of galinheiros) { umDia(g); const a = cuidarDosAlertas(g); if (a) novos.push(a); }
      return novos;
    },
    causar(galinheiro, causa, severidade) { pedidos.push({ galinheiro, causa, severidade, inicio: somaDias(dia, 1) }); },
    gabarito: () => [...incidentes, ...pedidos].map((p, i) => ({ id: i + 1, ...p, fim: somaDias(p.inicio, EFEITOS[p.causa].dura) })),
    resumo() {
      const total = (nome, volta = 0) => galinheiros.reduce((a, g) => a + (g.dias.at(-1 - volta)?.[nome] ?? 0), 0);
      const producao = (volta) => { const v = galinheiros.map((g) => g.dias.at(-1 - volta)).filter((d) => d?.ovos != null); return v.length ? (100 * v.reduce((a, d) => a + d.ovos, 0)) / v.reduce((a, d) => a + d.avesVivas, 0) : null; };
      const lista = galinheiros.map(naLista);
      return {
        dia, aves: galinheiros.reduce((a, g) => a + g.vivas, 0), ovos: total("ovos"), caixas: total("ovos") / 360, producao: producao(0), producaoSemanaAnterior: producao(7),
        mortas: total("mortas"), racaoKg: total("racaoKg"), galinheirosComRegistro: galinheiros.filter((g) => g.dias.at(-1).ovos != null).length, galinheirosTotal: galinheiros.length,
        alertasAbertos: alertas.filter((a) => !a.fechadoEm).length, galinheiros: lista,
      };
    },
    detalhe(codigo, dias) {
      const g = api.achar(codigo);
      if (!g) return null;
      const de = Math.max(0, g.dias.length - dias);
      return {
        atual: naLista(g),
        dias: g.dias.slice(de).map((d, k) => ({
          dia: d.dia, avesVivas: d.avesVivas, ovos: d.ovos, sujos: d.sujos, mortas: d.mortas, racaoKg: d.racaoKg, aguaL: d.aguaL, tmax: d.tmax, tmin: d.tmin,
          producao: d.ovos == null ? null : (100 * d.ovos) / d.avesVivas, producao3d: producao3d(g, de + k), esperado: d.esperado,
          gramasPorAve: d.racaoKg == null ? null : (1000 * d.racaoKg) / d.avesVivas, mlPorAve: d.aguaL == null ? null : (1000 * d.aguaL) / d.avesVivas,
          risco: de + k < 28 ? null : d.risco, causaProvavel: de + k < 28 ? null : d.causaProvavel,
        })),
      };
    },
    diagnostico(codigo) {
      const g = api.achar(codigo);
      if (!g) return null;
      const { risco, causas, causaProvavel } = g.avaliacao, provavel = maisProvavel(causas);
      const e = EFEITOS[provavel], antes = g.dias.slice(-15, -8), media = (n) => { const v = antes.map((d) => d[n]).filter((x) => x != null); return v.reduce((a, b) => a + b, 0) / v.length; };
      const medida = (nome, campo, tamanho) => {
        const agora = g.dias.at(-1)[campo];
        if (agora == null) return { medida: nome, peso: 0, observacao: "Sem medição neste galinheiro." };
        const dif = Math.round((agora / media(campo) - 1) * 100);
        return { medida: nome, peso: arredonda(risco * Math.min(0.7, Math.abs(tamanho) * 1.3), 3), observacao: dif === 0 ? "Igual ao normal do galinheiro." : `${Math.abs(dif)}% ${dif < 0 ? "abaixo" : "acima"} do normal do galinheiro.` };
      };
      const contribuicoes = [medida("Água", "aguaL", e.agua), medida("Ração", "racaoKg", e.racao), medida("Produção", "ovos", e.ovos), medida("Mortes", "mortas", e.mortes / 20), medida("Temperatura", "tmax", provavel === "calor" ? 0.4 : 0.02)];
      return {
        galinheiro: codigo, dia, risco, limiar: LIMIAR, causaProvavel, causas, contribuicoes: contribuicoes.sort((a, b) => b.peso - a.peso),
        oQueConferir: risco >= LIMIAR / 2 ? CONFERIR[provavel] : [],
        explicacao: risco >= LIMIAR ? `O ${codigo} saiu do normal dele. O que mais pesou foi: ${contribuicoes[0].observacao.toLowerCase()} O desenho dos últimos dias parece com ${NOME[provavel]}.` : `O ${codigo} está dentro do normal dele nos últimos 28 dias.`,
      };
    },
    previsao(codigo) {
      const g = api.achar(codigo);
      if (!g) return null;
      const base = producao3d(g, g.dias.length - 1) ?? 90, desce = g.avaliacao.risco * 1.1;
      return {
        galinheiro: codigo, base: dia,
        pontos: [1, 2, 3, 4, 5, 6, 7].map((h) => { const p50 = base - desce * Math.min(h, 5) + (g.avaliacao.risco < 0.3 ? 0 : 0.2 * h); const abre = 1.4 + 0.75 * h; return { dia: somaDias(dia, h), p10: p50 - abre * 1.15, p50, p90: Math.min(100, p50 + abre * 0.85) }; }),
      };
    },
  };
  while (dia < hoje) api.avancar();
  for (const a of alertas) if (a.fechadoEm) a.retorno = { confirmado: true, causaReal: a.causa, observacao: null, autor: "Dono", quando: `${a.fechadoEm}T11:20:00Z` };
  return api;
}

/** Números inventados no formato do modelo.json. A tela tem de mostrar também onde a rede perde. */
// Números inventados, com o formato e as proporções que o modelo.json costuma ter. Nada aqui é resultado do projeto.
export const MODELO = {
  versao: "de mentira, para teste", treinadoEm: "2026-12-24T18:00:00Z", dias: 28, horizonte: 7,
  canais: ["ovos", "sujos", "mortas", "racao_kg", "agua_l", "tmax", "tmin", "aves_vivas", "semana", "esperado"], classes: CAUSAS, limiar: LIMIAR,
  metricas: {
    dados: "simulados",
    deteccao: [
      { conjunto: "teste", sistema: "rede", incidentes: 412, detectados: 317, recall: 0.769, recallIc: [0.728, 0.809], atrasoMediano: 2, episodiosFalsosPor100Dias: 0.82, causaCerta: 0.71 },
      { conjunto: "teste", sistema: "rede, limiar baixo", incidentes: 412, detectados: 371, recall: 0.9, recallIc: [0.87, 0.928], atrasoMediano: 1, episodiosFalsosPor100Dias: 4.31, causaCerta: 0.64 },
      { conjunto: "teste", sistema: "regras", incidentes: 412, detectados: 315, recall: 0.765, recallIc: [0.722, 0.804], atrasoMediano: 4, episodiosFalsosPor100Dias: 4.4, causaCerta: 0.38 },
      { conjunto: "teste_alterado", sistema: "rede", incidentes: 398, detectados: 251, recall: 0.631, recallIc: [0.578, 0.684], atrasoMediano: 3, episodiosFalsosPor100Dias: 1.94, causaCerta: 0.58 },
      { conjunto: "teste_alterado", sistema: "rede, limiar baixo", incidentes: 398, detectados: 314, recall: 0.789, recallIc: [0.744, 0.831], atrasoMediano: 2, episodiosFalsosPor100Dias: 6.12, causaCerta: 0.52 },
      { conjunto: "teste_alterado", sistema: "regras", incidentes: 398, detectados: 263, recall: 0.661, recallIc: [0.609, 0.712], atrasoMediano: 4, episodiosFalsosPor100Dias: 5.03, causaCerta: 0.35 },
    ],
    porCausa: ["agua", "calor", "doenca", "racao", "luz", "acaro"].flatMap((causa, i) => ["teste", "teste_alterado"].flatMap((conjunto) => {
      const q = conjunto === "teste" ? 1 : 0.84, n = [82, 74, 66, 71, 60, 59][i];
      return [
        { conjunto, sistema: "rede", causa, incidentes: n, recall: [0.91, 0.86, 0.84, 0.72, 0.66, 0.49][i] * q, atrasoMediano: [1, 1, 3, 3, 4, 11][i] + (q < 1 ? 1 : 0) },
        { conjunto, sistema: "regras", causa, incidentes: n, recall: [0.8, 0.9, 0.55, 0.47, 0.31, 0.12][i] * (q < 1 ? 0.95 : 1), atrasoMediano: [1, 0, 6, 5, 6, null][i] },
      ];
    })),
    previsao: [
      { conjunto: "teste", sistema: "rede", mae: 2.31, cobertura80: 0.79 }, { conjunto: "teste", sistema: "persistencia", mae: 2.94, cobertura80: null }, { conjunto: "teste", sistema: "guia", mae: 4.62, cobertura80: null },
      { conjunto: "teste_alterado", sistema: "rede", mae: 3.05, cobertura80: 0.71 }, { conjunto: "teste_alterado", sistema: "persistencia", mae: 3.12, cobertura80: null }, { conjunto: "teste_alterado", sistema: "guia", mae: 5.4, cobertura80: null },
    ],
    confusao: { conjunto: "teste", classes: ["agua", "calor", "doenca", "racao", "luz", "acaro"], matriz: [[61, 1, 5, 7, 1, 0], [2, 58, 3, 1, 0, 0], [6, 2, 38, 7, 1, 1], [4, 0, 6, 34, 5, 2], [0, 0, 2, 7, 28, 3], [0, 0, 2, 4, 10, 13]] },
  },
};
