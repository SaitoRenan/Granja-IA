"""Lê os CSV do gerador e monta as janelas, os rótulos e os alvos da previsão."""

from dataclasses import dataclass
from pathlib import Path

import numpy as np
import pandas as pd

from rede import CANAIS, CLASSES, DIAS, HORIZONTE

OVOS, AVES = CANAIS.index("ovos"), CANAIS.index("aves_vivas")


@dataclass
class Galinheiro:
    granja: str
    codigo: str
    # Uma linha por dia do calendário e uma coluna por canal, NaN onde falta.
    dias: np.ndarray
    # (inicio, fim, causa, severidade), com os dias contados do primeiro dia do galinheiro.
    incidentes: list
    primeiro_dia: pd.Timestamp


def ler(pasta, mundo):
    """Todos os galinheiros de um mundo (treino, validacao, teste ou teste_alterado)."""
    texto = {"mundo": str, "granja": str, "galinheiro": str}
    dados = pd.read_csv(Path(pasta) / "dados.csv", dtype=texto, parse_dates=["dia"])
    gabarito = pd.read_csv(Path(pasta) / "incidentes.csv", dtype=texto, parse_dates=["inicio", "fim"])
    dados, gabarito = dados[dados.mundo == mundo], gabarito[gabarito.mundo == mundo]
    por_galinheiro = dict(tuple(gabarito.groupby(["granja", "galinheiro"])))

    galinheiros = []
    for (granja, codigo), linhas in dados.groupby(["granja", "galinheiro"], sort=True):
        # Dia que não está no arquivo também conta no calendário, como em JanelaDoModelo.Montar.
        linhas = linhas.set_index("dia").sort_index()
        calendario = pd.date_range(linhas.index[0], linhas.index[-1])
        inicio, ultimo = calendario[0], len(calendario) - 1
        incidentes = [((i.inicio - inicio).days, min((i.fim - inicio).days, ultimo), i.causa, i.severidade)
                      for i in por_galinheiro.get((granja, codigo), gabarito[:0]).itertuples()]
        galinheiros.append(Galinheiro(granja, codigo, linhas[CANAIS].reindex(calendario).to_numpy(np.float32),
                                      sorted(incidentes), inicio))
    return galinheiros


def janelas(g):
    """[dias, 28, 10]: a janela que termina em cada dia. Antes do primeiro dia não havia nada: NaN."""
    vazio = np.full((DIAS - 1, len(CANAIS)), np.nan, dtype=np.float32)
    corrido = np.concatenate([vazio, g.dias])
    return np.lib.stride_tricks.sliding_window_view(corrido, DIAS, axis=0).transpose(0, 2, 1)


def rotulos(g):
    """A causa ativa em cada dia, como número da classe. Se duas valem no mesmo dia, fica a mais severa."""
    classe = np.zeros(len(g.dias), dtype=np.int64)
    for inicio, fim, causa, _ in sorted(g.incidentes, key=lambda i: i[3]):
        classe[inicio:fim + 1] = CLASSES.index(causa)
    return classe


def producao_3d(dias):
    """A mesma conta de Contas.Producao3d: ovos sobre aves em D, D-1 e D-2, só nos dias com ovos lançados."""
    ovos, aves = dias[:, OVOS].astype(float), dias[:, AVES].astype(float)
    tem = ~np.isnan(ovos)
    soma_ovos, soma_aves = np.zeros(len(dias)), np.zeros(len(dias))
    for atras in range(3):
        ate = len(dias) - atras
        soma_ovos[atras:] += np.where(tem, ovos, 0)[:ate]
        soma_aves[atras:] += np.where(tem, aves, 0)[:ate]
    return np.where(tem & (soma_aves > 0), 100 * soma_ovos / np.where(soma_aves > 0, soma_aves, 1), np.nan)


def alvos_da_previsao(g):
    """[dias, 7]: a produção de 3 dias em D+1 a D+7. NaN quando ainda não aconteceu ou não foi lançada."""
    futuro = np.concatenate([producao_3d(g.dias), np.full(HORIZONTE, np.nan)])
    return np.stack([futuro[h:h + len(g.dias)] for h in range(1, HORIZONTE + 1)], axis=1).astype(np.float32)
