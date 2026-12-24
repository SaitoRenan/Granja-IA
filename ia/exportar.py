"""Escreve os arquivos que o C# usa: detector.onnx, previsao.onnx, modelo.json e exemplos.json.

uso: python exportar.py --dados <pasta dos csv> --trabalho <pasta do treino> --modelos <pasta modelos>
"""

import argparse
import json
from pathlib import Path

import numpy as np
import onnx
import onnxruntime
import torch

from dados import janelas, ler
from rede import CANAIS, CLASSES, DIAS, HORIZONTE, Detector, Previsao

SAIDAS = {"detector": "prob_causa", "previsao": "quantis"}


def exportar_onnx(rede, nome, pasta):
    """Um arquivo só, com os pesos dentro, e quantidade livre de janelas por chamada."""
    destino = Path(pasta) / f"{nome}.onnx"
    exemplo = torch.full((2, DIAS, len(CANAIS)), 1.0)
    programa = torch.onnx.export(
        rede.eval(), (exemplo,), dynamo=True, opset_version=20, verbose=False,
        input_names=["janela"], output_names=[SAIDAS[nome]],
        dynamic_shapes=({0: torch.export.Dim("n", min=1)},),
    )
    modelo = programa.model_proto
    # O exportador anota em cada nó a pilha de chamadas, com as pastas deste computador. Não serve para rodar.
    for item in [modelo, modelo.graph, *modelo.graph.node, *modelo.graph.value_info, *modelo.functions]:
        del item.metadata_props[:]
        item.doc_string = ""
    onnx.checker.check_model(modelo, full_check=True)
    onnx.save(modelo, str(destino))
    return destino


def rodar_onnx(caminho, janelas):
    opcoes = onnxruntime.SessionOptions()
    opcoes.intra_op_num_threads = 4
    sessao = onnxruntime.InferenceSession(str(caminho), opcoes, providers=["CPUExecutionProvider"])
    partes = [sessao.run(None, {"janela": janelas[i:i + 4096]})[0] for i in range(0, len(janelas), 4096)]
    return np.concatenate(partes)


def escrever_modelo_json(pasta, versao, treinado_em, limiar, metricas):
    conteudo = {"versao": versao, "treinadoEm": treinado_em, "dias": DIAS, "horizonte": HORIZONTE,
                "canais": CANAIS, "classes": CLASSES, "limiar": limiar, "metricas": metricas}
    (Path(pasta) / "modelo.json").write_text(json.dumps(conteudo, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def escrever_exemplos(pasta, janelas):
    """Janelas com a resposta certa, lida do próprio ONNX. O teste do C# confere se chega nos mesmos números."""
    janelas = janelas.astype(np.float32)
    causas = rodar_onnx(Path(pasta) / "detector.onnx", janelas)
    quantis = rodar_onnx(Path(pasta) / "previsao.onnx", janelas)
    conteudo = {
        "janelas": [[[None if np.isnan(v) else float(v) for v in dia] for dia in janela] for janela in janelas],
        "probCausa": causas.astype(float).tolist(),
        "quantis": quantis.astype(float).tolist(),
    }
    (Path(pasta) / "exemplos.json").write_text(json.dumps(conteudo) + "\n", encoding="utf-8")


def metricas_do_contrato(resultados):
    """Só os testes e só os campos combinados em docs/design.md. O resto está em RESULTADOS.md.

    A detecção leva os dois limiares da rede. As outras tabelas levam só `rede`, que é o limiar em uso.
    """
    da_deteccao = ["conjunto", "sistema", "incidentes", "detectados", "recall", "recallIc", "atrasoMediano",
                   "episodiosFalsosPor100Dias", "causaCerta"]
    campos = {"deteccao": da_deteccao, "regrasVariantes": da_deteccao,
              "porCausa": ["conjunto", "sistema", "causa", "incidentes", "recall", "atrasoMediano"],
              "previsao": ["conjunto", "sistema", "mae", "cobertura80"]}
    metricas = {"dados": "simulados"}
    for lista, nomes in campos.items():
        metricas[lista] = [{n: linha[n] for n in nomes} for linha in resultados[lista]
                           if linha["conjunto"] != "validacao" and (lista == "deteccao" or linha["sistema"] != "rede, limiar baixo")]
    metricas["confusao"] = resultados["confusao"]["teste"]
    return metricas


def escolher_exemplos(galinheiros):
    """Uma janela de cada causa e as situações que costumam quebrar conta: buraco, sem medidor, lote novo, dia vazio."""
    escolhidas, agua, ovos = [], CANAIS.index("agua_l"), CANAIS.index("ovos")
    for causa in CLASSES[1:]:
        g, i = next((g, i) for g in galinheiros for i in g.incidentes if i[2] == causa and i[0] >= DIAS and i[3] > 0.5)
        escolhidas.append(janelas(g)[(i[0] + i[1] + 1) // 2])
    com_medidor = next(g for g in galinheiros if not np.isnan(g.dias[:, agua]).all())
    sem_medidor = next(g for g in galinheiros if np.isnan(g.dias[:, agua]).all())
    j = janelas(com_medidor)
    buracos = np.isnan(j[DIAS:, :, ovos]).sum(axis=1)
    hoje_vazio = np.isnan(j[DIAS:, -1, ovos])
    escolhidas += [j[60], janelas(sem_medidor)[60], j[DIAS + buracos.argmax()], j[DIAS + hoje_vazio.argmax()], j[0], j[4]]
    return np.stack(escolhidas)


def principal():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("--dados", required=True)
    args.add_argument("--trabalho", required=True)
    args.add_argument("--modelos", required=True)
    opcoes = args.parse_args()
    trabalho = Path(opcoes.trabalho)
    Path(opcoes.modelos).mkdir(parents=True, exist_ok=True)
    resultados = json.loads((trabalho / "resultados.json").read_text(encoding="utf-8"))
    treino = json.loads((trabalho / "treino.json").read_text(encoding="utf-8"))

    galinheiros = ler(opcoes.dados, "teste")
    exemplos = escolher_exemplos(galinheiros)
    for classe, nome in ((Detector, "detector"), (Previsao, "previsao")):
        rede = classe()
        rede.load_state_dict(torch.load(trabalho / f"{nome}.pt"))
        caminho = exportar_onnx(rede, nome, opcoes.modelos)
        # O arquivo só vale se responder igual à rede que foi medida.
        muitas = np.concatenate([janelas(g) for g in galinheiros[:20]] + [exemplos]).astype(np.float32)
        with torch.no_grad():
            erro = np.abs(rede(torch.from_numpy(muitas)).numpy() - rodar_onnx(caminho, muitas)).max()
        print(f"{caminho.name}: maior diferença para o PyTorch em {len(muitas)} janelas: {erro:.1e}")
        if not erro < 1e-3:
            raise SystemExit(f"{nome}.onnx não responde igual ao PyTorch")

    escrever_modelo_json(opcoes.modelos, treino["versao"], treino["treinadoEm"], resultados["limiares"]["rede"],
                         metricas_do_contrato(resultados))
    escrever_exemplos(opcoes.modelos, exemplos)


if __name__ == "__main__":
    principal()
