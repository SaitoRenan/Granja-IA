# Resultados da rede

**Todos os dados são simulados.** Nenhum número daqui foi medido em uma granja de verdade. Eles dizem como a rede se sai contra as
regras no nosso simulador, e só isso.

## Em poucas linhas

- Em granjas parecidas com as do treino (`teste`), a rede acha quase tantos problemas quanto as regras (92,0% contra 93,8%; a diferença
  cabe no acaso) com 42% menos alarmes falsos, e acerta mais a causa (64,7% contra 43,9%).
- Ela **não avisa antes**. No limiar em uso, o atraso mediano é de 1 dia, e o das regras é 0.
- Em granjas diferentes das do treino (`teste_alterado`), a rede **perde das regras** em acertos: 77,2% contra 92,7%.
- Boa parte da vantagem nos alarmes falsos depende do simulador. Ver "O quanto isso depende do simulador".

## Como foi medido

| Conjunto | Granjas | Problemas que contam | Uso |
|---|---|---|---|
| treino | 60 | | ajustar os pesos |
| validacao | 15 | 363 | escolher a rede e os limiares |
| teste | 20 | 536 | medir uma vez, no fim |
| teste_alterado | 20 | 451 | medir uma vez, no fim |

Problemas que começam nos primeiros 28 dias não contam: a rede ainda não tem a janela inteira.

- **Regras**: o `referencia/logica.js` original, sem mudança, rodado em Node dia a dia.
- **Achou**: houve alarme em algum dia entre o começo e o fim do problema. Um alarme que já estava ligado antes também conta, e isso ajuda
  quem vive com o alarme ligado.
- **Falsos**: episódios de alarme que não encostam em nenhum problema, a cada 100 dias normais de galinheiro. Alarme até 7 dias depois do
  fim é perdoado, porque o efeito ainda aparece nos números.
- **Dias à toa**: de cada 100 dias normais, quantos tinham alarme sem motivo, com o mesmo perdão de 7 dias.
- **Alarme novo**: problemas achados por um alarme que começou depois do problema, não antes.
- **Causa certa**: entre os problemas achados, em quantos a causa apontada no primeiro dia de alarme era a verdadeira.
- Os intervalos são de 95%, com 2.000 sorteios de granjas inteiras. Dias da mesma granja se parecem, então sortear dias daria um intervalo
  estreito demais.

`teste` e `teste_alterado` foram medidos uma única vez, com pesos e limiares já fechados. Depois disso só mudaram o desenho das figuras,
um aviso do `comparar.py` e a criação da pasta de saída no `exportar.py`. Nenhum peso, limiar ou número mudou.

## Como o limiar foi escolhido

Só na validação, por duas regras fixas:

- `rede` (limiar **0,1575**, o que o sistema usa): o maior limiar que acha pelo menos tantos problemas quanto as regras.
- `rede, limiar baixo` (0,0875): o que mais acha sem passar das regras nem em alarmes falsos nem em dias à toa.

O segundo tem dois tetos por um motivo: contando só episódios, um alarme ligado o tempo todo é um episódio só e parece ótimo.

| Validação | Achou | Atraso mediano | Falsos/100 dias | Dias à toa | Alarme novo | Causa certa |
|---|---|---|---|---|---|---|
| regras | 90,1% | 1 | 4,31 | 17,9 | 66,9% | 38,8% |
| **rede** | 90,1% | 2 | 2,32 | 5,5 | 81,5% | 57,2% |
| rede, limiar baixo | 95,3% | 1 | 4,19 | 17,5 | 66,1% | 50,0% |

O limiar parece baixo porque só uns 11% dos dias têm problema, e o começo quase não aparece nos números.

### Vale a pena uma rede?

Na validação, com o mesmo critério de limiar (mesmos acertos das regras):

| Modelo | Achou | Falsos/100 dias | Dias à toa | Causa certa | Log-loss |
|---|---|---|---|---|---|
| regressão logística com médias | 90,4% | 3,50 | 13,2 | 35,4% | 0,413 |
| árvores (gradient boosting) com médias | 90,4% | 3,40 | 9,0 | 46,3% | 0,381 |
| rede | 90,1% | 2,32 | 5,5 | 57,2% | 0,334 |

Sim, mas o tipo de rede importa pouco. Em treinos curtos, convolução, GRU e camadas densas deram de 2,26 a 2,55 falsos, com limiares entre
0,1075 e 0,16. Ficou a convolução. O treino final usou uma semente só (2026), sem juntar várias redes. **A variação entre sementes não foi
medida.**

