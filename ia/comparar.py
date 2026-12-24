"""A rede se justifica? Compara com modelos simples, na validação, com a mesma régua.

Os modelos simples recebem médias prontas (3 dias, 7 dias e o resto da janela) em vez do dia a dia.

uso: python comparar.py --dados <pasta dos csv> --saida <pasta de trabalho com detector.pt>
"""

import argparse
import json
import warnings
from pathlib import Path

import numpy as np
import torch
from sklearn.ensemble import HistGradientBoostingClassifier
from sklearn.impute import SimpleImputer
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import log_loss
from sklearn.pipeline import make_pipeline
from sklearn.preprocessing import StandardScaler

from avaliar import alarmes_da_rede, alarmes_das_regras, escolher_limiares, placares_por_granja, rodar_regras, separar
from dados import ler
from metricas import somar
from rede import CANAIS, CLASSES, Detector
from treinar import SEMENTE, em_partes, juntar


def medias(x):
    """De cada medida: a média de hoje e ontem, a da semana, a de antes disso, e quanto mudou."""
    c = {nome: x[:, :, i] for i, nome in enumerate(CANAIS)}
    aves = np.maximum(c["aves_vivas"], 1)
    medidas = [100 * c["ovos"] / aves, 1000 * c["racao_kg"] / aves, 1000 * c["agua_l"] / aves,
               1000 * c["mortas"] / aves, 100 * c["sujos"] / np.maximum(c["ovos"], 1), c["tmax"]]
    colunas = []
    for m in medidas:
        curta, semana, antes = np.nanmean(m[:, -3:], axis=1), np.nanmean(m[:, -7:], axis=1), np.nanmean(m[:, :-7], axis=1)
        colunas += [curta, semana, antes, curta - antes, semana - antes]
    colunas += [np.nanmean(medidas[0][:, -7:], axis=1) - c["esperado"][:, -1], c["semana"][:, -1]]
    return np.stack(colunas, axis=1)


def principal():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("--dados", required=True)
    args.add_argument("--saida", required=True)
    opcoes = args.parse_args()
    torch.set_num_threads(4)
    # Janela sem nenhum lançamento da medida dá média NaN com aviso. O NaN é esperado e tratado logo adiante.
    warnings.filterwarnings("ignore", message="Mean of empty slice")

    x, classe, _ = juntar(ler(opcoes.dados, "treino"))
    validacao = ler(opcoes.dados, "validacao")
    vx, vclasse, _ = juntar(validacao)
    # Dias vizinhos são quase iguais: 1 em cada 3 basta para os modelos simples e corta o tempo.
    entrada, alvo, na_validacao = medias(x.numpy()[::3]), classe.numpy()[::3], medias(vx.numpy())

    detector = Detector()
    detector.load_state_dict(torch.load(Path(opcoes.saida) / "detector.pt"))
    modelos = {
        "regressão logística": make_pipeline(SimpleImputer(), StandardScaler(), LogisticRegression(max_iter=300)),
        "árvores (gradient boosting)": HistGradientBoostingClassifier(max_iter=150, learning_rate=0.06, random_state=SEMENTE),
    }
    probabilidades = {nome: m.fit(entrada, alvo).predict_proba(na_validacao) for nome, m in modelos.items()}
    probabilidades["rede"] = em_partes(detector.eval(), vx).numpy()

    avisos = rodar_regras(opcoes.dados, ["validacao"], Path(opcoes.saida) / "regras-validacao.csv")
    regras = somar(placares_por_granja(alarmes_das_regras(avisos, validacao), validacao))
    linhas = [{"sistema": "regras", **resumo(regras)}]
    for nome, p in probabilidades.items():
        partes = separar(p, validacao)
        for ponto, limiar in escolher_limiares(partes, validacao, regras).items():
            placar = somar(placares_por_granja(alarmes_da_rede(partes, limiar), validacao))
            linhas.append({"sistema": nome, "limiar": "mesmos acertos" if ponto == "rede" else "mesmos falsos",
                           "logLoss": float(log_loss(vclasse, p, labels=range(len(CLASSES)))), **resumo(placar)})
    (Path(opcoes.saida) / "comparacao.json").write_text(json.dumps(linhas, ensure_ascii=False, indent=2), encoding="utf-8")
    for linha in linhas:
        print(linha)


def resumo(p):
    return {"recall": p.recall, "atrasoMediano": p.atraso_mediano, "falsosPor100Dias": p.falsos_por_100_dias,
            "recallDeAlarmeNovo": p.recall_de_alarme_novo, "diasAToa": p.dias_a_toa, "causaCerta": p.causa_certa}


if __name__ == "__main__":
    principal()
