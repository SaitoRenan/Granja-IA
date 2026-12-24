"""Refaz tudo a partir dos CSV: treina, compara, mede, exporta e desenha.

uso: python refazer.py --dados <pasta dos csv> --trabalho <pasta para os arquivos do meio do caminho>
"""

import argparse
import subprocess
import sys
from pathlib import Path

AQUI = Path(__file__).parent


def rodar(programa, **opcoes):
    print(f"\n== {programa}", flush=True)
    argumentos = [texto for nome, valor in opcoes.items() for texto in (f"--{nome}", str(valor))]
    subprocess.run([sys.executable, str(AQUI / programa), *argumentos], check=True)


args = argparse.ArgumentParser(description=__doc__)
args.add_argument("--dados", required=True)
args.add_argument("--trabalho", required=True)
opcoes = args.parse_args()

rodar("treinar.py", dados=opcoes.dados, saida=opcoes.trabalho)
rodar("comparar.py", dados=opcoes.dados, saida=opcoes.trabalho)
rodar("avaliar.py", dados=opcoes.dados, trabalho=opcoes.trabalho)
rodar("exportar.py", dados=opcoes.dados, trabalho=opcoes.trabalho, modelos=AQUI.parent / "modelos")
rodar("figuras.py", trabalho=opcoes.trabalho, imagens=AQUI.parent / "docs" / "imagens")
