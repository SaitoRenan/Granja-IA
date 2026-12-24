"""Desenha as figuras do README a partir de resultados.json. O texto é em inglês porque o README é em inglês.

uso: python figuras.py --trabalho <pasta com resultados.json> --imagens <docs/imagens>
"""

import argparse
import json
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
from matplotlib.colors import LinearSegmentedColormap

REDE, REGRAS = "#257de0", "#f47230"
TINTA, TINTA_FRACA, GRADE = "#191919", "#666666", "#e4e4e4"
AZUIS = LinearSegmentedColormap.from_list("azuis", ["#ffffff", "#cce3fd", "#6aabf1", "#257de0", "#0e3d7e"])
CONJUNTOS = {"teste": "Test farms", "teste_alterado": "Shifted farms (outside training range)"}
CAUSAS = {"agua": "Water line", "calor": "Heat stress", "doenca": "Disease", "racao": "Bad feed", "luz": "Lighting", "acaro": "Mites"}
RODAPE = "Simulated data. Validation picked the threshold; test farms were used once."

plt.rcParams.update({
    "font.family": "sans-serif", "font.sans-serif": ["Segoe UI", "DejaVu Sans"], "font.size": 11,
    "text.color": TINTA, "axes.labelcolor": TINTA_FRACA, "xtick.color": TINTA_FRACA, "ytick.color": TINTA_FRACA,
    "axes.edgecolor": GRADE, "axes.spines.top": False, "axes.spines.right": False, "axes.grid": True, "axes.axisbelow": True,
    "grid.color": GRADE, "grid.linewidth": 1, "xtick.major.size": 0, "ytick.major.size": 0, "savefig.dpi": 160,
})


def titulo(fig, principal, secundario):
    fig.text(0.02, 0.965, principal, fontsize=15, fontweight="semibold", va="top")
    fig.text(0.02, 0.895, secundario, fontsize=11, color=TINTA_FRACA, va="top")
    fig.text(0.02, 0.015, RODAPE, fontsize=9, color=TINTA_FRACA)


def achar(lista, conjunto, sistema):
    return [x for x in lista if x["conjunto"] == conjunto and x["sistema"] == sistema]


def recall_por_falsos(r, destino):
    """Cada ponto da linha é um limiar. Quanto mais para cima e para a esquerda, melhor."""
    fig, eixos = plt.subplots(1, 2, figsize=(11, 5.4), sharey=True, sharex=True)
    fig.subplots_adjust(left=0.07, right=0.98, top=0.76, bottom=0.17, wspace=0.08)
    # Onde escrever cada nome, em cada painel: (x, y) do texto. Uma linha fina liga o texto ao ponto.
    marcas = {"rede, limiar baixo": (REDE, "Network, sensitive threshold", (4.55, 105), (4.75, 77)),
              "regras": (REGRAS, "Current rules", (4.75, 85), (3.3, 104)),
              "rede": (REDE, "Network, threshold in use", (1.9, 104), (1.7, 87)),
              "regras sem calor e guia": (REGRAS, "Rules without heat and guide alerts", (3.2, 69), (3.6, 57))}
    for eixo, (conjunto, nome) in zip(eixos, CONJUNTOS.items(), strict=True):
        # Com limiar baixo demais os alarmes se emendam e a contagem de episódios volta para trás. A linha para antes.
        pontos = sorted(r["curvas"][conjunto], key=lambda p: -p["limiar"])
        pontos = pontos[:int(np.argmax([p["falsos"] for p in pontos])) + 1]
        eixo.plot([p["falsos"] for p in pontos], [100 * p["recall"] for p in pontos], color=REDE, lw=2, label="Neural network, by threshold")
        for sistema, (cor, rotulo, *lugares) in marcas.items():
            d = achar(r["deteccao"] + r["regrasVariantes"], conjunto, sistema)[0]
            x, y = d["episodiosFalsosPor100Dias"], 100 * d["recall"]
            eixo.plot(x, y, "o", ms=10, color=cor, mec="white", mew=2, zorder=5, label="Current rules" if sistema == "regras" else None)
            eixo.annotate(f"{rotulo}\n{y:.0f}% found, {x:.1f} false", (x, y), xytext=lugares[list(CONJUNTOS).index(conjunto)], fontsize=10,
                          color=TINTA, ha="center", va="center", zorder=6,
                          arrowprops={"arrowstyle": "-", "color": "#a8a8a8", "lw": 1, "shrinkA": 2, "shrinkB": 6})
        eixo.set_title(nome, loc="left", fontsize=11.5, color=TINTA, pad=10)
        eixo.set_xlabel("False alarm episodes per 100 healthy house-days")
        eixo.set_ylim(40, 110)
        eixo.set_yticks(range(40, 101, 10))
        eixo.set_xlim(0, 6)
    eixos[0].set_ylabel("Incidents detected (%)")
    eixos[0].legend(loc="lower right", frameon=False, fontsize=10, labelcolor=TINTA_FRACA)
    return fig, destino / "recall-vs-false-alarms.png"


