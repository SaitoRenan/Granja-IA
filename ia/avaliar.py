"""Mede a rede e as regras com a mesma régua (docs/design.md, seção 6).

Escolhe os limiares na validação e só depois abre teste e teste_alterado, uma vez.

uso: python avaliar.py --dados <pasta dos csv> --trabalho <pasta com detector.pt e previsao.pt>
"""

import argparse
import json
import subprocess
from pathlib import Path

import numpy as np
import pandas as pd
import torch

from dados import alvos_da_previsao, janelas, ler, producao_3d, rotulos
from metricas import DIAS_DE_AQUECIMENTO, intervalo, limiar_dos_mesmos_acertos, limiar_dos_mesmos_falsos, medir, somar
from previsao_simples import com_faixa, guia, persistencia
from rede import CLASSES, Detector, Previsao
from treinar import em_partes

AQUI = Path(__file__).parent

# Quase todo alarme à toa das regras vem de dois avisos, e os dois dependem de números escolhidos no simulador:
# "calor" dispara com 32 °C e "guia" com a produção 5 pontos abaixo do guia. Sem eles a comparação fica mais dura.
REGRAS_SEM = {"regras sem calor": {"calor"}, "regras sem guia": {"guia"}, "regras sem calor e guia": {"calor", "guia"}}


def rodar_regras(pasta_dados, mundos, saida):
    """Roda a logica.js da Granja em dia no Node. Demora uns minutos, então guarda o resultado."""
    if not Path(saida).exists():
        subprocess.run(["node", str(AQUI / "regras.js"), str(Path(pasta_dados) / "dados.csv"), str(saida), ",".join(mundos)], check=True)
    return pd.read_csv(saida, dtype={"granja": str}, parse_dates=["dia"], keep_default_na=False)


def sem_estes_avisos(avisos, fora):
    """Tira tipos de aviso do resultado das regras. O dia que só tinha esses deixa de ter alarme."""
    return avisos[[bool(set(tipos.split()) - fora) for tipos in avisos.avisos]]


def alarmes_das_regras(avisos, galinheiros):
    """[(alarme, causa apontada)] de cada galinheiro. Um aviso qualquer já é alarme."""
    por_galinheiro = dict(tuple(avisos.groupby(["granja", "galinheiro"])))
    saida = []
    for g in galinheiros:
        alarme, causa = np.zeros(len(g.dias), dtype=bool), np.full(len(g.dias), "", dtype=object)
        linhas = por_galinheiro.get((g.granja, g.codigo))
        if linhas is not None:
            quais = (linhas.dia - g.primeiro_dia).dt.days.to_numpy()
            alarme[quais], causa[quais] = True, linhas.causa.to_numpy()
        saida.append((alarme, causa))
    return saida


def alarmes_da_rede(probabilidades, limiar):
    """Risco é 1 menos a chance de estar normal. A causa apontada é a mais provável fora o normal."""
    nomes = np.array(CLASSES[1:], dtype=object)
    return [(1 - p[:, 0] >= limiar, nomes[p[:, 1:].argmax(axis=1)]) for p in probabilidades]


def placares_por_granja(alarmes, galinheiros):
    por_granja = {}
    for (alarme, causa), g in zip(alarmes, galinheiros, strict=True):
        por_granja.setdefault(g.granja, []).append(medir(alarme, g.incidentes, causa))
    return [somar(ps) for ps in por_granja.values()]


def escolher_limiares(probabilidades, galinheiros, regras):
    """Os dois limiares publicados (design, seção 6, item 6). `rede` é o que vai para o sistema."""
    def placar(limiar):
        return somar(placares_por_granja(alarmes_da_rede(probabilidades, limiar), galinheiros))
    return {"rede": limiar_dos_mesmos_acertos(placar, regras), "rede, limiar baixo": limiar_dos_mesmos_falsos(placar, regras)}


def separar(valores, galinheiros):
    """Corta um vetorzão de todas as janelas de volta em um pedaço por galinheiro."""
    return np.split(np.asarray(valores), np.cumsum([len(g.dias) for g in galinheiros])[:-1])


def ler_rede(classe, caminho):
    rede = classe()
    rede.load_state_dict(torch.load(caminho))
    return rede.eval()


def prever(rede, galinheiros):
    """Resposta da rede para cada dia de cada galinheiro."""
    x = torch.from_numpy(np.concatenate([janelas(g) for g in galinheiros]))
    return separar(em_partes(rede, x).numpy(), galinheiros)


def linha_da_deteccao(conjunto, sistema, placares):
    total = somar(placares)
    return {"conjunto": conjunto, "sistema": sistema, "incidentes": len(total.incidentes), "detectados": len(total.atrasos),
            "recall": total.recall, "recallIc": intervalo(placares, lambda ps: somar(ps).recall),
            "atrasoMediano": total.atraso_mediano, "episodiosFalsosPor100Dias": total.falsos_por_100_dias,
            "causaCerta": total.causa_certa}


