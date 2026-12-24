"""A rede neural: recebe a janela crua de 28 dias e devolve a causa provável ou a previsão.

Tudo o que é conta (tratar o que falta, dividir por ave, comparar com o normal do galinheiro)
fica aqui dentro, para ir junto no arquivo .onnx. O C# só manda os números do jeito que foram lançados.
"""

import torch
import torch.nn.functional as F
from torch import nn

DIAS = 28
HORIZONTE = 7
CANAIS = ["ovos", "sujos", "mortas", "racao_kg", "agua_l", "tmax", "tmin", "aves_vivas", "semana", "esperado"]
CLASSES = ["normal", "agua", "calor", "doenca", "racao", "luz", "acaro"]
QUANTIS = [0.1, 0.5, 0.9]


def mediana(x, tem):
    """Mediana ao longo dos dias, só dos valores que existem. x e tem: [N, dias]. Devolve [N, 1].

    O que falta vira um número enorme, vai para o fim da fila, e a mediana é lida no meio dos que sobraram.
    Existe torch.nanmedian, mas ela não tem tradução para ONNX.
    """
    fila = torch.sort(torch.where(tem, x, torch.full_like(x, 1e9)), dim=1).values
    quantos = tem.sum(dim=1, keepdim=True)
    meio = torch.clamp(torch.div(quantos - 1, 2, rounding_mode="floor"), min=0)
    return torch.where(quantos > 0, torch.gather(fila, 1, meio), torch.zeros_like(fila[:, :1]))


def soma_movel(x, dias):
    """Soma de cada dia com os anteriores, até completar `dias`. x: [N, 28]."""
    return F.avg_pool1d(F.pad(x.unsqueeze(1), (dias - 1, 0)), dias, stride=1).squeeze(1) * dias


class Preparo(nn.Module):
    """Da janela crua para medidas comparáveis entre galinheiros. Não aprende nada, só faz conta."""

    MEDIDAS = 19
    RESUMO = 7

    def forward(self, janela):
        tem = ~torch.isnan(janela)
        cru = torch.where(tem, janela, torch.zeros_like(janela))
        ovos, sujos, mortas, racao, agua, tmax, tmin, aves, semana, esperado = cru.unbind(dim=2)
        t_ovos, t_sujos, t_mortas, t_racao, t_agua, t_tmax, t_tmin, t_aves, t_semana, t_esperado = tem.unbind(dim=2)
        por_ave = 1.0 / torch.clamp(aves, min=1.0)

        producao, t_producao = 100 * ovos * por_ave, t_ovos & t_aves
        gramas, t_gramas = 1000 * racao * por_ave, t_racao & t_aves
        ml, t_ml = 1000 * agua * por_ave, t_agua & t_aves
        mortes, t_mortes = 1000 * mortas * por_ave, t_mortas & t_aves

        # O normal do próprio galinheiro. É o que deixa comparar um lote que come muito com um que come pouco.
        normal_producao = mediana(producao, t_producao)
        normal_gramas = mediana(gramas, t_gramas)
        normal_ml = mediana(ml, t_ml)

        # Ovos são contados em caixas cheias, então um dia só balança uns 10 pontos sem motivo.
        # Somando 3 e 7 dias, a caixa que ficou para depois quase some.
        def producao_de(dias):
            soma_aves = soma_movel(torch.where(t_producao, aves, torch.zeros_like(aves)), dias)
            soma_ovos = soma_movel(torch.where(t_producao, ovos, torch.zeros_like(ovos)), dias)
            return 100 * soma_ovos / torch.clamp(soma_aves, min=1.0), soma_aves > 0

        producao3, t_producao3 = producao_de(3)
        producao7, t_producao7 = producao_de(7)

        def medida(valor, existe, limite=4.0):
            # O limite segura erro de digitação. O que falta vira 0, que aqui quer dizer "igual ao normal".
            return torch.where(existe, torch.clamp(valor, -limite, limite), torch.zeros_like(valor))

        medidas = torch.stack([
            medida((producao - normal_producao) / 10, t_producao),
            medida((producao3 - normal_producao) / 5, t_producao3),
            medida((producao7 - normal_producao) / 5, t_producao7),
            medida((producao7 - esperado) / 10, t_producao7 & t_esperado),
            medida((gramas / torch.clamp(normal_gramas, min=1.0) - 1) * 10, t_gramas),
            medida((ml / torch.clamp(normal_ml, min=1.0) - 1) * 10, t_ml),
            medida(torch.log1p(mortes), t_mortes),
            medida(20 * sujos / torch.clamp(ovos, min=1.0), t_sujos & t_ovos & (ovos > 0)),
            medida((tmax - 30) / 4, t_tmax),
            medida((tmin - 20) / 4, t_tmin),
            medida((esperado - 85) / 10, t_esperado, limite=8.0),
            medida((semana - 50) / 20, t_semana),
            t_producao.to(janela.dtype),
            t_sujos.to(janela.dtype),
            t_mortes.to(janela.dtype),
            t_gramas.to(janela.dtype),
            t_ml.to(janela.dtype),
            t_tmax.to(janela.dtype),
            t_aves.to(janela.dtype),
        ], dim=1)

        # O tamanho do normal também conta: um galinheiro pode estar ruim há semanas, sem cair hoje.
        existe = torch.ones_like(normal_producao, dtype=torch.bool)
        resumo = torch.cat([
            medida((normal_producao - 85) / 10, t_producao.any(dim=1, keepdim=True)),
            medida((normal_gramas - 110) / 10, t_gramas.any(dim=1, keepdim=True)),
            medida((normal_ml - 200) / 30, t_ml.any(dim=1, keepdim=True)),
            medida((semana[:, -1:] - 50) / 20, t_semana[:, -1:]),
            medida((torch.log(torch.clamp(aves[:, -1:], min=1.0)) - 8.2) * 2, t_aves[:, -1:]),
            medida(t_aves.to(janela.dtype).mean(dim=1, keepdim=True) * 2 - 1, existe),
            medida(t_ml.to(janela.dtype).mean(dim=1, keepdim=True) * 2 - 1, existe),
        ], dim=1)

        # De onde a previsão parte: a produção dos últimos 7 dias; sem ela, o normal; sem nada, o guia.
        guia = torch.where(t_esperado[:, -1:], esperado[:, -1:], torch.full_like(normal_producao, 85.0))
        base = torch.where(t_producao7[:, -1:], producao7[:, -1:],
                           torch.where(t_producao.any(dim=1, keepdim=True), normal_producao, guia))
        return medidas, resumo, base


