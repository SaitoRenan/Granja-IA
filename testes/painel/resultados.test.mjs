import assert from "node:assert/strict";
import { test } from "node:test";
import { MODELO } from "./granja-falsa.mjs";
import { achados, emGranjasDiferentes, emUmaFrase } from "../../src/Granja.Api/wwwroot/js/resultados.js";

const linha = (sistema, recall, episodiosFalsosPor100Dias, conjunto = "teste") => ({ conjunto, sistema, recall, episodiosFalsosPor100Dias });

test("a frase principal põe acertos e alarmes falsos lado a lado", () => {
  assert.equal(emUmaFrase(linha("rede", 0.84, 0.9), linha("regras", 0.83, 4.5)), "A rede percebe 84% dos problemas e as regras de hoje, 83%. Para cada 10 alarmes falsos das regras, a rede dá 2.");
  assert.match(emUmaFrase(linha("rede", 0.834, 0.9), linha("regras", 0.83, 4.5)), /^A rede e as regras de hoje percebem 83% dos problemas cada uma\./);
  assert.match(emUmaFrase(linha("rede", 0.84, 0.1), linha("regras", 0.83, 4.5)), /a rede dá menos de 1\.$/);
  assert.match(emUmaFrase(linha("rede", 0.84, 6.3), linha("regras", 0.83, 4.5)), /a rede dá 14\.$/, "se ela for pior, a frase diz");
});

test("a abertura conta também o teste em granjas diferentes, mesmo quando a rede perde", () => {
  assert.equal(emGranjasDiferentes(linha("rede", 0.772, 3.4), linha("regras", 0.927, 3.9)), " Em granjas diferentes das do treino, ela percebe 77% e as regras, 93%.");
  assert.equal(emGranjasDiferentes(undefined, linha("regras", 0.9, 4)), "");
});

test("a frase aguenta falta de dado", () => {
  assert.equal(emUmaFrase(undefined, linha("regras", 0.8, 4)), "");
  assert.equal(emUmaFrase(linha("rede", 0.84, 0.9), undefined), "A rede percebe 84% dos problemas.");
  assert.doesNotMatch(emUmaFrase(linha("rede", 0.84, 0), linha("regras", 0.83, 0)), /NaN|Infinity|10 alarmes/);
});

test("onde a rede perde: compara só o sistema em uso com as regras", () => {
  const deteccao = [linha("regras", 0.83, 4.5), linha("rede", 0.8, 0.9), linha("rede, limiar baixo", 0.7, 9)];
  assert.deepEqual(achados({ deteccao }).map((x) => x.oQue), ["Problemas percebidos"]);
});

test("onde a rede perde: causa e previsão também entram, e a validação fica de fora", () => {
  const porCausa = [{ conjunto: "teste", sistema: "rede", causa: "calor", recall: 0.8 }, { conjunto: "teste", sistema: "regras", causa: "calor", recall: 0.9 }];
  const previsao = [{ conjunto: "teste_alterado", sistema: "rede", mae: 3.2 }, { conjunto: "teste_alterado", sistema: "persistencia", mae: 3.1 }];
  const deteccao = [linha("rede", 0.1, 9, "validacao"), linha("regras", 0.9, 1, "validacao")];
  assert.deepEqual(achados({ deteccao, porCausa, previsao }).map((x) => x.oQue), ["Causa calor", "Previsão"]);
  assert.deepEqual(achados({}), []);
  assert.ok(achados(MODELO.metricas).length > 0, "o exemplo tem derrotas, para a tela ser vista com elas");
});
