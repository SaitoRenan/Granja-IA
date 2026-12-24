// As contas por trás dos gráficos: de número para posição na tela. Só funções puras, com teste.
import { diasEntre } from "./formatos.js";

const existe = (v) => v != null && !Number.isNaN(v);

/** Uma escala linear: leva um valor do domínio para uma posição em pixels. */
export function escala([d0, d1], [p0, p1]) {
  const largura = d1 - d0 || 1;
  return (v) => p0 + ((v - d0) / largura) * (p1 - p0);
}

/**
 * Menor e maior valor, com folga dos dois lados. Lista vazia vira de 0 a 1.
 * `largura` é o menor tamanho do eixo: sem ela, um balanço de 1% encheria o quadro e pareceria problema.
 */
export function dominio(valores, { folga = 0.08, largura = 0, maximo, incluirZero = false } = {}) {
  const bons = valores.filter(existe);
  if (!bons.length) return [0, maximo ?? 1];
  let [a, b] = [Math.min(...bons), Math.max(...bons)];
  if (incluirZero) a = Math.min(0, a);
  const sobra = (b - a || Math.abs(b) || 1) * folga;
  if (!(incluirZero && a === 0)) a -= sobra;
  b += sobra;
  const falta = Math.max(0, largura - (b - a)) / 2;
  a -= falta;
  b += falta;
  if (maximo !== undefined) b = Math.min(maximo, b);
  return b > a ? [a, b] : [a, a + 1];
}

/** Valores redondos para o eixo: passos de 1, 2, 5 ou 10 vezes uma potência de dez. */
export function marcas([a, b], quantas = 3) {
  const bruto = (b - a) / Math.max(1, quantas);
  const grandeza = 10 ** Math.floor(Math.log10(bruto));
  const passos = [10, 5, 2, 1, 0.5, 0.2].map((m) => m * grandeza);
  const maior = passos.findLastIndex((p) => p >= bruto * 0.999);
  let lista = [];
  // Uma marca sozinha não mede nada: o passo diminui até caberem duas.
  for (let i = maior; i < passos.length && lista.length < 2; i++) lista = multiplos(passos[i], a, b);
  return lista;
}

function multiplos(passo, a, b) {
  const lista = [];
  for (let i = Math.ceil(a / passo - 1e-9); i * passo <= b + passo * 1e-9; i++) lista.push(Number((i * passo).toFixed(6)));
  return lista;
}

const casa = (n) => Number(n.toFixed(2));

/** Linha que se interrompe onde falta dado: um dia esquecido não pode virar uma reta inventada. */
export function caminho(pontos) {
  let d = "", solto = true;
  for (const p of pontos) {
    if (!p || !existe(p[1])) { solto = true; continue; }
    d += `${solto ? "M" : "L"}${casa(p[0])} ${casa(p[1])}`;
    solto = false;
  }
  return d;
}

/** Área entre duas linhas, também aos pedaços. Cada ponto é [x, yDeCima, yDeBaixo]. */
export function faixa(pontos) {
  const pedacos = [[]];
  for (const p of pontos) {
    if (existe(p[1]) && existe(p[2])) pedacos.at(-1).push(p);
    else if (pedacos.at(-1).length) pedacos.push([]);
  }
  return pedacos.filter((q) => q.length > 1).map((q) => {
    const cima = q.map((p) => `${casa(p[0])} ${casa(p[1])}`), baixo = q.map((p) => `${casa(p[0])} ${casa(p[2])}`).reverse();
    return `M${cima.join("L")}L${baixo.join("L")}Z`;
  }).join("");
}

/** Coluna com a ponta arredondada e o pé reto na linha de base. */
export function coluna(x, y, largura, base, raio = 3) {
  const r = Math.min(raio, largura / 2, Math.max(0, base - y));
  return `M${casa(x)} ${casa(base)}V${casa(y + r)}Q${casa(x)} ${casa(y)} ${casa(x + r)} ${casa(y)}H${casa(x + largura - r)}Q${casa(x + largura)} ${casa(y)} ${casa(x + largura)} ${casa(y + r)}V${casa(base)}Z`;
}