class Corpo(nn.Module):
    """A parte que aprende: três convoluções procuram desenhos no tempo e duas camadas densas decidem.

    Cada convolução olha 5 dias. A segunda e a terceira pulam dias (dilatação 2 e 4), então a última
    enxerga a janela quase inteira com poucos pesos.
    """

    def __init__(self, saidas, largura=48, sorteio=0.2):
        super().__init__()
        self.tempo = nn.Sequential(
            nn.Conv1d(Preparo.MEDIDAS, largura, 5, padding=2), nn.ReLU(),
            nn.Conv1d(largura, largura, 5, padding=4, dilation=2), nn.ReLU(),
            nn.Conv1d(largura, largura, 5, padding=8, dilation=4), nn.ReLU(),
        )
        self.decide = nn.Sequential(
            nn.Dropout(sorteio),
            nn.Linear(largura * 4 + Preparo.RESUMO, 64), nn.ReLU(),
            nn.Dropout(sorteio),
            nn.Linear(64, saidas),
        )

    def forward(self, medidas, resumo):
        x = self.tempo(medidas)
        # Hoje, a última semana, a janela toda e o pico: o que mudou agora contra o que já era assim.
        juntos = torch.cat([x[:, :, -1], x[:, :, -7:].mean(dim=2), x.mean(dim=2), x.amax(dim=2), resumo], dim=1)
        return self.decide(juntos)


class Detector(nn.Module):
    """Chance de cada causa no último dia da janela."""

    def __init__(self, **opcoes):
        super().__init__()
        self.preparo = Preparo()
        self.corpo = Corpo(len(CLASSES), **opcoes)
        # Ajustada depois do treino, na validação: deixa "70%" querer dizer 7 em cada 10.
        self.register_buffer("temperatura", torch.tensor(1.0))

    def logitos(self, janela):
        medidas, resumo, _ = self.preparo(janela)
        return self.corpo(medidas, resumo)

    def forward(self, janela):
        return torch.softmax(self.logitos(janela) / self.temperatura, dim=1)


class Previsao(nn.Module):
    """Produção de 3 dias em D+1 a D+7, como mudança em cima da produção de hoje."""

    def __init__(self, **opcoes):
        super().__init__()
        self.preparo = Preparo()
        self.corpo = Corpo(HORIZONTE * 3, **opcoes)

    @staticmethod
    def montar(saida, base):
        meio, abaixo, acima = saida.reshape(-1, HORIZONTE, 3).unbind(dim=2)
        p50 = base + 5 * meio
        # softplus é sempre positivo, então P10 < P50 < P90 sem precisar ordenar nada depois.
        return torch.stack([p50 - 5 * F.softplus(abaixo) - 0.01, p50, p50 + 5 * F.softplus(acima) + 0.01], dim=2)

    def forward(self, janela):
        medidas, resumo, base = self.preparo(janela)
        return self.montar(self.corpo(medidas, resumo), base)
