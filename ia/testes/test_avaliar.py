import numpy as np
import pandas as pd

from avaliar import alarmes_da_rede, alarmes_das_regras, sem_estes_avisos
from dados import Galinheiro


def avisos(*linhas):
    return pd.DataFrame([{"granja": "1", "galinheiro": "B1", "dia": pd.Timestamp("2024-01-01") + pd.Timedelta(days=d), "avisos": a, "causa": c}
                         for d, a, c in linhas])


def test_alarme_das_regras_cai_no_dia_certo_e_leva_a_causa():
    g = Galinheiro("1", "B1", np.zeros((5, 10)), [], pd.Timestamp("2024-01-01"))
    sem_aviso = Galinheiro("1", "B2", np.zeros((5, 10)), [], pd.Timestamp("2024-01-01"))
    (alarme, causa), (vazio, _) = alarmes_das_regras(avisos((1, "aguaMenos", "agua"), (4, "calor", "calor")), [g, sem_aviso])
    assert alarme.tolist() == [False, True, False, False, True]
    assert causa[1] == "agua" and causa[4] == "calor"
    assert not vazio.any()


def test_tirar_um_aviso_so_apaga_o_dia_que_nao_tinha_outro():
    todos = avisos((0, "calor", "calor"), (1, "calor postura", "agua"), (2, "guia calor", "calor"), (3, "mortes", "doenca"))
    assert sem_estes_avisos(todos, {"calor"}).avisos.tolist() == ["calor postura", "guia calor", "mortes"]
    assert sem_estes_avisos(todos, {"calor", "guia"}).avisos.tolist() == ["calor postura", "mortes"]


def test_rede_da_alarme_no_limiar_e_aponta_a_causa_mais_provavel_fora_o_normal():
    p = np.array([[0.875, 0.125, 0, 0, 0, 0, 0], [0.75, 0.0625, 0, 0.1875, 0, 0, 0]])
    alarme, causa = alarmes_da_rede([p], 0.25)[0]
    assert alarme.tolist() == [False, True]
    assert causa.tolist() == ["agua", "doenca"]
