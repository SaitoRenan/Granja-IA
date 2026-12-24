// Números, datas e nomes do jeito que a pessoa lê. Só funções puras: não mexe na tela.

export const CAUSAS = {
  agua: { nome: "Água", frase: "linha de água entupida", efeito: "Água cai no mesmo dia; a produção cai atrás." },
  calor: { nome: "Calor", frase: "calor demais", efeito: "Bebem mais, comem menos e morrem no pico." },
  doenca: { nome: "Doença", frase: "começo de doença", efeito: "Tudo cai devagar e as mortes sobem." },
  racao: { nome: "Ração", frase: "problema na ração", efeito: "Comem menos; em dias, menos ovos." },
  luz: { nome: "Luz", frase: "falha na luz", efeito: "Só a produção cai, sem mais sinais." },
  acaro: { nome: "Ácaro", frase: "ácaro ou piolho", efeito: "Escorrega por semanas. É o mais difícil." },
};
export const nomeDaCausa = (causa) => CAUSAS[causa]?.nome ?? (causa === "normal" ? "Nada fora do normal" : "Sem causa definida");
export const fraseDaCausa = (causa) => CAUSAS[causa]?.frase ?? "causa ainda incerta";

export const LINHAGENS = { vermelha: "ovo vermelho", branca: "ovo branco" };
export const URGENCIAS = { 1: "Pode esperar", 2: "É para hoje", 3: "É para agora" };

const FALTA = "sem dado";
const vazio = (v) => v === null || v === undefined || Number.isNaN(v);

export function numero(v, casas = 0) {
  if (vazio(v)) return FALTA;
  return Number(v).toLocaleString("pt-BR", { minimumFractionDigits: casas, maximumFractionDigits: casas });
}

/** Já em 0 a 100. */
export const porcento = (v, casas = 1) => (vazio(v) ? FALTA : `${numero(v, casas)}%`);

/** De 0 a 1. Nunca diz 0% nem 100%: a rede não tem certeza absoluta de nada. */
export function chance(p) {
  if (vazio(p)) return FALTA;
  return `${Math.min(99, Math.max(1, Math.round(p * 100)))}%`;
}

export const plural = (n, um, varios) => `${numero(n)} ${n === 1 ? um : varios}`;

/** "1 chance em 5", que se entende mais rápido do que 0,2. */
export const umaChanceEm = (p) => (p > 0 ? `1 chance em ${Math.round(1 / p)}` : FALTA);

export function comSinal(v, casas = 1) {
  if (vazio(v)) return FALTA;
  const texto = numero(Math.abs(v), casas);
  if (Number(Math.abs(v).toFixed(casas)) === 0) return texto;
  return `${v < 0 ? "−" : "+"}${texto}`;
}

export function listaEmFrase(itens) {
  if (itens.length < 2) return itens.join("");
  return `${itens.slice(0, -1).join(", ")} e ${itens.at(-1)}`;
}

// As datas chegam como "2026-12-24". Ler em UTC evita que o fuso horário volte um dia.
const DIA_MS = 86_400_000;
const comoData = (dia) => new Date(`${dia.slice(0, 10)}T00:00:00Z`);
const escreveData = (opcoes) => {
  const formato = new Intl.DateTimeFormat("pt-BR", { timeZone: "UTC", ...opcoes });
  return (dia) => (dia ? formato.format(comoData(dia)) : FALTA);
};
export const dataCurta = escreveData({ day: "2-digit", month: "2-digit" });
export const dataCompleta = escreveData({ day: "2-digit", month: "2-digit", year: "numeric" });
export const dataPorExtenso = escreveData({ weekday: "long", day: "numeric", month: "long" });

export const somaDias = (dia, n) => new Date(comoData(dia).getTime() + n * DIA_MS).toISOString().slice(0, 10);
export const diasEntre = (de, ate) => Math.round((comoData(ate) - comoData(de)) / DIA_MS);

export function haQuanto(dia, hoje) {
  const n = diasEntre(dia, hoje);
  if (n <= 0) return "hoje";
  return n === 1 ? "ontem" : `há ${n} dias`;
}

/** 0 tranquilo, 1 de olho (chegando perto do aviso), 2 precisa de atenção. */
export function nivelDoGalinheiro({ risco, alertaAberto }, limiar) {
  if (alertaAberto || risco >= limiar) return 2;
  return risco >= limiar / 2 ? 1 : 0;
}
export const NIVEIS = ["Tranquilo", "De olho", "Precisa de atenção"];