def por_causa(r, destino):
    """Quanto cada sistema acha e em quantos dias, causa por causa."""
    fig, eixos = plt.subplots(2, 2, figsize=(11, 7), sharey=True)
    fig.subplots_adjust(left=0.1, right=0.98, top=0.8, bottom=0.12, hspace=0.42, wspace=0.08)
    alturas = np.arange(len(CAUSAS))[::-1]
    for linha, (conjunto, nome) in zip(eixos, CONJUNTOS.items(), strict=True):
        rede, regras = achar(r["porCausa"], conjunto, "rede"), achar(r["porCausa"], conjunto, "regras")
        for eixo, medida, escala, unidade in ((linha[0], "recall", 100, "incidents detected (%)"), (linha[1], "atrasoMediano", 1, "median days until the first alarm")):
            a, b = [escala * x[medida] for x in rede], [escala * x[medida] for x in regras]
            # Um pouco acima e um pouco abaixo: quando os dois empatam, um ponto não esconde o outro.
            eixo.plot(b, alturas + 0.15, "o", ms=10, color=REGRAS, mec="white", mew=2, label="Current rules", zorder=3)
            eixo.plot(a, alturas - 0.15, "o", ms=10, color=REDE, mec="white", mew=2, label="Neural network", zorder=4)
            eixo.set_yticks(alturas, [CAUSAS[x["causa"]] for x in rede], color=TINTA)
            eixo.set_title(f"{nome.split(' (')[0]}: {unidade}", loc="left", fontsize=11.5, color=TINTA)
            eixo.set_ylim(-0.6, len(CAUSAS) - 0.4)
        linha[0].set_xlim(0, 104)
        linha[1].set_xlim(left=-0.4)
    fig.legend(*eixos[0, 0].get_legend_handles_labels(), loc="upper right", bbox_to_anchor=(0.985, 0.97), ncols=2, frameon=False, fontsize=10.5)
    return fig, destino / "by-cause.png"


def matriz(r, destino):
    c = r["confusao"]["teste"]
    m = np.array(c["matriz"], dtype=float)
    fatia = 100 * m / np.maximum(m.sum(axis=1, keepdims=True), 1)
    nomes = [CAUSAS[x] for x in c["classes"]]
    fig, eixo = plt.subplots(figsize=(8.2, 6.6))
    fig.subplots_adjust(left=0.2, right=0.97, top=0.76, bottom=0.08)
    eixo.pcolormesh(fatia[::-1], cmap=AZUIS, vmin=0, vmax=100, edgecolors="white", linewidth=2)
    for i, linha in enumerate(fatia[::-1]):
        for j, valor in enumerate(linha):
            eixo.text(j + 0.5, i + 0.5, f"{valor:.0f}%", ha="center", va="center", fontsize=11, color="white" if valor > 55 else TINTA)
    eixo.set_xticks(np.arange(len(nomes)) + 0.5, nomes, color=TINTA)
    eixo.set_yticks(np.arange(len(nomes)) + 0.5, [f"{n} ({int(q)})" for n, q in zip(nomes, m.sum(axis=1))][::-1], color=TINTA)
    eixo.xaxis.tick_top()
    eixo.grid(False)
    eixo.spines[:].set_visible(False)
    eixo.set_ylabel("True cause (detected incidents)")
    return fig, destino / "confusion-matrix.png"