## Resultado nos dois testes

### `teste`: granjas parecidas com as do treino

| Sistema | Achou | Atraso mediano | Falsos/100 dias | Dias à toa | Alarme novo | Causa certa |
|---|---|---|---|---|---|---|
| regras | 93,8% (91,6 a 95,8) | 0 | 4,03 (3,75 a 4,32) | 19,8 | 61,4% | 43,9% |
| **rede** | 92,0% (90,0 a 93,9) | 1 | 2,35 (2,18 a 2,55) | 6,1 | 81,7% | 64,7% |
| rede, limiar baixo | 96,3% (94,5 a 97,8) | 1 | 4,08 (3,84 a 4,31) | 17,9 | 69,8% | 55,4% |

Rede menos regras, granja a granja: acertos −1,9 ponto (−4,2 a +0,8), falsos −1,68 (−1,97 a −1,39), causa certa +20,8 pontos (+15,0 a +27,0).

### `teste_alterado`: granjas fora do que o treino viu

Efeitos com 50% a 75% da força e em outro ritmo, clima mais quente, mais dias esquecidos, lotes maiores e menores.

| Sistema | Achou | Atraso mediano | Falsos/100 dias | Dias à toa | Alarme novo | Causa certa |
|---|---|---|---|---|---|---|
| regras | 92,7% (88,9 a 95,9) | 0 | 3,93 (3,56 a 4,32) | 39,0 | 45,7% | 26,1% |
| **rede** | 77,2% (71,1 a 82,4) | 2 | 3,37 (3,23 a 3,52) | 10,1 | 68,7% | 49,7% |
| rede, limiar baixo | 88,7% (85,4 a 91,7) | 1 | 4,46 (4,27 a 4,67) | 24,5 | 60,3% | 42,8% |

Rede menos regras: acertos **−15,5 pontos** (−21,7 a −10,4), falsos −0,56 (−0,93 a −0,22), causa certa +23,6 pontos (+19,0 a +28,4).

As regras acham mais, mas com alarme em 39 de cada 100 dias normais: em mais da metade dos problemas, o alarme já estava ligado antes ou
não houve alarme. O limiar da rede também deixa de servir. Vendo a curva depois da medição, com limiar 0,06 ela acharia 95,1%, com 42,2 dias
à toa, perto das regras. Esse limiar não foi usado em nada, porque escolher olhando o teste seria trapaça.

![Acertos e alarmes falsos](../docs/imagens/recall-vs-false-alarms.png)

## Por causa: onde a rede perde

| Causa | `teste`: rede | regras | atraso rede | regras | `teste_alterado`: rede | regras | atraso rede | regras |
|---|---|---|---|---|---|---|---|---|
| água | 85,0% | 86,9% | 1 | 1 | 65,9% | 81,3% | 1 | 1 |
| calor | 96,1% | 100,0% | 0 | 0 | 100,0% | 100,0% | 0 | 0 |
| doença | 97,5% | 96,2% | 4 | 2 | 94,1% | 98,5% | 5,5 | 1 |
| ração | 94,2% | 92,8% | 2 | 2 | 63,4% | 90,1% | 3 | 1 |
| luz | 78,1% | 87,5% | 4,5 | 1 | 59,7% | 92,2% | 4 | 1 |
| ácaro | 98,4% | 95,3% | 10 | 4 | 82,0% | 96,7% | 8 | 1 |

- **Luz** é o ponto fraco: a rede perde nos dois testes, em acertos e em atraso.
- **Doença e ácaro**: no `teste` ela acha tanto quanto as regras, mas dias depois.
- No `teste_alterado` ela só empata no calor. Em todas as outras causas acha menos.
- **Ração ruim** quase nunca recebe o nome certo: 12% no `teste`. A rede costuma dizer ácaro, água ou doença.

![Acertos e atraso por causa](../docs/imagens/by-cause.png)

![Causa apontada pela rede](../docs/imagens/confusion-matrix.png)

## O quanto isso depende do simulador

Quase todos os alarmes à toa das regras vêm de dois avisos, `calor` (passou de 32 °C) e `guia` (5 pontos abaixo do guia da linhagem). A
frequência dos dois depende da temperatura e do rendimento que escolhemos no simulador. Por isso medimos também as regras sem eles:

