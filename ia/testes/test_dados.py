import numpy as np
import pytest

from dados import Galinheiro, alvos_da_previsao, janelas, producao_3d, rotulos
from rede import CANAIS


def galinheiro(ovos, aves=1000, incidentes=()):
    dias = np.full((len(ovos), len(CANAIS)), np.nan, dtype=np.float32)
    dias[:, 0] = [np.nan if o is None else o for o in ovos]
    dias[:, 7] = aves
    return Galinheiro("g", "B1", dias, list(incidentes), None)


# Os mesmos casos de testes/Granja.Testes.Dominio/ContasTests.cs, com os mesmos números.
@pytest.mark.parametrize("ovos, esperado", [
    ([900, 720, 1080], 90),
    ([800, None, 1000], 90),
    ([800, 900, None], np.nan),
    ([100, None, None, None, None, 900], 90),
])
def test_producao_3d_e_a_mesma_do_dominio_em_csharp(ovos, esperado):
    assert producao_3d(galinheiro(ovos).dias)[-1] == pytest.approx(esperado, nan_ok=True)


def test_producao_3d_soma_aves_de_cada_dia_quando_o_lote_muda_de_tamanho():
    g = galinheiro([900, 450], aves=1000)
    g.dias[1, 7] = 500
    # 1350 ovos em 1500 aves.
    assert producao_3d(g.dias).tolist() == [90, 90]


def test_a_ultima_linha_da_janela_e_o_dia_avaliado_e_o_que_nao_existia_e_nan():
    g = galinheiro(list(range(40)))
    j = janelas(g)
    assert j.shape == (40, 28, 10)
    assert j[35, -1, 0] == 35 and j[35, 0, 0] == 8
    assert np.isnan(j[2, :25]).all() and j[2, -3:, 0].tolist() == [0, 1, 2]


def test_a_janela_nunca_mostra_o_futuro():
    a, b = galinheiro([500] * 40), galinheiro([500] * 30 + [0] * 10)
    np.testing.assert_array_equal(janelas(a)[:30], janelas(b)[:30])


def test_alvo_da_previsao_e_a_producao_3d_do_dia_certo():
    g = galinheiro([100 * i for i in range(1, 11)])
    alvo, producao = alvos_da_previsao(g), producao_3d(g.dias)
    assert alvo[2, 0] == pytest.approx(producao[3]) and alvo[2, 6] == pytest.approx(producao[9])
    assert np.isnan(alvo[3, 6]) and np.isnan(alvo[9]).all()


def test_rotulo_e_a_causa_ativa_e_na_disputa_vale_a_mais_severa():
    g = galinheiro([500] * 10, incidentes=[(2, 5, "agua", 0.8), (4, 7, "luz", 0.3)])
    assert rotulos(g).tolist() == [0, 0, 1, 1, 1, 1, 5, 5, 0, 0]