def linha_extra(conjunto, sistema, placares):
    """O que ajuda a entender o resultado, mas não faz parte do contrato do modelo.json."""
    total = somar(placares)
    return {"conjunto": conjunto, "sistema": sistema, "recallDeAlarmeNovo": total.recall_de_alarme_novo,
            "diasAToaPor100": total.dias_a_toa,
            "falsosIc": intervalo(placares, lambda ps: somar(ps).falsos_por_100_dias),
            "atrasoMedio": float(np.mean(total.atrasos))}


def diferenca(conjunto, sistema, contra, da_rede, das_regras):
    """Rede menos regras, sorteando as mesmas granjas para as duas. Se o intervalo não passa pelo zero, a diferença é firme."""
    pares = list(zip(da_rede, das_regras, strict=True))

    def dif(medida):
        return lambda ps: getattr(somar([a for a, _ in ps]), medida) - getattr(somar([b for _, b in ps]), medida)
    saida = {"conjunto": conjunto, "sistema": sistema, "contra": contra}
    for medida in ("recall", "recall_de_alarme_novo", "falsos_por_100_dias", "dias_a_toa", "causa_certa"):
        saida[medida] = {"diferenca": dif(medida)(pares), "ic": intervalo(pares, dif(medida))}
    saida["atrasoNosMesmosIncidentes"] = atraso_nos_mesmos(pares)
    return saida


def atraso_nos_mesmos(pares):
    """Atraso médio dos dois sistemas só nos incidentes que ambos viram.

    Quem detecta mais casos difíceis fica com mediana pior sem ser mais lento. Aqui a lista é a mesma para os dois.
    """
    juntos = [(i["atraso"], j["atraso"]) for a, b in pares for i, j in zip(a.incidentes, b.incidentes, strict=True)
              if i["atraso"] is not None and j["atraso"] is not None]
    rede, regras = np.array(juntos).T
    return {"incidentes": len(juntos), "rede": float(rede.mean()), "regras": float(regras.mean()),
            "redeAntes": float((rede < regras).mean()), "regrasAntes": float((rede > regras).mean())}


def linhas_por_causa(conjunto, sistema, placares):
    total = somar(placares)
    linhas = []
    for causa in CLASSES[1:]:
        p = total.da_causa(causa)
        linhas.append({"conjunto": conjunto, "sistema": sistema, "causa": causa, "incidentes": len(p.incidentes),
                       "recall": p.recall, "atrasoMediano": p.atraso_mediano})
    return linhas


def confusao(conjunto, placares):
    """Linha é a causa de verdade, coluna é a apontada no primeiro alarme. Só entram os incidentes detectados."""
    causas = CLASSES[1:]
    matriz = np.zeros((len(causas), len(causas)), dtype=int)
    for i in somar(placares).incidentes:
        if i["atraso"] is not None:
            matriz[causas.index(i["causa"]), causas.index(i["apontada"])] += 1
    return {"conjunto": conjunto, "classes": causas, "matriz": matriz.tolist()}


def calibracao(conjunto, probabilidades, galinheiros):
    """Quando a rede diz "risco de 50% a 70%", em quantos desses dias havia mesmo um problema?"""
    risco = np.concatenate([1 - p[DIAS_DE_AQUECIMENTO:, 0] for p in probabilidades])
    problema = np.concatenate([rotulos(g)[DIAS_DE_AQUECIMENTO:] > 0 for g in galinheiros])
    linhas = []
    for de, ate in ((0, 0.1), (0.1, 0.3), (0.3, 0.5), (0.5, 0.7), (0.7, 0.9), (0.9, 1.001)):
        nesta = (risco >= de) & (risco < ate)
        if nesta.any():
            linhas.append({"conjunto": conjunto, "de": de, "ate": min(ate, 1), "dias": int(nesta.sum()),
                           "riscoMedio": float(risco[nesta].mean()), "comProblema": float(problema[nesta].mean())})
    return linhas


def linha_da_previsao(conjunto, sistema, quantis, galinheiros):
    alvo = np.concatenate([alvos_da_previsao(g)[DIAS_DE_AQUECIMENTO:] for g in galinheiros])
    q = np.concatenate([p[DIAS_DE_AQUECIMENTO:] for p in quantis])
    tem = ~np.isnan(alvo)
    dentro = (alvo >= q[:, :, 0]) & (alvo <= q[:, :, 2])
    return {"conjunto": conjunto, "sistema": sistema, "mae": float(np.abs(alvo - q[:, :, 1])[tem].mean()),
            "cobertura80": float(dentro[tem].mean()),
            "larguraMedia": float((q[:, :, 2] - q[:, :, 0])[tem].mean())}


def curva(probabilidades, galinheiros):
    """Recall e taxa de falsos em vários limiares, para o gráfico. Só para olhar: o limiar já foi escolhido."""
    pontos = []
    for limiar in np.concatenate([np.arange(0.06, 0.3, 0.02), np.arange(0.3, 1, 0.05)]):
        p = somar(placares_por_granja(alarmes_da_rede(probabilidades, limiar), galinheiros))
        pontos.append({"limiar": float(limiar), "recall": p.recall, "falsos": p.falsos_por_100_dias, "diasAToa": p.dias_a_toa})
    return pontos