def um_caso(r, destino):
    e, limiar = r["exemplo"], r["limiares"]["rede"]
    dias = np.arange(e["primeiroDia"], e["primeiroDia"] + len(e["risco"]))
    fig, (cima, meio, baixo) = plt.subplots(3, 1, figsize=(11, 6.6), sharex=True, height_ratios=[3, 2.4, 1.1])
    fig.subplots_adjust(left=0.14, right=0.98, top=0.8, bottom=0.14, hspace=0.32)
    for eixo in (cima, meio, baixo):
        eixo.axvspan(-0.5, e["duracao"] - 0.5, color="#f1f1f1", zorder=0, lw=0)
    producao = np.array([np.nan if v is None else v for v in e["producao"]])
    cima.plot(dias, producao, color=TINTA_FRACA, lw=2, marker="o", ms=4)
    cima.set_title("Eggs per 100 hens, 3-day average", loc="left", fontsize=11, color=TINTA)
    cima.text(0, cima.get_ylim()[0], " disease active", fontsize=10, color=TINTA_FRACA, va="bottom")
    meio.plot(dias, 100 * np.array(e["risco"]), color=REDE, lw=2)
    meio.axhline(100 * limiar, color=TINTA_FRACA, lw=1.5, dashes=(6, 4))
    meio.text(dias[-1], 100 * limiar + 3, f"alarm threshold: {100 * limiar:.0f}%", fontsize=9.5, color=TINTA_FRACA, ha="right", va="bottom")
    meio.set_title("Risk given by the network (%)", loc="left", fontsize=11, color=TINTA)
    meio.set_ylim(0, 104)
    for altura, (sistema, cor) in enumerate((("rede", REDE), ("regras", REGRAS))):
        ligados = dias[np.array(e["alarmes"][sistema])]
        baixo.plot(ligados, np.full(len(ligados), altura), "s", ms=8, color=cor, mec="white", mew=1)
    baixo.set_title("Days with an alarm", loc="left", fontsize=11, color=TINTA)
    baixo.set_yticks([0, 1], ["Neural network", "Current rules"], color=TINTA)
    baixo.set_ylim(-0.6, 1.6)
    baixo.set_xlabel("Days since the disease started")
    return fig, destino / "one-incident.png"


def principal():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("--trabalho", required=True)
    args.add_argument("--imagens", required=True)
    opcoes = args.parse_args()
    destino = Path(opcoes.imagens)
    destino.mkdir(parents=True, exist_ok=True)
    r = json.loads((Path(opcoes.trabalho) / "resultados.json").read_text(encoding="utf-8"))

    textos = {
        recall_por_falsos: ("Incidents found vs. false alarms", "Each point on the line is one alarm threshold. Up and to the left is better. The line ends where lower\nthresholds merge alarms into long episodes, so counting episodes stops being fair."),
        por_causa: ("Detection and delay by cause", "Network at the threshold in use: on validation farms it found as many incidents as the rules."),
        matriz: ("Which cause does the network name first?", "Test farms. Share of each true cause, read on the day of the first alarm, when little has shown up yet."),
    }
    textos[um_caso] = ("One disease, day by day", f"Picked by rule, not by looks: the disease incident in the test farms with severity closest to 0.5 (it is {r['exemplo']['severidade']:.2f}).")
    for desenhar, (principal_, secundario) in textos.items():
        fig, caminho = desenhar(r, destino)
        titulo(fig, principal_, secundario)
        fig.savefig(caminho, facecolor="white")
        plt.close(fig)
        print(caminho)


if __name__ == "__main__":
    principal()
