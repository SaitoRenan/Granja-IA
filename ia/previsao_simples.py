"""As duas previsões sem rede, que servem de comparação: "fica como está" e "segue a curva do guia"."""

import numpy as np

from dados import AVES, OVOS, alvos_da_previsao
from rede import CANAIS, HORIZONTE

ESPERADO = CANAIS.index("esperado")


def producao_da_semana(dias):
    """Ovos sobre aves dos últimos 7 dias lançados do calendário. Sem nada na semana, repete a última que existia.

    Dava para usar a produção de 3 dias, mas na validação ela erra mais (2,80 contra 2,60 pontos).
    Comparar a rede com a versão mais fraca seria trapaça.
    """
    tem = ~np.isnan(dias[:, OVOS])
    ovos = np.convolve(np.where(tem, dias[:, OVOS], 0), np.ones(7))[:len(dias)]
    aves = np.convolve(np.where(tem, dias[:, AVES], 0), np.ones(7))[:len(dias)]
    producao = np.where(aves > 0, 100 * ovos / np.where(aves > 0, aves, 1), np.nan)
    ultimo_com_valor = np.maximum.accumulate(np.where(np.isnan(producao), 0, np.arange(len(dias))))
    return producao[ultimo_com_valor]


def persistencia(g):
    return np.repeat(producao_da_semana(g.dias)[:, None], HORIZONTE, axis=1)


def guia(g):
    """Sobe ou desce na mesma proporção que a curva da linhagem. A curva é tabela, então o futuro dela é conhecido."""
    curva = g.dias[:, ESPERADO].astype(float)
    frente = np.concatenate([curva, np.full(HORIZONTE, curva[-1])])
    futuro = np.stack([frente[h:h + len(curva)] for h in range(1, HORIZONTE + 1)], axis=1)
    return persistencia(g) * futuro / curva[:, None]


def com_faixa(prever, treino, desde):
    """Põe P10 e P90 em volta de uma previsão simples, com os erros que ela teve nas granjas de treino."""
    erros = np.concatenate([(alvos_da_previsao(g) - prever(g))[desde:] for g in treino])
    baixo, alto = np.nanpercentile(erros, [10, 90], axis=0)
    return lambda g: np.stack([prever(g) + baixo, prever(g), prever(g) + alto], axis=2)