/** Datas que cabem no eixo sem encostar uma na outra, contando a partir do último dia. */
export function diasDoEixo(primeiro, ultimo, largura, larguraDoTexto = 52) {
  const total = diasEntre(primeiro, ultimo);
  const cabem = Math.max(1, Math.floor(largura / larguraDoTexto));
  const passo = [1, 2, 7, 14, 28, 56].find((p) => total / p <= cabem) ?? 90;
  const lista = [];
  for (let n = total; n >= 0; n -= passo) lista.unshift(n);
  return lista;
}

/**
 * O traço de 14 dias em cima de cada galinheiro do mapa. A altura é a distância para o guia da
 * linhagem, em pontos: assim um lote novo e um velho se comparam, e "no meio" quer dizer "como devia".
 */
export function tracoDoGalinheiro(producao, esperado, { largura, altura, acima = 10, abaixo = 26 }) {
  const bons = producao.filter(existe);
  if (!bons.length) return { linha: "", guia: null, fim: null };
  const meio = existe(esperado) ? esperado : bons.reduce((a, b) => a + b, 0) / bons.length;
  const y = escala([acima, -abaixo], [2, altura - 2]);
  const x = escala([0, Math.max(1, producao.length - 1)], [2, largura - 4]);
  const preso = (v) => Math.max(-abaixo, Math.min(acima, v - meio));
  const pontos = producao.map((v, i) => [x(i), existe(v) ? y(preso(v)) : null]);
  const fim = pontos.findLast((p) => existe(p[1]));
  return { linha: caminho(pontos), guia: y(0), fim };
}

// Metade da largura da faixa do guia (máximo menos mínimo, dividido por 2) por semana de vida.
// A API manda só o meio da faixa. Vem de Granja.Dominio/CurvaDeProducao.cs e há um teste que compara os dois.
export const MEIA_FAIXA = {
  vermelha: [[18, 0.15], [19, 0.6], [20, 1.25], [21, 1.85], [22, 2.1], [23, 2.1], [24, 2.3], [26, 2.45], [30, 2.45], [35, 2.55], [40, 2.65], [45, 2.7], [50, 2.8], [55, 2.85], [60, 2.9], [65, 3.05], [70, 3.1], [75, 3.2], [80, 3.2], [85, 3.25], [90, 3.3]],
  branca: [[19, 0.1], [20, 0.85], [21, 1.5], [22, 1.7], [23, 1.8], [24, 1.85], [26, 1.9], [28, 1.9], [31, 1.9], [35, 1.9], [40, 1.9], [45, 1.9], [50, 1.85], [55, 1.85], [60, 1.85], [65, 1.8], [70, 1.8], [75, 1.8], [80, 1.75], [85, 1.7], [90, 1.7]],
};
export function meiaFaixaDoGuia(linhagem, semana) {
  const pontos = MEIA_FAIXA[linhagem] ?? MEIA_FAIXA.vermelha;
  if (semana <= pontos[0][0]) return pontos[0][1];
  const i = pontos.findIndex((p) => p[0] >= semana);
  if (i < 0) return pontos.at(-1)[1];
  const [a, b] = [pontos[i - 1], pontos[i]];
  return a[1] + ((b[1] - a[1]) * (semana - a[0])) / (b[0] - a[0]);
}

/** Quando a rede percebeu: o primeiro dia, do começo do problema em diante, com risco no limiar ou acima. */
export function quandoPercebeu(dias, inicio, limiar) {
  const primeiro = dias.find((d) => d.dia >= inicio && existe(d.risco) && d.risco >= limiar);
  return primeiro ? { dia: primeiro.dia, risco: primeiro.risco, causa: primeiro.causaProvavel, levou: diasEntre(inicio, primeiro.dia) + 1 } : null;
}

/** Média de uma medida nos dias antes do problema, para mostrar "era isto, agora é aquilo". */
export function mediaAntes(dias, campo, inicio, quantos = 7) {
  const valores = dias.filter((d) => d.dia < inicio).slice(-quantos).map((d) => d[campo]).filter(existe);
  return valores.length ? valores.reduce((a, b) => a + b, 0) / valores.length : null;
}
