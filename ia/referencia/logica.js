// Contas do sistema da granja. Este arquivo não mexe na tela: só recebe dados e devolve números.
(function (raiz) {
  // Na ordem em que os galinheiros ficam na granja: B em cima, A embaixo, do 1 ao 9.
  const de1a9 = (letra) => [1, 2, 3, 4, 5, 6, 7, 8, 9].map((n) => letra + n);
  const BLOCOS = [
    { nome: "Bloco B", locais: de1a9("B") },
    { nome: "Bloco A", locais: de1a9("A") },
    { nome: "Bloco C", locais: ["C1", "C2"] },
    { nome: "Pinteiros", locais: ["P1", "P2", "P3"] },
  ];
  const PINTEIROS = BLOCOS[3].locais;
  const GALINHEIROS = BLOCOS.slice(0, 3).flatMap((b) => b.locais);
  const LOCAIS = [...GALINHEIROS, ...PINTEIROS];
  // Tudo é contado em caixas. Só existem dois montes: comercial, que vai para a venda, e sujo, que é todo o resto.
  const CAIXA = 360;
  const TIPOS = [{ id: "comercial", nome: "Comercial" }, { id: "sujo", nome: "Sujo" }];

  // Limites iniciais dos avisos. Podem ser mudados em Ajustes.
  const LIMITES = { queda: 3, mortalidade: 0.1, racao: 10, agua: 15, ruins: 5, calor: 32, curva: 5 };

  const TRATOS = ["Vacina", "Remédio", "Vermífugo", "Vitamina", "Ácaro e piolho", "Moscas", "Ratos", "Limpeza e desinfecção"];
  const PROBLEMAS = ["Aves doentes", "Calor", "Água", "Ração", "Energia", "Equipamento", "Pragas", "Estrutura", "Aves soltas ou fugidas", "Outro"];

  // Papéis que a fiscalização costuma pedir. Quais valem para esta granja, quem confirma é o responsável técnico.
  const DOCUMENTOS = [["Cadastro ou registro na IDARON", "IDARON"], ["Responsável técnico (ART)", "CRMV"], ["Inspeção dos ovos (SIM, SIE ou SIF)", "Prefeitura, IDARON ou MAPA"], ["Licença ambiental", "SEDAM ou prefeitura"], ["Outorga da água do poço", "SEDAM"], ["Análise da água", "Laboratório"]];

  // Postura é o nome técnico; na tela aparece "produção": quantos ovos saíram para cada 100 galinhas no dia.
  // Postura esperada (%), mínimo e máximo por semana de vida, dos guias da Hy-Line.
  const CURVAS = {
    vermelha: {
      nome: "Vermelha (guia Hy-Line Brown)",
      pontos: [[18, 6.7, 7], [19, 24, 25.2], [20, 52.5, 55], [21, 75.9, 79.6], [22, 87, 91.2], [23, 90.9, 95.1],
        [24, 92.4, 97], [26, 93.6, 98.5], [30, 93.3, 98.2], [35, 92.7, 97.8], [40, 91.9, 97.2], [45, 91.1, 96.5],
        [50, 90, 95.6], [55, 88.8, 94.5], [60, 87.4, 93.2], [65, 85.4, 91.5], [70, 83.6, 89.8], [75, 81.7, 88.1],
        [80, 79.7, 86.1], [85, 77.6, 84.1], [90, 75.4, 82]],
    },
    branca: {
      nome: "Branca (guia Hy-Line W-80)",
      pontos: [[19, 6.5, 6.7], [20, 42.5, 44.2], [21, 72.3, 75.3], [22, 81.8, 85.2], [23, 86.9, 90.5], [24, 89.8, 93.5],
        [26, 92.5, 96.3], [28, 93.9, 97.7], [31, 94.4, 98.2], [35, 94, 97.8], [40, 93.1, 96.9], [45, 92.2, 96],
        [50, 91.4, 95.1], [55, 90.6, 94.3], [60, 89.7, 93.4], [65, 88.9, 92.5], [70, 88.1, 91.7], [75, 86.9, 90.5],
        [80, 85.2, 88.7], [85, 83.5, 86.9], [90, 81.8, 85.2]],
    },
  };

  // Datas são textos "2026-12-22", no dia local.
  const iso = (d) => [d.getFullYear(), String(d.getMonth() + 1).padStart(2, "0"), String(d.getDate()).padStart(2, "0")].join("-");
  const data = (s) => { const [a, m, d] = s.split("-").map(Number); return new Date(a, m - 1, d, 12); };
  const somaDias = (s, n) => { const d = data(s); d.setDate(d.getDate() + n); return iso(d); };
  const diasEntre = (a, b) => Math.round((data(b) - data(a)) / 864e5);

  // Aceita "1.250", "45,5" e "45.5". Vazio vira null; texto inválido vira NaN.
  function numero(texto) {
    const t = String(texto ?? "").trim();
    if (!t) return null;
    if (!/^\d[\d.]*(,\d+)?$/.test(t)) return NaN;
    return Number(t.replace(/\.(?=\d{3}(\D|$))/g, "").replace(",", "."));
  }

  const fmt = (n, casas = 0) => n == null || !isFinite(n) ? "–"
    : n.toLocaleString("pt-BR", { minimumFractionDigits: casas, maximumFractionDigits: casas });

  const caixas = (ovos) => `${fmt(ovos / CAIXA, ovos % CAIXA ? 1 : 0)} cx`;

  const loteEm = (S, local, dia) => S.lotes.find((l) => l.local === local && l.inicio <= dia && (!l.fim || dia <= l.fim)) || null;
  const registro = (S, local, dia) => (S.dias[local] || {})[dia] || null;

  // Soma um campo dos dias do lote, da entrada até "ate" (sem incluir esse dia).
  function somaLote(S, lote, ate, campos) {
    let total = 0;
    for (const [dia, r] of Object.entries(S.dias[lote.local] || {})) {
      if (r && dia >= lote.inicio && dia < ate && (!lote.fim || dia <= lote.fim)) for (const c of campos) total += r[c] || 0;
    }
    return total;
  }

  // No galinheiro só existem dois montes: limpo (comercial) e sujo, que é todo o resto.
  function calcular(S, local, dia) {
    const lote = loteEm(S, local, dia), r = registro(S, local, dia);
    if (!lote) return { local, dia, lote: null, r };
    const aves = lote.aves - somaLote(S, lote, dia, ["mortas", "retiradas"]);
    const c = { local, dia, lote, r, aves, semana: lote.nasc ? Math.floor(diasEntre(lote.nasc, dia) / 7) : null };
    c.mortasTotal = somaLote(S, lote, somaDias(dia, 1), ["mortas"]);
    c.mortalidadeTotal = lote.aves ? (c.mortasTotal / lote.aves) * 100 : null;
    if (!r || aves <= 0) return c;
    if (r.ovos != null) c.postura = (r.ovos / aves) * 100;
    if (r.racao != null) c.gramas = (r.racao * 1000) / aves;
    if (r.agua != null) c.ml = (r.agua * 1000) / aves;
    if (r.racao != null && r.ovos) c.conversao = r.racao / (r.ovos / 12);
    if (r.mortas != null) c.mortalidade = (r.mortas / aves) * 100;
    if (r.ovos && r.sujos != null) c.ruins = (r.sujos / r.ovos) * 100;
    return c;
  }

  // Média dos últimos lançamentos do mesmo lote, antes do dia. Precisa de pelo menos 3.
  function media(S, local, dia, campo) {
    const lote = loteEm(S, local, dia), v = [];
    for (let i = 1; i <= 10 && v.length < 7; i++) {
      const d = somaDias(dia, -i);
      if (!lote || d < lote.inicio) break;
      const n = calcular(S, local, d)[campo];
      if (n != null) v.push(n);
    }
    return v.length >= 3 ? v.reduce((a, b) => a + b, 0) / v.length : null;
  }

  // Um galinheiro enche umas 8 caixas por dia, e o que sobra vai para a caixa do dia seguinte.
  // Por isso a postura de um dia só engana. Aqui ela é a soma dos últimos dias lançados.
  function tendencia(S, local, dia, n = 3) {
    const lote = loteEm(S, local, dia); let ovos = 0, aves = 0, dias = 0, desde = dia;
    for (let i = 0; lote && i < n + 3 && dias < n; i++) {
      const d = somaDias(dia, -i); if (d < lote.inicio) break;
      const c = calcular(S, local, d); if (c.postura == null) { if (!i) return null; continue; }
      ovos += c.r.ovos; aves += c.aves; dias++; desde = d;
    }
    return dias ? { v: (ovos / aves) * 100, dias, desde } : null;
  }
  // Tamanho do degrau na contagem do comercial: caixa inteira, meia caixa ou ovo a ovo.
  const degrau = (r) => { const c = r.ovos - (r.sujos || 0); return c % CAIXA === 0 ? CAIXA : c % (CAIXA / 2) === 0 ? CAIXA / 2 : 0; };

  function esperado(linhagem, semana) {
    const p = CURVAS[linhagem]?.pontos;
    if (!p || semana == null || semana < p[0][0] || semana > p.at(-1)[0]) return null;
    const i = p.findIndex((x) => x[0] >= semana);
    if (p[i][0] === semana) return { min: p[i][1], max: p[i][2] };
    const a = p[i - 1], b = p[i], f = (semana - a[0]) / (b[0] - a[0]);
    return { min: a[1] + (b[1] - a[1]) * f, max: a[2] + (b[2] - a[2]) * f };
  }

  // Mortes em 3 dias. 10% em até 72 horas é caso suspeito para o Ministério da Agricultura.
  function mortes72h(S, local, dia) {
    const ini = somaDias(dia, -2), lote = loteEm(S, local, dia);
    if (!lote) return 0;
    const desde = ini < lote.inicio ? lote.inicio : ini, aves = calcular(S, local, desde).aves;
    let m = 0;
    for (let d = desde; d <= dia; d = somaDias(d, 1)) m += registro(S, local, d)?.mortas || 0;
    return aves > 0 ? (m / aves) * 100 : 0;
  }

  // Carência: dias em que os ovos não podem ser vendidos por causa de um tratamento.
  const fimCarencia = (t) => t.carencia > 0 ? somaDias(t.fim || t.inicio, t.carencia) : null;
  function carencia(S, local, dia) {
    let ate = null;
    for (const t of S.trat) { const f = fimCarencia(t); if (f && t.locais.includes(local) && t.inicio <= dia && dia <= f && (!ate || f > ate)) ate = f; }
    return ate;
  }

  // Avisos de um galinheiro no dia. Nível 3 é emergência, 2 é urgente, 1 é atenção.
  function avisos(S, local, dia) {
    const L = { ...LIMITES, ...(S.cfg.limites || {}) }, c = calcular(S, local, dia), a = [];
    if (!c.lote || !c.r) return a;
    const add = (nivel, tipo, texto) => a.push({ local, nivel, tipo, texto });
    const m72 = mortes72h(S, local, dia);
    if (m72 >= 10) add(3, "emergencia", `${fmt(m72, 1)}% das aves morreram em 3 dias. Avise a IDARON agora: 0800 643 4337`);
    if (c.mortalidade >= L.mortalidade && c.r.mortas > 1) {
      add(c.mortalidade >= L.mortalidade * 3 ? 2 : 1, "mortes", `${fmt(c.r.mortas)} aves mortas no dia (${fmt(c.mortalidade, 2)}%)`);
    }
    // Contando por caixa, o aviso só vale quando a queda é maior do que uma caixa que ficou para o outro dia.
    const mp = media(S, local, dia, "postura"), passo = c.postura != null ? (degrau(c.r) / c.aves) * 100 : 0, t3 = c.postura != null ? tendencia(S, local, dia) : null;
    const t7 = t3 && tendencia(S, local, somaDias(t3.desde, -1), 7), noDia = mp - c.postura, aosPoucos = t7?.dias >= 3 && t3.dias === 3 ? t7.v - t3.v : 0;
    if (c.postura != null && mp != null && noDia >= Math.max(L.queda, passo * 1.5)) add(noDia >= L.queda * 2 ? 2 : 1, "postura", `Produção caiu de ${fmt(mp, 1)}% para ${fmt(c.postura, 1)}%`);
    else if (passo && aosPoucos >= Math.max(L.queda, passo * 0.6)) add(aosPoucos >= Math.max(L.queda * 2, passo) ? 2 : 1, "postura", `Produção caiu de ${fmt(t7.v, 1)}% para ${fmt(t3.v, 1)}% nos últimos 3 dias`);
    const mr = media(S, local, dia, "gramas");
    if (c.gramas != null && mr) {
      const dif = (c.gramas / mr - 1) * 100;
      if (Math.abs(dif) >= L.racao) add(1, dif < 0 ? "racaoMenos" : "racaoMais", `Ração ${dif < 0 ? "caiu" : "subiu"} ${fmt(Math.abs(dif))}%: ${fmt(c.gramas)} g por ave`);
    }
    const ma = media(S, local, dia, "ml");
    if (c.ml != null && ma) {
      const dif = (c.ml / ma - 1) * 100;
      if (Math.abs(dif) >= L.agua) add(1, dif < 0 ? "aguaMenos" : "aguaMais", `Água ${dif < 0 ? "caiu" : "subiu"} ${fmt(Math.abs(dif))}%: ${fmt(c.ml)} ml por ave`);
    }
    let ruins = c.ruins, quando = "";
    if (passo) {
      const s = { o: 0, r: 0, d: 0 };
      for (let i = 0; i < 7; i++) { const x = calcular(S, local, somaDias(dia, -i)); if (x.ruins != null) { s.o += x.r.ovos; s.r += x.r.sujos; s.d++; } }
      ruins = s.d >= 5 ? (s.r / s.o) * 100 : 0; quando = " na semana";
    }
    if (ruins >= L.ruins) add(1, "ruins", `${fmt(ruins, 1)}% dos ovos saíram sujos${quando}`);
    if (c.r.tmax >= L.calor) add(c.r.tmax >= 38 ? 2 : 1, "calor", `Calor: chegou a ${fmt(c.r.tmax, c.r.tmax % 1 ? 1 : 0)} °C`);
    const e = esperado(c.lote.linhagem, c.semana), pg = passo ? t3?.dias === 3 ? t3.v : null : c.postura;
    if (e && c.semana >= 22 && pg != null && e.min - pg >= L.curva && !a.some((x) => x.tipo === "postura")) {
      add(1, "guia", `Produção de ${fmt(pg, 1)}%, abaixo do guia para ${c.semana} semanas (${fmt(e.min)}% a ${fmt(e.max)}%)`);
    }
    return a;
  }

  // O que conferir no galinheiro, do mais provável e rápido para o mais demorado.
  // São regras simples: junta os avisos do dia e põe na frente a causa que explica mais coisas.
  const CONFERIR = {
    agua: "Água: veja se chega até o fim de todas as linhas e se há bico entupido ou vazando.",
    vazamento: "Água: procure vazamento e veja se as fezes estão moles.",
    calor: "Calor: confira ventiladores, cortinas e nebulização. Deixe água fresca e dê a ração nas horas mais frescas.",
    racao: "Ração: veja se faltou no comedouro, se mudou a fórmula ou se há cheiro de mofo ou umidade.",
    sobra: "Ração: confira a pesagem e procure ração caindo fora do comedouro.",
    luz: "Luz: veja se queimou lâmpada, faltou energia ou o relógio das luzes desregulou.",
    praga: "Ácaro e piolho: olhe as penas perto da cloaca de algumas aves e as frestas das gaiolas.",
    idade: "Idade: lote velho ou em muda de penas bota menos. Compare com a idade do lote.",
    sinais: "Aves: procure aves quietas, com falta de ar, diarreia ou crista roxa. Separe as mortas e anote em que parte estavam.",
    sujos: "Olhe o monte dos sujos: se é sujeira, limpe o aparador e as gaiolas e veja se as fezes estão moles.",
    batida: "Se é ovo trincado: procure batida no aparador e na coleta, e colha mais vezes por dia.",
    casca: "Se é casca fina ou torta: pode ser calor, falta de cálcio, idade ou doença. Mostre alguns ao veterinário.",
    vet: "Chame o veterinário hoje e conte estes números.",
    idaron: "Avise a IDARON (0800 643 4337), isole o galinheiro e não mexa nas aves mortas.",
  };
  function conferir(S, local, dia) {
    const av = avisos(S, local, dia), t = new Set(av.map((a) => a.tipo)), p = [];
    if (!av.length) return [];
    const por = (...x) => { for (const y of x) if (!p.includes(y)) p.push(y); };
    if (t.has("emergencia")) por("idaron", "vet");
    if (t.has("mortes")) por("sinais");
    if (t.has("aguaMenos")) por("agua");
    if (t.has("calor")) por("calor");
    if (t.has("racaoMenos")) por("agua", "racao");
    if (t.has("aguaMais")) por("vazamento", "calor");
    if (t.has("racaoMais")) por("sobra");
    if (t.has("postura")) por("agua", "racao", "luz", "calor", "praga");
    if (t.has("guia")) por("idade", "praga", "racao", "luz");
    if (t.has("ruins")) por("sujos", "batida", "casca");
    if (av.some((a) => a.nivel >= 2)) por("vet");
    return p.map((x) => CONFERIR[x]);
  }

  // Totais do dia. A postura usa só os galinheiros que já lançaram ovos.
  // "leve" pula os avisos, que são a parte demorada. Serve para gráficos e planilhas.
  function resumo(S, dia, leve, locais = GALINHEIROS) {
    const t = { dia, ovos: 0, ruins: 0, mortas: 0, racao: 0, aves: 0, comLote: 0, lancados: 0, faltam: [], avisos: [] };
    let avesOvos = 0, avesRacao = 0, racaoOvos = 0, ovosRacao = 0;
    for (const g of locais) {
      const c = calcular(S, g, dia);
      if (!c.lote) continue;
      t.comLote++; t.aves += c.aves;
      if (!c.r) { t.faltam.push(g); continue; }
      t.lancados++;
      t.ovos += c.r.ovos || 0; t.ruins += c.r.sujos || 0; t.mortas += c.r.mortas || 0; t.racao += c.r.racao || 0;
      if (c.r.ovos != null) avesOvos += c.aves;
      if (c.r.racao != null) avesRacao += c.aves;
      if (c.r.racao != null && c.r.ovos) { racaoOvos += c.r.racao; ovosRacao += c.r.ovos; }
      if (!leve) t.avisos.push(...avisos(S, g, dia));
    }
    if (!leve) for (const p of PINTEIROS) t.avisos.push(...avisos(S, p, dia));
    if (t.ovos) t.ruinsPct = (t.ruins / t.ovos) * 100;
    t.avesOvos = avesOvos;
    if (avesOvos) t.postura = (t.ovos / avesOvos) * 100;
    if (avesRacao) t.gramas = (t.racao * 1000) / avesRacao;
    if (ovosRacao) t.conversao = racaoOvos / (ovosRacao / 12);
    if (t.conversao && S.cfg.precoRacao) t.custoDuzia = t.conversao * S.cfg.precoRacao;
    t.avisos.sort((a, b) => b.nivel - a.nivel);
    return t;
  }

  // A mesma média de 3 dias, para a granja ou para uma lista de galinheiros.
  function tendenciaGranja(S, dia, locais) {
    let ovos = 0, aves = 0;
    for (let i = 0; i < 3; i++) { const t = resumo(S, somaDias(dia, -i), true, locais); if (!t.avesOvos) { if (!i) return null; continue; } ovos += t.ovos; aves += t.avesOvos; }
    return (ovos / aves) * 100;
  }

  function mediaGranja(S, dia, campo) {
    const v = [];
    for (let i = 1; i <= 7; i++) { const n = resumo(S, somaDias(dia, -i), true)[campo]; if (n != null) v.push(n); }
    return v.length >= 3 ? v.reduce((a, b) => a + b, 0) / v.length : null;
  }

  function ultimoDia(S, hoje) {
    let u = null;
    for (const g of GALINHEIROS) for (const [d, r] of Object.entries(S.dias[g] || {})) if (r && d <= hoje && (!u || d > u)) u = d;
    return u;
  }

  // Uma medida por dia, para o gráfico. "local" pode ser "granja" ou uma lista de galinheiros.
  function serie(S, local, fim, n, medida) {
    const pts = [];
    for (let i = 0; i < n; i++) {
      const dia = somaDias(fim, i - n + 1), g = local === "granja" || Array.isArray(local), c = g ? resumo(S, dia, true, g && local !== "granja" ? local : undefined) : calcular(S, local, dia), tem = g ? c.lancados : c.r;
      const v = !tem ? null : { postura: g ? tendenciaGranja(S, dia, local === "granja" ? undefined : local) : tendencia(S, local, dia)?.v, caixas: g ? c.ovos / CAIXA : c.r.ovos == null ? null : c.r.ovos / CAIXA, sujos: g ? c.ruinsPct : c.ruins, mortas: g ? c.mortas : c.r.mortas, gramas: c.gramas }[medida];
      if (v != null) pts.push({ i, dia, v });
    }
    return pts;
  }

  // Escala do gráfico: começo, fim e passo em números redondos.
  function escala(ys, vaoMinimo, doZero) {
    const alto = Math.max(...ys), baixo = doZero ? 0 : Math.min(...ys), vao = Math.max(alto - baixo, vaoMinimo);
    const passo = [1, 2, 5, 10, 20, 50, 100, 200, 500, 1000, 2000, 5000].find((p) => vao / p <= 4) || 10000, a = Math.max(0, Math.floor(baixo / passo) * passo);
    return { a, b: Math.max(a + passo * 2, Math.ceil(alto / passo) * passo), passo };
  }

  const somaTipos = (o) => TIPOS.reduce((s, t) => s + ((o && o[t.id]) || 0), 0);
  // Estoque de ovos: a última contagem, mais o que foi colhido, menos o que saiu nas cargas.
  function estoque(S) {
    const ini = S.cfg.ovosContados, desde = ini?.data || "", e = { comercial: ini?.comercial || 0, sujo: ini?.sujo || 0 };
    for (const l of GALINHEIROS) for (const [d, r] of Object.entries(S.dias[l] || {})) if (r?.ovos && d >= desde) { e.sujo += r.sujos || 0; e.comercial += r.ovos - (r.sujos || 0); }
    for (const c of S.cargas) if (c.data >= desde) for (const t of TIPOS) e[t.id] -= c[t.id] || 0;
    return e;
  }

  // Ração: o que havia na contagem, mais o que chegou, menos o que foi lançado nos galinheiros.
  function racao(S, hoje) {
    const ini = S.cfg.racaoInicial;
    if (!ini) return null;
    let kg = ini.kg, recente = 0;
    for (const c of S.rac) if (c.data >= ini.data) kg += c.kg;
    const dias = new Set();
    for (const l of LOCAIS) for (const [d, r] of Object.entries(S.dias[l] || {})) {
      if (!r?.racao || d < ini.data) continue;
      kg -= r.racao;
      if (d > somaDias(hoje, -8) && d < hoje) { recente += r.racao; dias.add(d); }
    }
    const porDia = dias.size ? recente / dias.size : null;
    return { kg, porDia, dias: porDia ? Math.floor(kg / porDia) : null };
  }

  // Compara os galinheiros em um período, do pior para o melhor.
  function periodo(S, fim, n) {
    const linhas = [], { precoCaixa: pc, precoSujo: ps, precoRacao: pr } = S.cfg;
    for (const l of GALINHEIROS) {
      const x = { local: l, ovos: 0, ruins: 0, mortas: 0, racao: 0, dias: 0, avesDia: 0, avesRacao: 0 };
      let racaoKg = 0, ovosRacao = 0, sujosRacao = 0, ovosRuins = 0;
      for (let i = 0; i < n; i++) {
        const c = calcular(S, l, somaDias(fim, -i));
        if (!c.lote || !c.r) continue;
        x.dias++; x.mortas += c.r.mortas || 0; x.aves ??= c.aves;
        if (c.r.ovos != null) { x.ovos += c.r.ovos; x.avesDia += c.aves; }
        if (c.r.racao != null) { x.racao += c.r.racao; x.avesRacao += c.aves; }
        if (c.ruins != null) { x.ruins += c.r.sujos; ovosRuins += c.r.ovos; }
        if (c.conversao) { racaoKg += c.r.racao; ovosRacao += c.r.ovos; sujosRacao += c.r.sujos || 0; }
      }
      if (!x.dias) continue;
      x.postura = x.avesDia ? (x.ovos / x.avesDia) * 100 : null;
      x.ruinsPct = ovosRuins ? (x.ruins / ovosRuins) * 100 : null;
      x.conversao = ovosRacao ? racaoKg / (ovosRacao / 12) : null;
      // Dinheiro só nos dias que têm ovos e ração lançados, para a conta não ficar torta.
      if (ovosRacao && pc && pr) {
        x.venda = ((ovosRacao - sujosRacao) * pc + sujosRacao * (ps || 0)) / CAIXA;
        x.custo = racaoKg * pr; x.sobra = x.venda - x.custo;
      }
      linhas.push(x);
    }
    return linhas.sort((a, b) => (a.postura ?? 999) - (b.postura ?? 999));
  }

  const dias = (n) => `${n} dia${n === 1 ? "" : "s"}`;
  const vencida = (c, hoje) => !!(c.valor && !c.pago && c.vence && c.vence < hoje);
  const meio = (v) => { const x = v.filter((n) => n != null).sort((a, b) => a - b), i = x.length >> 1; return !x.length ? null : x.length % 2 ? x[i] : (x[i - 1] + x[i]) / 2; };
  const lista = (v) => v.length < 2 ? v.join("") : `${v.slice(0, -1).join(", ")} e ${v.at(-1)}`;

  // O que os números dizem: compara o período com o anterior, com o guia da linhagem e com os outros galinheiros.
  // Cada item traz a conclusão (titulo), os números que provam (provas) e o que dá para fazer (faca).
  function decisoes(S, fim, n) {
    const L = { ...LIMITES, ...(S.cfg.limites || {}) }, { precoCaixa: pc, precoSujo: ps, precoRacao: pr } = S.cfg, agora = periodo(S, fim, n), antes = Object.fromEntries(periodo(S, somaDias(fim, -n), n).map((x) => [x.local, x])), r = [];
    const vale = (caixas) => pc && caixas > 0 ? `, uns R$ ${fmt(caixas * pc * 7)} por semana` : "";
    // Só compara com o período anterior quem tem dias suficientes nos dois.
    const pares = agora.filter((x) => x.avesDia && antes[x.local]?.avesDia && x.dias >= Math.min(3, n) && antes[x.local].dias >= Math.min(3, n)).map((x) => { const y = antes[x.local], aves = x.avesDia / x.dias; return { x, y, dif: x.postura - y.postura, ovos: ((x.postura - y.postura) / 100) * aves }; });
    const soma = (v, c) => v.reduce((t, x) => t + (x[c] || 0), 0), px = pares.map((p) => p.x), py = pares.map((p) => p.y);
    const sujoComum = meio(agora.map((x) => x.ruinsPct)), convComum = meio(agora.map((x) => x.conversao)), mortasTudo = soma(agora, "mortas"), morteComum = meio(agora.filter((x) => x.avesDia).map((x) => x.mortas / x.avesDia));

    if (pares.length) {
      const a = (soma(px, "ovos") / soma(px, "avesDia")) * 100, b = (soma(py, "ovos") / soma(py, "avesDia")) * 100, d = a - b, cx = Math.abs(soma(pares, "ovos")) / CAIXA;
      if (Math.abs(d) >= 0.5) {
        const lado = pares.filter((p) => Math.sign(p.ovos) === Math.sign(d)).sort((p, q) => Math.abs(q.ovos) - Math.abs(p.ovos)), tudo = Math.abs(soma(lado, "ovos")), poucos = [];
        for (const p of lado) { if (Math.abs(soma(poucos, "ovos")) >= tudo * 0.6) break; poucos.push(p); }
        const junto = poucos.length > 3, nomes = lista(poucos.map((p) => p.x.local));
        r.push({ local: "", nivel: d < 0 ? 2 : 0, titulo: `A produção da granja ${d < 0 ? "caiu" : "subiu"} ${fmt(Math.abs(d), 1)} ponto${Math.abs(d) < 2 ? "" : "s"}`,
          provas: [`De ${fmt(b, 1)}% para ${fmt(a, 1)}%, comparando com os ${dias(n)} anteriores. São ${fmt(cx, 1)} caixas ${d < 0 ? "a menos" : "a mais"} por dia${d < 0 ? vale(cx) : ""}.`, junto ? "A mudança está espalhada por vários galinheiros." : `A maior parte vem do ${nomes}.`],
          faca: d > 0 ? "" : junto ? "Procure algo em comum: ração, água, energia ou calor." : `Comece pelo ${poucos[0].x.local}.`, ir: junto || d > 0 ? "" : "g-" + poucos[0].x.local });
      }
    }
    for (const x of agora) {
      const c = calcular(S, x.local, fim), e = c.lote && esperado(c.lote.linhagem, c.semana), aves = x.avesDia / (x.dias || 1), provas = [], causas = [];
      let perda = 0, sujo = 0;
      if (e && c.semana >= 22 && x.postura != null && e.min - x.postura >= L.curva) {
        perda = ((e.min - x.postura) / 100) * aves / CAIXA; causas.push("producao");
        provas.push(`Produção de ${fmt(x.postura, 1)}% com ${c.semana} semanas. O guia da linhagem diz ${fmt(e.min)}% a ${fmt(e.max)}%.`);
      }
      const p = pares.find((q) => q.x === x);
      // Uma caixa que ficou para o dia seguinte mexe na média; a queda precisa ser maior do que isso.
      if (p && p.dif <= -(L.queda + (CAIXA / x.avesDia) * 50)) {
        if (!perda) perda = -p.ovos / CAIXA;
        causas.push("queda"); provas.push(`Caiu de ${fmt(p.y.postura, 1)}% para ${fmt(x.postura, 1)}% em relação ao período anterior.`);
      }
      if (x.ruinsPct >= L.ruins && x.ruinsPct - sujoComum >= 2) {
        sujo = ((x.ruinsPct - sujoComum) / 100) * (x.ovos / x.dias) / CAIXA; causas.push("sujo");
        provas.push(`${fmt(x.ruinsPct, 1)}% dos ovos saem sujos. O comum na granja é ${fmt(sujoComum, 1)}%.`);
      }
      if (x.mortas >= 5 && x.avesDia && x.mortas / x.avesDia >= Math.max(morteComum * 2.5, 0.0003)) { causas.push("mortes"); provas.push(`Teve ${fmt(x.mortas)} das ${fmt(mortasTudo)} mortes da granja no período.`); }
      if (causas.length && p && !causas.includes("queda") && p.dif <= -1.5) { perda ||= -p.ovos / CAIXA; provas.push(`A produção também caiu, de ${fmt(p.y.postura, 1)}% para ${fmt(x.postura, 1)}%.`); }
      if (x.conversao && convComum && x.conversao / convComum >= 1.1) provas.push(`Gasta ${fmt(x.conversao, 2)} kg de ração por dúzia. O comum é ${fmt(convComum, 2)} kg.`);
      if (x.sobra != null && x.sobra < 0) { causas.push("prejuizo"); provas.push("Os ovos dele não pagam nem a ração."); }
      if (!causas.length) continue;
      const custa = pc ? (perda * pc + sujo * (pc - (ps || 0))) * 7 : 0;
      r.push({ local: x.local, nivel: causas.includes("mortes") || causas.includes("prejuizo") || perda >= 1 ? 2 : 1, custa, perda, provas,
        titulo: causas[0] === "mortes" ? `${x.local}: mortes acima dos outros` : perda ? `${x.local}: perto de ${fmt(perda, 1)} caixa${perda < 1.95 ? "" : "s"} a menos por dia` : causas[0] === "sujo" ? `${x.local}: ovo sujo demais` : `${x.local}: gasta mais do que rende`,
        faca: causas.includes("mortes") ? "Chame o veterinário e mostre estes números." : causas.includes("prejuizo") ? "Veja com o técnico se ainda vale segurar este lote." : perda ? "Abra o galinheiro e siga a lista do que conferir." : "Olhe o aparador, as gaiolas e se as fezes estão moles.", ir: "g-" + x.local });
    }
    // Lote no fim da vida: dá tempo de planejar a troca com as aves dos pinteiros.
    const velhos = agora.map((x) => calcular(S, x.local, fim)).filter((c) => c.semana >= 80), novas = PINTEIROS.map((l) => calcular(S, l, fim)).filter((c) => c.lote && c.semana != null);
    if (velhos.length) r.push({ local: "", nivel: 0.5, titulo: `Planeje a troca: ${lista(velhos.map((c) => c.local))}`, provas: [`${velhos.length > 1 ? "Já passaram" : "Já passou"} de 80 semanas de vida (${velhos.map((c) => `${c.local} tem ${c.semana}`).join(", ")}).`, ...(novas.length ? [`Nos pinteiros: ${novas.map((c) => `${c.local} com ${c.semana} semanas`).join(", ")}.`] : [])], faca: "Compare a sobra destes lotes com a dos outros antes de decidir.", ir: "" });
    return r.sort((a, b) => b.nivel - a.nivel || !!a.local - !!b.local || (b.custa || 0) - (a.custa || 0) || (b.perda || 0) - (a.perda || 0));
  }

  // Chamados: em que pé está cada um e como o mesmo problema foi resolvido da última vez.
  const situacao = (o) => o.resolvido ? "resolvido" : o.andamento ? "andamento" : "aberto";
  const solucoes = (S, tipo) => S.oco.filter((o) => o.tipo === tipo && o.resolvido && o.solucao).slice(0, 3);

  // Quem compra: caixas, preço médio e o que falta receber.
  function clientes(S, fim, n) {
    const ini = somaDias(fim, 1 - n), m = {};
    for (const c of S.cargas) {
      const nome = c.cliente || c.cidade; if (!nome) continue;
      const x = m[nome] ??= { nome, cargas: 0, caixas: 0, valor: 0, caixasPagas: 0, receber: 0 };
      if (c.valor && !c.pago) x.receber += c.valor;
      if (c.data < ini || c.data > fim) continue;
      const cx = somaTipos(c) / CAIXA; x.cargas++; x.caixas += cx; x.valor += c.valor || 0; if (c.valor) x.caixasPagas += cx;
    }
    return Object.values(m).filter((x) => x.cargas || x.receber).map((x) => ({ ...x, preco: x.caixasPagas ? x.valor / x.caixasPagas : null })).sort((a, b) => b.caixas - a.caixas);
  }

  // O que o fiscal costuma olhar e o próprio sistema já sabe responder.
  function fiscal(S, hoje) {
    const r = [], add = (ok, texto, ir) => r.push({ ok, texto, ir }), mes = somaDias(hoje, -30), ano = somaDias(hoje, -365);
    const agua = [...S.tar.filter((t) => /água/i.test(t.titulo) && /an[aá]lise/i.test(t.titulo)).map((t) => t.ultimo || t.feito)].filter(Boolean).sort().at(-1);
    add(agua >= ano, agua ? `Análise da água: a última foi em ${br(agua)}` : "Análise da água: nenhuma marcada como feita", "tarefas");
    const vis = S.vis.filter((v) => v.data >= mes), sem = vis.filter((v) => v.placa && !v.desinfetado).length;
    add(vis.length > 0 && !sem, vis.length ? `Visitas: ${vis.length} em 30 dias${sem ? `, ${sem} com veículo sem desinfecção marcada` : ""}` : "Visitas: nenhuma anotada em 30 dias", "visitas");
    const falta = S.trat.filter((t) => t.carencia == null && t.tipo !== "Limpeza e desinfecção").length;
    add(!falta, falta ? `Tratamentos: ${falta} sem carência informada` : `Tratamentos: ${S.trat.length} anotado${S.trat.length === 1 ? "" : "s"}, todos com carência`, "tratamentos");
    const praga = S.trat.filter((t) => ["Ratos", "Moscas", "Ácaro e piolho"].includes(t.tipo)).map((t) => t.fim || t.inicio).concat(S.tar.filter((t) => /rato|praga|mosca/i.test(t.titulo)).map((t) => t.ultimo || t.feito)).filter(Boolean).sort().at(-1);
    add(praga >= mes, praga ? `Controle de pragas: o último foi em ${br(praga)}` : "Controle de pragas: nada anotado", "tarefas");
    const venc = S.doc.filter((d) => d.vence && d.vence < hoje);
    add(S.doc.length > 0 && !venc.length, !S.doc.length ? "Documentos: nenhum guardado aqui ainda" : venc.length ? `Documentos: ${venc.length} vencido${venc.length > 1 ? "s" : ""}` : `Documentos: ${S.doc.length} guardado${S.doc.length > 1 ? "s" : ""}, nenhum vencido`, "fiscalizacao");
    return r;
  }

  // Tudo o que pede atenção, em uma lista só. "ir" é a tela que resolve.
  function pendencias(S, dia, hoje) {
    const p = [], t = resumo(S, dia);
    for (const a of t.avisos) p.push({ ...a, ir: "g-" + a.local });
    // Queda em vários ao mesmo tempo costuma ter uma causa só, fora do galinheiro.
    const juntos = t.avisos.filter((a) => a.tipo === "postura").map((a) => a.local);
    if (juntos.length >= 3) p.push({ local: "", nivel: 2, texto: `A produção caiu em ${juntos.length} galinheiros no mesmo dia (${juntos.join(", ")}). Procure algo em comum: ração, água, energia ou calor`, ir: "analise" });
    for (const o of S.oco) if (!o.resolvido) p.push({ local: o.local, nivel: o.urgencia, texto: `${o.tipo}: ${o.texto || "sem descrição"}`, ir: "chamados" });
    for (const l of LOCAIS) { const f = carencia(S, l, hoje); if (f) p.push({ local: l, nivel: 2, texto: `Não vender os ovos até ${br(f)} (carência)`, ir: "tratamentos" }); }
    for (const x of S.tar) if (!x.feito && x.data <= hoje) { const n = diasEntre(x.data, hoje); p.push({ local: x.local, nivel: n > 7 ? 2 : 1, texto: x.titulo + (n ? `, atrasado ${n} dia${n > 1 ? "s" : ""}` : ", para hoje"), ir: "tarefas" }); }
    for (const x of S.doc) { const n = x.vence ? diasEntre(hoje, x.vence) : 99; if (n <= 30) p.push({ local: "", nivel: n <= 7 ? 2 : 1, texto: `${x.nome} ${n < 0 ? `venceu há ${dias(-n)}` : n ? `vence em ${dias(n)}` : "vence hoje"}`, ir: "fiscalizacao" }); }
    for (const x of S.cargas) if (vencida(x, hoje)) p.push({ local: "", nivel: 1, texto: `${x.cliente || x.cidade || "Carga"}: R$ ${fmt(x.valor, 2)} venceu há ${dias(diasEntre(x.vence, hoje))}`, ir: "cargas" });
    const r = racao(S, hoje);
    if (r?.dias != null && r.dias <= 5) p.push({ local: "", nivel: r.dias <= 2 ? 2 : 1, texto: r.kg <= 0 ? "Pela conta, a ração acabou. Confira o estoque" : r.dias < 1 ? "Pela conta, a ração acaba hoje" : `Ração para mais ${r.dias} dia${r.dias === 1 ? "" : "s"}`, ir: "racao" });
    return p.sort((a, b) => b.nivel - a.nivel);
  }

  const br = (s) => s.split("-").reverse().join("/");

  function textoResumo(S, dia) {
    const t = resumo(S, dia), l = [`*Granja, ${br(dia)}*`, `Ovos: ${fmt(t.ovos)} (${caixas(t.ovos)})`];
    if (t.postura != null) l.push(`Produção (média de 3 dias): ${fmt(tendenciaGranja(S, dia), 1)}%`);
    l.push(`Sujos: ${fmt(t.ruins)}${t.ruinsPct != null ? ` (${fmt(t.ruinsPct, 1)}%)` : ""}`, `Aves mortas: ${fmt(t.mortas)}`);
    if (t.gramas != null) l.push(`Ração: ${fmt(t.racao)} kg (${fmt(t.gramas)} g por ave)`);
    if (t.custoDuzia) l.push(`Custo de ração por dúzia: R$ ${fmt(t.custoDuzia, 2)}`);
    l.push(`Lançados: ${t.lancados} de ${t.comLote} galinheiros`);
    if (t.faltam.length) l.push(`Faltam: ${t.faltam.join(", ")}`);
    if (t.avisos.length) l.push("", "*Atenção*", ...t.avisos.map((a) => `${a.local}: ${a.texto}`));
    return l.join("\n");
  }

  // Para a comparação. O que é pior depende da medida: pouca produção é ruim, muita morte também.
  const MENOS_E_MELHOR = ["ruinsPct", "mortas", "conversao"];
  function ordenar(lista, medida, melhor) {
    if (medida === "local") return [...lista].sort((a, b) => (a.local < b.local ? -1 : 1));
    const lado = MENOS_E_MELHOR.includes(medida) === !!melhor ? 1 : -1;
    return [...lista].sort((a, b) => a[medida] == null ? 1 : b[medida] == null ? -1 : (a[medida] - b[medida]) * lado); // sem número fica no fim
  }

  // ---------- Mensagens para o WhatsApp ----------
  const linhaChamado = (o) => `${o.local || "Granja"}: ${o.tipo}${o.urgencia > 1 ? " (URGENTE)" : ""}${o.texto ? `. ${o.texto}` : ""}`;
  const textoChamado = (o) => [`*Chamado na granja*`, linhaChamado(o), `Aberto em ${br(o.data)}${o.resp ? `, com ${o.resp}` : ""}`].join("\n");
  const textoChamados = (lista) => [`*${lista.length} chamados abertos*`, ...lista.map((o) => `• ${linhaChamado(o)}${o.resp ? ` (com ${o.resp})` : ""}`)].join("\n");
  function textoAnalise(S, fim, n) {
    const p = periodo(S, fim, n), s = (c) => p.reduce((t, x) => t + (x[c] || 0), 0), aves = s("avesDia"), l = [`*Granja, ${n} dias até ${br(fim)}*`, `Ovos: ${caixas(s("ovos"))}`];
    if (aves) l.push(`Produção: ${fmt((s("ovos") / aves) * 100, 1)}%`);
    l.push(`Sujos: ${caixas(s("ruins"))}`, `Aves mortas: ${fmt(s("mortas"))}`, `Ração: ${fmt(s("racao"))} kg`);
    const d = decisoes(S, fim, n).slice(0, 4), pior = ordenar(p.filter((x) => x.postura != null), "postura").slice(0, 3);
    if (pior.length) l.push(`Menor produção: ${pior.map((x) => `${x.local} (${fmt(x.postura, 1)}%)`).join(", ")}`);
    for (const x of d) l.push("", `*${x.titulo}*`, ...x.provas, ...(x.faca ? [x.faca] : []));
    return l.join("\n");
  }
  function textoFiscal(S, hoje) {
    const mes = somaDias(hoje, -30), l = [`*Granja, registros para a fiscalização, ${br(hoje)}*`, ...fiscal(S, hoje).map((i) => `${i.ok ? "✅" : "⚠️"} ${i.texto}`)];
    const parte = (titulo, linhas) => { if (linhas.length) l.push("", `*${titulo}*`, ...linhas.slice(0, 15), ...(linhas.length > 15 ? [`e mais ${linhas.length - 15}`] : [])); };
    parte("Documentos", S.doc.map((d) => `${d.nome}${d.numero ? `, nº ${d.numero}` : ""}${d.vence ? `, vence em ${br(d.vence)}` : ""}`));
    parte("Visitas em 30 dias", S.vis.filter((v) => v.data >= mes).map((v) => `${br(v.data)}: ${v.nome}${v.placa ? `, ${v.placa}` : ""}${v.desinfetado ? ", desinfetado" : ""}`));
    parte("Tratamentos em 30 dias", S.trat.filter((t) => (t.fim || t.inicio) >= mes).map((t) => `${br(t.inicio)}: ${t.tipo}, ${t.produto}, ${t.locais.join(" ")}${t.carencia ? `, carência até ${br(fimCarencia(t))}` : ""}`));
    const mortas = LOCAIS.map((g) => [g, Object.entries(S.dias[g] || {}).reduce((t, [d, r]) => t + (d >= mes && r?.mortas || 0), 0)]).filter((x) => x[1]);
    if (mortas.length) parte("Aves mortas em 30 dias", [`Total: ${fmt(mortas.reduce((t, x) => t + x[1], 0))}`, mortas.map(([g, n]) => `${g}: ${n}`).join(", ")]);
    return l.join("\n");
  }

  // Dados inventados para mostrar o sistema funcionando. Nunca são gravados.
  function exemplo(hoje) {
    let semente = 7;
    const sorte = () => (semente = (semente * 16807) % 2147483647) / 2147483647;
    const S = { lotes: [], dias: {}, cargas: [], oco: [], trat: [], tar: [], rac: [], vis: [], doc: [], cfg: { contato: { nome: "Dono (exemplo)", tel: "+55 69 0000-0000", email: "granja@exemplo.com" }, precoRacao: 1.9, precoCaixa: 190, precoSujo: 90, racaoInicial: { kg: 82000, data: somaDias(hoje, -45) }, ovosContados: { data: somaDias(hoje, -14), comercial: 90 * CAIXA, sujo: 6 * CAIXA } } };
    const inicio = somaDias(hoje, -45);
    GALINHEIROS.forEach((g, i) => {
      const semanas = 26 + ((i * 11) % 50), linhagem = i % 3 ? "vermelha" : "branca";
      const lote = { id: "ex" + g, local: g, aves: 3200 + Math.round(sorte() * 600), nasc: somaDias(inicio, -semanas * 7), inicio, linhagem };
      S.lotes.push(lote); S.dias[g] = {};
      let aves = lote.aves, restoC = 0, restoS = 0;
      for (let k = 0; k <= 45; k++) {
        const d = somaDias(inicio, k), e = esperado(linhagem, Math.floor(diasEntre(lote.nasc, d) / 7));
        let p = (e.min + e.max) / 2 - 1.5 + (sorte() - 0.5) * 1.6, m = sorte() < 0.55 ? 0 : sorte() < 0.8 ? 1 : 2, gr = 111 + (sorte() - 0.5) * 5, ru = 0.036 * (0.8 + sorte() * 0.4);
        if (g === "B4" && k > 42) { p -= (k - 42) * 4; m = 3 + (k - 42) * 3; gr -= (k - 42) * 5; }
        if (g === "A7" && k > 35) ru = 0.085;
        if (k === 45 && (g === "C1" || g === "C2")) continue;
        const total = Math.round((aves * p) / 100);
        // Só entra caixa cheia (ou meia, no caso dos sujos); o resto fica para o dia seguinte.
        const sj = restoS + Math.round(total * ru), cm = restoC + total - Math.round(total * ru), sujos = Math.floor(sj / 180) * 180, bons = Math.floor(cm / CAIXA) * CAIXA;
        restoS = sj - sujos; restoC = cm - bons;
        S.dias[g][d] = { ovos: bons + sujos, sujos, tmax: Math.round(29 + sorte() * 2), tmin: Math.round(22 + sorte() * 2), mortas: m, racao: Math.round((aves * gr) / 1000), agua: Math.round((aves * gr * 1.9) / 1000) };
        aves -= m;
      }
    });
    PINTEIROS.slice(0, 2).forEach((p, i) => {
      S.lotes.push({ id: "ex" + p, local: p, aves: 3600, nasc: somaDias(hoje, -(30 + i * 40)), inicio: somaDias(hoje, -20), linhagem: "vermelha" });
      S.dias[p] = {};
      for (let k = 0; k <= 20; k++) S.dias[p][somaDias(hoje, k - 20)] = { mortas: sorte() < 0.8 ? 0 : 1, racao: Math.round(3.6 * (32 + i * 28 + k * 0.6)) };
    });
    for (let k = 0; k < 14; k++) {
      const d = somaDias(hoje, k - 14), dia = resumo(S, d, true);
      const f = [["Porto Velho", "Mercado exemplo 1"], ["Ariquemes", "Distribuidora exemplo"], ["Cacoal", "Mercado exemplo 2"], ["Vilhena", "Padaria exemplo"]][k % 4];
      const c = { id: "ex" + k, data: d, cidade: f[0], cliente: f[1], caminhao: "Caminhão " + ((k % 3) + 1), pago: k < 11 };
      c.comercial = Math.floor(((dia.ovos - dia.ruins) * 0.98) / CAIXA) * CAIXA; c.sujo = Math.floor((dia.ruins * 0.9) / CAIXA) * CAIXA;
      c.valor = Math.round((c.comercial * (188 + (k % 4) * 2) + c.sujo * 90) / CAIXA); c.nf = String(1200 + k); c.vence = somaDias(d, k === 11 ? 1 : 15); S.cargas.push(c);
    }
    for (let k = 40; k > 0; k -= 5) S.rac.push({ id: "ex" + k, data: somaDias(hoje, -k), kg: k === 5 ? 34000 : 39500, valor: 74000, fornecedor: "Nossa fábrica" });
    S.oco.push({ id: "ex1", local: "B4", tipo: "Aves doentes", urgencia: 2, texto: "Aves quietas e com a crista pálida no fundo", data: somaDias(hoje, -1) },
      { id: "ex2", local: "A2", tipo: "Água", urgencia: 1, texto: "Bebedouro pingando na terceira fila", data: somaDias(hoje, -2), andamento: somaDias(hoje, -1), resp: "Funcionário exemplo" },
      { id: "ex4", local: "B2", tipo: "Água", urgencia: 2, texto: "Metade da linha sem água", data: somaDias(hoje, -16), resolvido: somaDias(hoje, -16), solucao: "Filtro entupido, limpo e trocado" },
      { id: "ex5", local: "A6", tipo: "Água", urgencia: 1, texto: "Bico vazando", data: somaDias(hoje, -24), resolvido: somaDias(hoje, -21), solucao: "Trocado o bico" },
      { id: "ex3", local: "B7", tipo: "Equipamento", urgencia: 1, texto: "Ventilador fazendo barulho", data: somaDias(hoje, -9), resolvido: somaDias(hoje, -7), solucao: "Trocado o rolamento" });
    S.trat.push({ id: "ex1", locais: ["A5"], tipo: "Remédio", produto: "Produto exemplo", inicio: somaDias(hoje, -4), fim: somaDias(hoje, -1), carencia: 5, responsavel: "Veterinária exemplo" },
      { id: "ex2", locais: ["P1"], tipo: "Vacina", produto: "Vacina exemplo", inicio: somaDias(hoje, -12), fim: somaDias(hoje, -12), carencia: 0 });
    S.tar.push({ id: "ex1", titulo: "Conferir iscas de rato", local: "", data: hoje, repete: 15 }, { id: "ex2", titulo: "Procurar ácaro e piolho", local: "B9", data: somaDias(hoje, 3), repete: 30 });
    S.tar.push({ id: "ex3", titulo: "Análise da água", local: "", data: somaDias(hoje, 190), repete: 365, ultimo: somaDias(hoje, -175) });
    S.doc.push({ id: "ex1", nome: "Responsável técnico (ART)", orgao: "CRMV", numero: "exemplo", vence: somaDias(hoje, 22) }, { id: "ex2", nome: "Cadastro ou registro na IDARON", orgao: "IDARON", numero: "exemplo", vence: somaDias(hoje, 240) });
    S.vis.push({ id: "ex1", data: somaDias(hoje, -5), nome: "Entrega de ração (exemplo)", placa: "ABC1D23", origem: "Presidente Médici", motivo: "Ração", desinfetado: true });
    return S;
  }

  const G = { BLOCOS, LOCAIS, GALINHEIROS, PINTEIROS, TIPOS, TRATOS, PROBLEMAS, DOCUMENTOS, decisoes, situacao, solucoes, clientes, fiscal, vencida, dias, serie, escala, conferir, mortes72h, fimCarencia, carencia, racao, periodo, pendencias, LIMITES, CURVAS, CAIXA, tendencia, tendenciaGranja, degrau, iso, somaDias, diasEntre, numero, fmt, caixas, loteEm, registro, calcular, media, esperado, avisos, resumo, mediaGranja, ultimoDia, somaTipos, estoque, br, textoResumo, ordenar, textoChamado, textoChamados, textoAnalise, textoFiscal, exemplo };
  if (typeof module !== "undefined") module.exports = G; else raiz.Granja = G;
})(this);