def exemplo(galinheiros, probabilidades, alarmes):
    """Um caso para desenhar. A escolha é por regra, para não pegar o mais bonito: a doença de severidade mais perto de 0,5."""
    meio, fim = DIAS_DE_AQUECIMENTO + 21, len(galinheiros[0].dias) - 21
    casos = [(abs(i[3] - 0.5), k, i) for k, g in enumerate(galinheiros) for i in g.incidentes if i[2] == "doenca" and i[0] >= meio and i[1] < fim]
    _, k, (inicio, ultimo, _, severidade) = min(casos)
    trecho = slice(inicio - 21, ultimo + 22)
    sem_nan = [None if np.isnan(v) else float(v) for v in producao_3d(galinheiros[k].dias)[trecho]]
    return {"severidade": severidade, "duracao": ultimo - inicio + 1, "primeiroDia": -21, "producao": sem_nan,
            "risco": (1 - probabilidades[k][trecho, 0]).astype(float).tolist(),
            "alarmes": {sistema: lista[k][0][trecho].tolist() for sistema, lista in alarmes.items()}}


def medir_deteccao(r, conjunto, galinheiros, probabilidades, avisos, limiares):
    alarmes = {"regras": alarmes_das_regras(avisos, galinheiros)}
    alarmes |= {sistema: alarmes_da_rede(probabilidades, limiar) for sistema, limiar in limiares.items()}
    placares = {sistema: placares_por_granja(a, galinheiros) for sistema, a in alarmes.items()}
    for sistema, ps in placares.items():
        r["deteccao"].append(linha_da_deteccao(conjunto, sistema, ps))
        r["extras"].append(linha_extra(conjunto, sistema, ps))
        r["porCausa"] += linhas_por_causa(conjunto, sistema, ps)

    variantes = {nome: placares_por_granja(alarmes_das_regras(sem_estes_avisos(avisos, fora), galinheiros), galinheiros)
                 for nome, fora in REGRAS_SEM.items()}
    for nome, ps in variantes.items():
        # A causa apontada vem da lista de conselhos, que a logica.js monta com todos os avisos. Sem parte deles, não se sabe.
        r["regrasVariantes"].append(linha_da_deteccao(conjunto, nome, ps) | {"causaCerta": None})
        r["extras"].append(linha_extra(conjunto, nome, ps))

    for sistema in limiares:
        for contra in ("regras", "regras sem calor e guia"):
            r["diferencas"].append(diferenca(conjunto, sistema, contra, placares[sistema], (placares | variantes)[contra]))
    r["calibracao"] += calibracao(conjunto, probabilidades, galinheiros)
    r["curvas"][conjunto] = curva(probabilidades, galinheiros)
    r["confusao"][conjunto] = confusao(conjunto, placares["rede"])
    if conjunto == "teste":
        r["exemplo"] = exemplo(galinheiros, probabilidades, alarmes)


def principal():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("--dados", required=True)
    args.add_argument("--trabalho", required=True, help="pasta com detector.pt e previsao.pt")
    opcoes = args.parse_args()
    trabalho = Path(opcoes.trabalho)
    torch.set_num_threads(4)
    detector, previsao = ler_rede(Detector, trabalho / "detector.pt"), ler_rede(Previsao, trabalho / "previsao.pt")
    avisos = rodar_regras(opcoes.dados, ["validacao", "teste", "teste_alterado"], trabalho / "regras.csv")

    # Os dois limiares saem da validação e não mudam mais.
    validacao = ler(opcoes.dados, "validacao")
    das_regras = somar(placares_por_granja(alarmes_das_regras(avisos, validacao), validacao))
    limiares = escolher_limiares(prever(detector, validacao), validacao, das_regras)
    treino = ler(opcoes.dados, "treino")
    simples = {"persistencia": com_faixa(persistencia, treino, DIAS_DE_AQUECIMENTO), "guia": com_faixa(guia, treino, DIAS_DE_AQUECIMENTO)}

    r = {"limiares": limiares, "deteccao": [], "extras": [], "regrasVariantes": [], "diferencas": [], "porCausa": [],
         "previsao": [], "calibracao": [], "curvas": {}, "confusao": {}}
    for conjunto in ("validacao", "teste", "teste_alterado"):
        galinheiros = ler(opcoes.dados, conjunto)
        medir_deteccao(r, conjunto, galinheiros, prever(detector, galinheiros), avisos, limiares)
        r["previsao"].append(linha_da_previsao(conjunto, "rede", prever(previsao, galinheiros), galinheiros))
        r["previsao"] += [linha_da_previsao(conjunto, nome, [f(g) for g in galinheiros], galinheiros) for nome, f in simples.items()]
        print(f"{conjunto}: medido", flush=True)

    (trabalho / "resultados.json").write_text(json.dumps(r, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    principal()
