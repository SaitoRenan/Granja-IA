"""As métricas, conferidas à mão em casos pequenos. Os números esperados foram contados no papel."""

import numpy as np
import pytest

from metricas import Placar, episodios, intervalo, limiar_dos_mesmos_acertos, limiar_dos_mesmos_falsos, medir, somar


def dias(total, *com_alarme):
    alarme = np.zeros(total, dtype=bool)
    alarme[list(com_alarme)] = True
    return alarme


def test_buraco_de_3_dias_continua_o_episodio_e_de_4_comeca_outro():
    # Entre 2 e 6 ficam 3 dias sem alarme (3, 4, 5). Entre 6 e 11 ficam 4 (7, 8, 9, 10).
    assert episodios(dias(15, 1, 2, 6, 11)) == [(1, 6), (11, 11)]


def test_sem_alarme_nao_ha_episodio():
    assert episodios(dias(10)) == []


def test_atraso_conta_do_inicio_do_incidente_ate_o_primeiro_alarme_dentro_dele():
    # Alarme no dia 9 é antes do incidente (10 a 20) e não conta como detecção.
    p = medir(dias(40, 9, 13, 14), [(10, 20, "agua", 0.5)], ["agua"] * 40, inicio_da_conta=0)
    assert p.atrasos == [3]
    assert p.recall == 1


def test_alarme_no_primeiro_e_no_ultimo_dia_do_incidente_vale():
    assert medir(dias(40, 10), [(10, 20, "agua", 0.5)], ["agua"] * 40, 0).atrasos == [0]
    assert medir(dias(40, 20), [(10, 20, "agua", 0.5)], ["agua"] * 40, 0).atrasos == [10]
    assert medir(dias(40, 21), [(10, 20, "agua", 0.5)], ["agua"] * 40, 0).recall == 0


def test_folga_de_7_dias_depois_do_fim():
    incidente = [(10, 20, "agua", 0.5)]
    assert medir(dias(40, 27), incidente, ["agua"] * 40, 0).episodios_falsos == 0
    assert medir(dias(40, 28), incidente, ["agua"] * 40, 0).episodios_falsos == 1


def test_episodio_que_encosta_no_incidente_nao_e_falso_nem_nos_dias_de_antes():
    # O episódio vai de 6 a 10, com um buraco de 3 dias, e o incidente começa no 10.
    assert medir(dias(40, 6, 10), [(10, 20, "agua", 0.5)], ["agua"] * 40, 0).episodios_falsos == 0


def test_taxa_de_falsos_por_100_dias_sem_incidente():
    # 50 dias, 10 com incidente (10 a 19): sobram 40. Falsos: o dia 2 e o episódio 40-42. 2 / 40 = 5 por 100.
    p = medir(dias(50, 2, 12, 40, 42), [(10, 19, "luz", 0.5)], ["luz"] * 50, 0)
    assert p.dias_sem_incidente == 40
    assert p.falsos_por_100_dias == pytest.approx(5)
    assert p.dias_com_alarme_a_toa == 3


def test_os_primeiros_28_dias_ficam_fora_da_conta():
    # Alarme no dia 5 some. O incidente do dia 10 não entra no recall, mas desculpa o alarme do dia 30.
    p = medir(dias(60, 5, 30), [(10, 25, "luz", 0.5)], ["luz"] * 60)
    assert p.incidentes == []
    assert p.episodios_falsos == 0
    assert p.dias_sem_incidente == 32


def test_causa_certa_olha_so_os_detectados_e_a_causa_do_primeiro_alarme():
    apontada = ["agua"] * 60
    apontada[12] = "luz"
    p = medir(dias(60, 12, 13, 41), [(10, 15, "luz", 0.5), (40, 45, "acaro", 0.5), (55, 58, "luz", 0.1)], apontada, 0)
    assert p.recall == pytest.approx(2 / 3)
    assert p.causa_certa == pytest.approx(1 / 2)


def test_alarme_que_ja_estava_ligado_detecta_mas_nao_e_alarme_novo():
    # Alarme do dia 5 ao 25 sem parar; o incidente vai do 10 ao 20.
    ligado = medir(dias(40, *range(5, 26)), [(10, 20, "agua", 0.5)], ["agua"] * 40, 0)
    assert ligado.recall == 1 and ligado.recall_de_alarme_novo == 0
    novo = medir(dias(40, 12), [(10, 20, "agua", 0.5)], ["agua"] * 40, 0)
    assert novo.recall_de_alarme_novo == 1


def test_atraso_mediano_por_causa():
    p = Placar([{"causa": c, "severidade": 1, "atraso": a, "apontada": c}
                for c, a in [("agua", 1), ("agua", 3), ("agua", 8), ("luz", 20), ("luz", None)]])
    assert p.da_causa("agua").atraso_mediano == 3
    assert p.da_causa("luz").recall == 0.5


def test_intervalo_sorteia_granjas_inteiras():
    visto = {"causa": "agua", "severidade": 1, "atraso": 1, "apontada": "agua"}
    perdido = {**visto, "atraso": None}
    iguais = [Placar([visto, perdido]) for _ in range(10)]
    # Toda granja tem recall de 50%: não importa quais saem no sorteio, dá sempre 50%.
    assert intervalo(iguais, lambda ps: somar(ps).recall, vezes=200) == [0.5, 0.5]

    # Os mesmos 20 incidentes, agora com granja que acerta tudo e granja que erra tudo: a dúvida é grande.
    opostas = [Placar([visto] * 2) for _ in range(5)] + [Placar([perdido] * 2) for _ in range(5)]
    baixo, alto = intervalo(opostas, lambda ps: somar(ps).recall, vezes=2000)
    assert baixo <= 0.25 and alto >= 0.75


def placar(episodios_falsos=0, dias_a_toa=0, vistos=0):
    incidentes = [{"causa": "agua", "severidade": 1, "atraso": 0 if i < vistos else None, "apontada": "agua", "novo": i < vistos}
                  for i in range(10)]
    return Placar(incidentes, episodios_falsos, 100, dias_a_toa)


def test_limiar_dos_mesmos_acertos_e_o_maior_que_empata_com_as_regras():
    # As regras viram 8 de 10. A rede vê 7 em 0,6 e 8 em 0,5: o 0,5 já serve, não precisa descer mais.
    def rede(limiar):
        return placar(vistos=round(13 - 10 * limiar) if limiar < 0.95 else 0)
    assert limiar_dos_mesmos_acertos(rede, placar(vistos=8), passos=10) == pytest.approx(0.5)


def test_limiar_dos_mesmos_falsos_para_na_primeira_vez_que_passa_do_teto():
    # A taxa sobe e depois cai para zero, como acontece quando tudo vira um episódio só.
    def rede(limiar):
        return placar(0 if limiar > 0.65 else 1 if limiar > 0.55 else 5 if limiar > 0.15 else 0)
    assert limiar_dos_mesmos_falsos(rede, placar(2, 50), passos=10) == pytest.approx(0.6)


def test_limiar_dos_mesmos_falsos_nao_desce_ate_alarmar_todo_dia():
    # Esta rede nunca tem mais episódios falsos que as regras, mas abaixo de 0,4 fica ligada quase sempre.
    def rede(limiar):
        return placar(1, 5 if limiar > 0.35 else 90)
    assert limiar_dos_mesmos_falsos(rede, placar(2, 20), passos=10) == pytest.approx(0.4)
