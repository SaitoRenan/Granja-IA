import sys
from pathlib import Path

# Os testes importam os módulos de ia/ direto, sem instalar nada.
sys.path.insert(0, str(Path(__file__).parent.parent))
