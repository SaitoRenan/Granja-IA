"""Treina o detector e a previsão. Só olha as granjas de treino e de validacao.

uso: python treinar.py --dados <pasta dos csv> --saida <pasta de trabalho>
"""

import argparse
import copy
import json
import math
import time
from datetime import UTC, datetime
from pathlib import Path

import numpy as np
import torch
import torch.nn.functional as F

from dados import alvos_da_previsao, janelas, ler, rotulos
from rede import CANAIS, QUANTIS, Detector, Previsao

SEMENTE = 2026
LOTE = 512
# Janelas de dias vizinhos têm 27 dias iguais. Cada época sorteia metade delas: aprende o mesmo em metade do tempo.
PARTE_POR_EPOCA = 0.5
EPOCAS = 12
AGUA = CANAIS.index("agua_l")


def juntar(galinheiros):
    """Todas as janelas de uma lista de galinheiros, com a causa do dia e a produção dos 7 dias seguintes."""
    return (torch.from_numpy(np.concatenate([janelas(g) for g in galinheiros])),
            torch.from_numpy(np.concatenate([rotulos(g) for g in galinheiros])),
            torch.from_numpy(np.concatenate([alvos_da_previsao(g) for g in galinheiros])))


def atrapalhar(x, sorteio):
    """Some com alguns lançamentos de propósito, para a rede não depender de ter tudo anotado."""
    x = x.clone()
    esquecido = torch.rand(x.shape[:2], generator=sorteio) < 0.05
    x[:, :, :AGUA + 1] = torch.where(esquecido.unsqueeze(2), torch.nan, x[:, :, :AGUA + 1])
    sem_medidor = torch.rand(len(x), generator=sorteio) < 0.1
    x[sem_medidor, :, AGUA] = torch.nan
    return x


def perda_causa(rede, x, classe):
    return F.cross_entropy(rede.logitos(x), classe)


def perda_quantis(rede, x, alvo):
    """Perda de quantil (pinball): no P90, errar para baixo custa 9 vezes mais do que errar para cima."""
    tem = ~torch.isnan(alvo)
    erro = (torch.where(tem, alvo, 0.0).unsqueeze(2) - rede(x)) * tem.unsqueeze(2)
    q = torch.tensor(QUANTIS)
    return torch.maximum(q * erro, (q - 1) * erro).sum() / (tem.sum() * len(QUANTIS))


@torch.no_grad()
def em_partes(funcao, *tensores, tamanho=8192):
    return torch.cat([funcao(*(t[i:i + tamanho] for t in tensores)) for i in range(0, len(tensores[0]), tamanho)])


def treinar(rede, perda, treino, validacao, epocas=EPOCAS, passo=2e-3):
    """Treina e devolve a rede da época que foi melhor na validação, mais o histórico das perdas."""
    x, y = treino
    sorteio = torch.Generator().manual_seed(SEMENTE)
    otimizador = torch.optim.AdamW(rede.parameters(), lr=passo, weight_decay=1e-3)
    por_epoca = int(len(x) * PARTE_POR_EPOCA)
    total = epocas * math.ceil(por_epoca / LOTE)
    # O passo sobe no começo e desce até quase zero: anda rápido primeiro e acerta os detalhes no fim.
    ritmo = torch.optim.lr_scheduler.OneCycleLR(otimizador, max_lr=passo, total_steps=total, pct_start=0.15)
    melhor, melhor_perda, historico = None, math.inf, []

    for epoca in range(1, epocas + 1):
        comeco, soma = time.time(), 0.0
        rede.train()
        for indices in torch.randperm(len(x), generator=sorteio)[:por_epoca].split(LOTE):
            otimizador.zero_grad()
            valor = perda(rede, atrapalhar(x[indices], sorteio), y[indices])
            valor.backward()
            torch.nn.utils.clip_grad_norm_(rede.parameters(), 1.0)
            otimizador.step()
            ritmo.step()
            soma += valor.item() * len(indices)

        rede.eval()
        na_validacao = em_partes(lambda a, b: perda(rede, a, b).expand(len(a)), *validacao).mean().item()
        historico.append({"epoca": epoca, "treino": soma / por_epoca, "validacao": na_validacao})
        print(f"  época {epoca:2}  treino {soma / por_epoca:.4f}  validação {na_validacao:.4f}  {time.time() - comeco:.0f} s", flush=True)
        if na_validacao < melhor_perda:
            melhor, melhor_perda = copy.deepcopy(rede.state_dict()), na_validacao

    rede.load_state_dict(melhor)
    return rede.eval(), historico


def calibrar(detector, x, classe):
    """Acha a temperatura que faz a probabilidade combinar com a frequência, na validação.

    Dividir todos os logitos pelo mesmo número não muda qual causa vence, só o quanto a rede confia nela.
    """
    logitos = em_partes(detector.logitos, x)
    temperaturas = torch.linspace(0.5, 3, 251)
    perdas = torch.stack([F.cross_entropy(logitos / t, classe) for t in temperaturas])
    detector.temperatura.fill_(temperaturas[perdas.argmin()])
    return detector.temperatura.item()


def principal():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("--dados", required=True)
    args.add_argument("--saida", required=True)
    args.add_argument("--epocas", type=int, default=EPOCAS)
    opcoes = args.parse_args()
    saida = Path(opcoes.saida)
    saida.mkdir(parents=True, exist_ok=True)
    torch.set_num_threads(4)

    comeco = time.time()
    x, classe, alvo = juntar(ler(opcoes.dados, "treino"))
    vx, vclasse, valvo = juntar(ler(opcoes.dados, "validacao"))
    print(f"{len(x)} janelas de treino e {len(vx)} de validação ({time.time() - comeco:.0f} s)", flush=True)

    torch.manual_seed(SEMENTE)
    print("detector", flush=True)
    detector, historico_detector = treinar(Detector(), perda_causa, (x, classe), (vx, vclasse), opcoes.epocas)
    temperatura = calibrar(detector, vx, vclasse)
    torch.save(detector.state_dict(), saida / "detector.pt")

    torch.manual_seed(SEMENTE)
    print("previsão", flush=True)
    previsao, historico_previsao = treinar(Previsao(), perda_quantis, (x, alvo), (vx, valvo), opcoes.epocas)
    torch.save(previsao.state_dict(), saida / "previsao.pt")

    agora = datetime.now(UTC)
    resumo = {"versao": agora.strftime("%Y.%m.%d"), "treinadoEm": agora.strftime("%Y-%m-%dT%H:%M:%SZ"),
              "minutos": (time.time() - comeco) / 60, "temperatura": temperatura,
              "pesos": {"detector": sum(p.numel() for p in detector.parameters()),
                        "previsao": sum(p.numel() for p in previsao.parameters())},
              "detector": historico_detector, "previsao": historico_previsao}
    (saida / "treino.json").write_text(json.dumps(resumo, indent=2), encoding="utf-8")
    print(f"temperatura {temperatura:.2f}, {resumo['minutos']:.1f} min, pesos {resumo['pesos']}")


if __name__ == "__main__":
    principal()
