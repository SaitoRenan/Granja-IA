// Lê as métricas do modelo.json e acha onde a rede ficou atrás. A tela não escolhe o que mostrar:
// se perdeu, aparece.
import { nomeDaCausa, numero, plural, porcento } from "./formatos.js";

const emPorcento = (v) => porcento(v * 100, 0);
const COMPARACOES = [
  { campo: "recall", oQue: "Problemas percebidos", maiorMelhor: true, escreve: emPorcento },
  { campo: "atrasoMediano", oQue: "Dias até perceber", maiorMelhor: false, escreve: (v) => plural(v, "dia", "dias") },
  { campo: "episodiosFalsosPor100Dias", oQue: "Alarmes falsos", maiorMelhor: false, escreve: (v) => numero(v, 2) },
  { campo: "causaCerta", oQue: "Causa certa", maiorMelhor: true, escreve: emPorcento },
];

/**
 * O limiar é escolhido para a rede achar tantos problemas quanto as regras (design, seção 6).
 * Por isso a frase põe os dois números juntos: acertos parecidos só valem com os alarmes falsos ao lado.
 */
export function emUmaFrase(rede, regras) {
  if (!rede) return "";
  if (!regras) return `A rede percebe ${emPorcento(rede.recall)} dos problemas.`;
  const daRede = emPorcento(rede.recall), dasRegras = emPorcento(regras.recall);
  const acertos = daRede === dasRegras ? `A rede e as regras de hoje percebem ${daRede} dos problemas cada uma.` : `A rede percebe ${daRede} dos problemas e as regras de hoje, ${dasRegras}.`;
  const falsos = (10 * rede.episodiosFalsosPor100Dias) / regras.episodiosFalsosPor100Dias;
  if (!Number.isFinite(falsos)) return acertos;
  return `${acertos} Para cada 10 alarmes falsos das regras, a rede dá ${falsos < 0.5 ? "menos de 1" : numero(falsos)}.`;
}

/** O segundo teste vai na mesma abertura, ganhando ou perdendo: é ele que mostra se a rede aguenta uma granja diferente. */
export function emGranjasDiferentes(rede, regras) {
  if (!rede || !regras) return "";
  return ` Em granjas diferentes das do treino, ela percebe ${emPorcento(rede.recall)} e as regras, ${emPorcento(regras.recall)}.`;
}

const existe = (v) => typeof v === "number" && !Number.isNaN(v);
const perdeu = (rede, outro, maiorMelhor) => existe(rede) && existe(outro) && (maiorMelhor ? rede < outro : rede > outro);

export function achados({ deteccao = [], porCausa = [], previsao = [] }) {
  const lista = [];
  for (const rede of deteccao.filter((x) => x.sistema === "rede")) {
    const regras = deteccao.find((x) => x.sistema === "regras" && x.conjunto === rede.conjunto);
    for (const c of COMPARACOES) {
      if (regras && perdeu(rede[c.campo], regras[c.campo], c.maiorMelhor)) lista.push({ conjunto: rede.conjunto, oQue: c.oQue, texto: `rede ${c.escreve(rede[c.campo])}, regras ${c.escreve(regras[c.campo])}.` });
    }
  }
  for (const rede of porCausa.filter((x) => x.sistema === "rede")) {
    const regras = porCausa.find((x) => x.sistema === "regras" && x.conjunto === rede.conjunto && x.causa === rede.causa);
    if (regras && perdeu(rede.recall, regras.recall, true)) lista.push({ conjunto: rede.conjunto, oQue: `Causa ${nomeDaCausa(rede.causa).toLowerCase()}`, texto: `a rede percebeu ${emPorcento(rede.recall)} e as regras ${emPorcento(regras.recall)}.` });
  }
  for (const rede of previsao.filter((x) => x.sistema === "rede")) {
    for (const outro of previsao.filter((x) => x.sistema !== "rede" && x.conjunto === rede.conjunto)) {
      if (perdeu(rede.mae, outro.mae, false)) lista.push({ conjunto: rede.conjunto, oQue: "Previsão", texto: `a rede erra ${numero(rede.mae, 1)} pontos; ${outro.sistema === "guia" ? "seguir o guia" : "supor que fica igual"} erra ${numero(outro.mae, 1)}.` });
    }
  }
  return lista.filter((x) => x.conjunto === "teste" || x.conjunto === "teste_alterado");
}
