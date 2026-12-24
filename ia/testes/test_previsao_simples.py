import numpy as np
import pytest

from previsao_simples import com_faixa, guia, persistencia, producao_da_semana
from test_dados import galinheiro


def test_producao_da_semana_soma_7_dias_e_repete_a_ultima_quando_falta_tudo():
    g = galinheiro([700] * 7 + [1400] + [None] * 8)
    producao = producao_da_semana(g.dias)
    assert producao[6] == pytest.approx(70)
    # 6 dias de 700 e um de 1400: 5600 ovos em 7000 aves.
    assert producao[7] == pytest.approx(80)
    # Do dia 14 em diante a semana não tem mais lançamento: vale a última conta, a do dia 13, que é só o dia 7.
    assert producao[13] == pytest.approx(140) and producao[15] == pytest.approx(140)


def test_guia_acompanha_a_curva_e_persistencia_fica_parada():
    g = galinheiro([800] * 20)
    g.dias[:, 9] = np.linspace(80, 99, 20)
    assert persistencia(g)[10].tolist() == pytest.approx([80] * 7)
    # A curva vai de 90 (dia 10) para 97 (dia 17): 80 vira 80 * 97 / 90.
    assert guia(g)[10, 6] == pytest.approx(80 * 97 / 90)


def test_faixa_vem_dos_erros_do_treino():
    parado = galinheiro([800] * 40)
    q = com_faixa(persistencia, [parado], 0)(parado)
    assert q[20, 0].tolist() == pytest.approx([80, 80, 80])