| Sistema | `teste`: achou | falsos | dias à toa | atraso | `teste_alterado`: achou | falsos | dias à toa | atraso |
|---|---|---|---|---|---|---|---|---|
| regras | 93,8% | 4,03 | 19,8 | 0 | 92,7% | 3,93 | 39,0 | 0 |
| regras sem calor | 90,3% (87,7 a 92,8) | 3,58 | 14,2 | 1 | 79,6% (75,8 a 82,7) | 3,96 | 22,1 | 2 |
| regras sem guia | 87,7% (84,1 a 90,5) | 3,62 | 11,5 | 1 | 89,4% (85,6 a 92,8) | 4,56 | 29,8 | 1 |
| regras sem calor e guia | 79,7% (75,6 a 83,6) | 2,60 | 5,0 | 1 | 67,2% (63,7 a 70,5) | 3,32 | 9,5 | 2 |
| **rede** | 92,0% | 2,35 | 6,1 | 1 | 77,2% | 3,37 | 10,1 | 2 |

Sem os dois avisos, a vantagem em alarmes falsos quase some: 0,24 a menos no `teste` (0,04 a 0,44) e empate no `teste_alterado`. Em dias à toa a
rede fica até um pouco pior no `teste`. O que sobra é achar mais problemas: +12,3 pontos (+8,9 a +16,0) e +10,0 pontos (+3,8 a +15,1).

No `teste_alterado`, as regras sem `calor` já acham um pouco mais que a rede em uso, com o dobro dos dias à toa. E as regras sem `guia` empatam
com a rede de limiar baixo: 89,4% contra 88,7%, com falsos parecidos.

O calor também favorece as regras por construção: no simulador, todo calor que faz estrago passa dos 32 °C.

## O risco é uma probabilidade?

| Risco que a rede deu | Dias com problema, `teste` | Dias com problema, `teste_alterado` |
|---|---|---|
| 0% a 10% | 4,9% | 7,6% |
| 10% a 30% | 16,6% | 13,3% |
| 30% a 50% | 41,7% | 22,4% |
| 50% a 70% | 58,4% | 33,0% |
| 70% a 90% | 75,9% | 49,3% |
| 90% a 100% | 92,5% | 86,7% |

No `teste`, sim. No `teste_alterado`, não: quando ela diz de 50% a 70%, só um terço dos dias tem problema.

## Previsão da produção dos próximos 7 dias

Erro médio em pontos de produção (ovos por 100 aves). A faixa deveria conter 80% dos valores.

| Previsão | `teste`: erro | na faixa | largura | `teste_alterado`: erro | na faixa | largura |
|---|---|---|---|---|---|---|
| **rede** | 1,96 | 81,4% | 5,9 | 2,32 | 74,8% | 5,9 |
| repetir a média de 7 dias | 2,52 | 80,4% | 7,3 | 2,74 | 75,3% | 7,3 |
| média de 7 dias seguindo o guia | 2,52 | 80,4% | 7,3 | 2,74 | 75,3% | 7,3 |

Usamos a média de 7 dias porque, na validação, ela erra menos que a de 3 (2,60 contra 2,80). A comparação fica mais difícil para a rede.
No `teste_alterado` a faixa sai estreita demais nas três.

## Um problema, dia a dia

O exemplo saiu de uma regra, não do olho: a doença do `teste` com gravidade mais perto de 0,5.

![Uma doença, dia a dia](../docs/imagens/one-incident.png)

## O que estes números não dizem

- Não dizem que a rede funciona em uma granja real. Para isso é preciso medir com dados reais.
- A rede aprendeu com o mesmo simulador do `teste`. O `teste_alterado` muda os parâmetros, não o jeito como o simulador funciona.
- No simulador, dois problemas nunca acontecem juntos no mesmo galinheiro. Na vida real acontecem.
- O efeito de doença, luz e ácaro continua umas 3 semanas depois do fim. Um alarme novo nesse tempo, passados os 7 dias de perdão, conta como falso para
  todos.

## Como refazer

Na raiz do projeto, gere os dados e instale o que o Python precisa:

```
dotnet run --project src/Granja.Gerador -- --saida <dados> --granjas-treino 60 --granjas-validacao 15 --granjas-teste 20 --granjas-alteradas 20 --galinheiros 12 --dias 240 --semente 2026
pip install -r ia/requirements.txt
```

Depois, um comando treina, compara, mede, exporta e desenha:

```
python ia/refazer.py --dados <dados> --trabalho <pasta de trabalho>
```

Precisa também do Node. O treino levou 13,6 minutos em 4 threads, sem placa de vídeo, com o computador ocupado; a medição, 3. O comando troca
os arquivos de `modelos/` e `docs/imagens/`. Os testes: `python -m pytest ia/testes` e `node --test ia/testes/regras.test.js`.
