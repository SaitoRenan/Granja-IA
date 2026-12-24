import numpy as np
import pytest
import torch

from exportar import exportar_onnx, rodar_onnx
from rede import CANAIS, CLASSES, DIAS, HORIZONTE, Detector, Previsao, mediana, soma_movel

SUJOS, AGUA, AVES = CANAIS.index("sujos"), CANAIS.index("agua_l"), CANAIS.index("aves_vivas")


def janela_boa(aves=3500):
    dia = [0.92 * aves, 180, 1, 0.112 * aves, 0.21 * aves, 30.5, 21.5, aves, 40, 94.5]
    return np.tile(np.array(dia, dtype=np.float32), (DIAS, 1))


def janelas_dificeis():
    """O que a granja de verdade manda: buraco, coluna inteira vazia, lote novo, dedo errado e nada."""
    buracos = janela_boa()
    buracos[[3, 4, 11, 26], :7] = np.nan
    sem_agua = janela_boa()
    sem_agua[:, AGUA] = np.nan
    hoje_vazio = janela_boa()
    hoje_vazio[-1] = np.nan
    lote_novo = np.full((DIAS, 10), np.nan, dtype=np.float32)
    lote_novo[-1] = janela_boa()[-1]
    dedo_errado = janela_boa()
    dedo_errado[20, 3] *= 10
    sem_ovos = janela_boa()
    sem_ovos[:, :2] = 0
    sem_aves = janela_boa()
    sem_aves[:, AVES] = 0
    nada = np.full((DIAS, 10), np.nan, dtype=np.float32)
    return np.stack([janela_boa(), buracos, sem_agua, hoje_vazio, lote_novo, dedo_errado, sem_ovos, sem_aves, nada])


@pytest.fixture(scope="module")
def redes():
    torch.manual_seed(0)
    return {"detector": Detector().eval(), "previsao": Previsao().eval()}


def test_mediana_ignora_o_que_falta():
    x = torch.tensor([[5.0, 1.0, 100.0, 3.0], [7.0, 0.0, 0.0, 0.0], [0.0, 0.0, 0.0, 0.0]])
    tem = torch.tensor([[True, True, False, True], [True, False, False, False], [False] * 4])
    assert mediana(x, tem).squeeze(1).tolist() == [3, 7, 0]


def test_soma_movel_usa_so_o_dia_e_os_anteriores():
    assert soma_movel(torch.tensor([[1.0, 2, 3, 4, 5]]), 3).tolist() == [[1, 3, 6, 9, 12]]


def test_nenhuma_janela_dificil_da_nan(redes):
    x = torch.from_numpy(janelas_dificeis())
    with torch.no_grad():
        causas, quantis = redes["detector"](x), redes["previsao"](x)
    assert causas.shape == (len(x), len(CLASSES)) and quantis.shape == (len(x), HORIZONTE, 3)
    assert torch.isfinite(causas).all() and torch.isfinite(quantis).all()
    torch.testing.assert_close(causas.sum(dim=1), torch.ones(len(x)))


def test_quantis_sempre_crescentes(redes):
    with torch.no_grad():
        q = redes["previsao"](torch.from_numpy(janelas_dificeis()))
    assert (q[:, :, 0] < q[:, :, 1]).all() and (q[:, :, 1] < q[:, :, 2]).all()


def test_o_que_falta_vale_por_nao_saber_e_nao_por_zero(redes):
    """Trocar NaN por 0 tem de mudar a resposta: zero litro de água é um desastre, sem medidor é só um vazio."""
    sem_medidor, sem_agua = janela_boa(), janela_boa()
    sem_medidor[-3:, AGUA] = np.nan
    sem_agua[-3:, AGUA] = 0
    with torch.no_grad():
        a, b = redes["detector"](torch.from_numpy(np.stack([sem_medidor, sem_agua])))
    assert not torch.allclose(a, b)


@pytest.mark.parametrize("nome", ["detector", "previsao"])
def test_onnx_da_o_mesmo_que_o_pytorch_com_qualquer_quantidade(redes, nome, tmp_path):
    caminho = exportar_onnx(redes[nome], nome, tmp_path)
    x = janelas_dificeis()
    with torch.no_grad():
        esperado = redes[nome](torch.from_numpy(x)).numpy()
    np.testing.assert_allclose(rodar_onnx(caminho, x), esperado, atol=1e-4)
    # O resultado de uma janela não pode depender das outras que foram junto.
    np.testing.assert_allclose(rodar_onnx(caminho, x[:1]), esperado[:1], atol=1e-4)
    assert [p.name for p in tmp_path.iterdir()] == [f"{nome}.onnx"], "os pesos têm de ir dentro do arquivo"


def test_onnx_nao_leva_caminho_do_computador_junto(redes, tmp_path):
    conteudo = exportar_onnx(redes["detector"], "detector", tmp_path).read_bytes()
    assert b"site-packages" not in conteudo and b".py" not in conteudo
