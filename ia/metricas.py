"""Como a rede e as regras são medidas. As mesmas funções servem para as duas (docs/design.md, seção 6).

Os dias são números inteiros contados do primeiro dia do galinheiro (0, 1, 2...).
Um incidente é (inicio, fim, causa), com os dois dias incluídos.
"""

from dataclasses import dataclass, field

import numpy as np

DIAS_DE_AQUECIMENTO = 28
BURACO_MAXIMO = 3
FOLGA_DEPOIS_DO_FIM = 7


def episodios(alarme):
    """Junta dias com alarme em episódios [(primeiro, ultimo)]. Buraco de até 3 dias continua o mesmo."""
    juntos = []
    for dia in np.flatnonzero(alarme):
        if juntos and dia - juntos[-1][1] - 1 <= BURACO_MAXIMO:
            juntos[-1][1] = int(dia)
        else:
            juntos.append([int(dia), int(dia)])
    return [tuple(e) for e in juntos]


@dataclass
class Placar:
    """O que aconteceu em um galinheiro, ou em vários somados."""

    # Uma linha por incidente: causa, severidade, atraso (None se passou batido), causa apontada no primeiro alarme
    # e "novo": se algum episódio de alarme começou dentro do incidente, em vez de já estar ligado antes.
    incidentes: list = field(default_factory=list)
    episodios_falsos: int = 0
    dias_sem_incidente: int = 0
    dias_com_alarme_a_toa: int = 0

    @property
    def atrasos(self):
        return [i["atraso"] for i in self.incidentes if i["atraso"] is not None]

    @property
    def recall(self):
        return len(self.atrasos) / len(self.incidentes) if self.incidentes else float("nan")

    @property
    def atraso_mediano(self):
        return float(np.median(self.atrasos)) if self.atrasos else float("nan")

    @property
    def falsos_por_100_dias(self):
        return 100 * self.episodios_falsos / self.dias_sem_incidente if self.dias_sem_incidente else float("nan")

    @property
    def causa_certa(self):
        """Dos incidentes detectados, em quantos a causa apontada no primeiro alarme era a verdadeira."""
        vistos = [i for i in self.incidentes if i["atraso"] is not None]
        return sum(i["apontada"] == i["causa"] for i in vistos) / len(vistos) if vistos else float("nan")

    @property
    def recall_de_alarme_novo(self):
        """Conta só o incidente que fez um alarme começar.

        Um sistema com alarme ligado quase todo dia "detecta" qualquer coisa por coincidência. Aqui isso não vale.
        """
        return sum(i["novo"] for i in self.incidentes) / len(self.incidentes) if self.incidentes else float("nan")

    @property
    def dias_a_toa(self):
        """De cada 100 dias sem incidente, em quantos havia alarme sem motivo."""
        return 100 * self.dias_com_alarme_a_toa / self.dias_sem_incidente if self.dias_sem_incidente else float("nan")

    def da_causa(self, causa):
        return Placar([i for i in self.incidentes if i["causa"] == causa])


def medir(alarme, incidentes, apontada, inicio_da_conta=DIAS_DE_AQUECIMENTO):
    """Placar de um galinheiro.

    alarme: um sim ou não por dia. apontada: a causa que o sistema aponta em cada dia.
    incidentes: [(inicio, fim, causa, severidade)].

    Incidente que começou dentro do aquecimento não entra no recall (ninguém viu o começo dele),
    mas continua servindo de desculpa: alarme durante ele não é falso.
    """
    alarme = np.asarray(alarme, dtype=bool).copy()
    alarme[:inicio_da_conta] = False
    dias = len(alarme)
    ativo = np.zeros(dias, dtype=bool)
    perto = np.zeros(dias, dtype=bool)
    placar = Placar()
    seguidos = episodios(alarme)

    for inicio, fim, causa, severidade in incidentes:
        ativo[inicio:fim + 1] = True
        perto[inicio:fim + 1 + FOLGA_DEPOIS_DO_FIM] = True
        if inicio < inicio_da_conta or inicio >= dias:
            continue
        vistos = np.flatnonzero(alarme[inicio:fim + 1])
        atraso = int(vistos[0]) if len(vistos) else None
        placar.incidentes.append({
            "causa": causa, "severidade": severidade, "atraso": atraso,
            "apontada": None if atraso is None else apontada[inicio + atraso],
            "novo": any(inicio <= comeco <= fim for comeco, _ in seguidos),
        })

    placar.episodios_falsos = sum(not perto[a:b + 1].any() for a, b in seguidos)
    placar.dias_sem_incidente = int((~ativo[inicio_da_conta:]).sum())
    placar.dias_com_alarme_a_toa = int((alarme & ~perto).sum())
    return placar


def intervalo(placares_por_granja, medida, vezes=2000, semente=2026):
    """Intervalo de 95%, sorteando granjas inteiras com repetição.

    Dias da mesma granja são parecidos (mesmo clima, mesmo funcionário). Sortear dias fingiria
    que há muito mais prova do que há, e o intervalo sairia estreito demais.
    """
    sorteio = np.random.default_rng(semente)
    granjas = len(placares_por_granja)
    valores = [medida([placares_por_granja[i] for i in sorteio.integers(granjas, size=granjas)]) for _ in range(vezes)]
    return [float(v) for v in np.nanpercentile(valores, [2.5, 97.5])]


def somar(placares):
    total = Placar()
    for p in placares:
        total.incidentes = total.incidentes + p.incidentes
        total.episodios_falsos += p.episodios_falsos
        total.dias_sem_incidente += p.dias_sem_incidente
        total.dias_com_alarme_a_toa += p.dias_com_alarme_a_toa
    return total


def limiar_dos_mesmos_acertos(placar_no_limiar, regras, passos=400):
    """O maior limiar em que a rede ainda acha pelo menos tantos incidentes quanto as regras. É o que o sistema usa."""
    for limiar in np.linspace(1, 0, passos + 1).round(4):
        if placar_no_limiar(limiar).recall >= regras.recall:
            return float(limiar)
    return 0.0


def limiar_dos_mesmos_falsos(placar_no_limiar, regras, passos=400):
    """O menor limiar em que a rede não alarma à toa mais do que as regras, descendo a partir de 1.

    São dois tetos, os dois tirados do placar das regras: episódios falsos e dias com alarme à toa. Só o primeiro
    não basta: com limiar perto de zero todo dia tem alarme, tudo vira um episódio comprido, e a contagem de
    episódios falsos fica ótima. Pelo mesmo motivo a descida para na primeira vez que passa de um dos tetos.
    """
    escolhido = 1.0
    for limiar in np.linspace(1, 0, passos + 1).round(4):
        rede = placar_no_limiar(limiar)
        if rede.falsos_por_100_dias > regras.falsos_por_100_dias or rede.dias_a_toa > regras.dias_a_toa:
            return escolhido
        escolhido = float(limiar)
    return escolhido
