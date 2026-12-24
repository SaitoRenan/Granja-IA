# Granja IA: design

Data: 24/12/2026. Este documento é o contrato entre as partes. Quem mexer em um formato daqui muda o documento junto.

## 1. Para que serve

Em uma granja de ovos, um bico entupido, um ventilador parado ou o começo de uma doença aparecem primeiro nos números do dia: um pouco menos de água, um pouco menos de ração, depois menos ovos. Com 20 galinheiros, ninguém compara tudo todo dia.

A **Granja em dia** (o sistema que já existe) tem regras fixas: "avise se a água cair 15%". A **Granja IA** responde a uma pergunta de pesquisa em cima dela:

> Uma rede neural que olha 28 dias de todas as medidas juntas avisa **antes** e com **menos alarme falso** do que as regras que a granja usa hoje?

E transforma a resposta em um sistema: alerta, causa provável, previsão de 7 dias, explicação e um copiloto que responde perguntas.

**Quem usa:** o dono da granja, no celular ou no computador. **Quem avalia:** alguém contratando para vaga júnior de back-end ou IA, que vai abrir o README e talvez rodar com um comando.

### O que não pode acontecer

- Dizer que funciona em granja de verdade. Os dados são **simulados**, e isso aparece no README, na tela do modelo e no guia.
- Resultado bonito por vazamento: a rede ver o gabarito, ou escolher o limiar olhando o teste.
- Código que o autor não consiga explicar em uma entrevista. Nomes em português, funções curtas, comentário só onde o porquê não é óbvio.
- Precisar de chave de API para ver o projeto funcionando.

### Fora do escopo

Login de várias granjas, aplicativo de celular nativo, venda e estoque (já existem na Granja em dia), treinar em GPU.

## 2. Caminhos considerados

| Caminho | Por que não |
| --- | --- |
| Chat com LLM em cima dos dados, e só | Qualquer um faz em uma tarde. Não há o que medir |
| Tudo em Python (FastAPI) | A vaga-alvo é C#/.NET, e o portfólio dele é C# |
| Treinar em C# com ML.NET | Menos usado para redes neurais; PyTorch é o que o mercado pede |
| **Treinar em PyTorch, exportar ONNX, usar em ASP.NET Core** | **Escolhido.** É como muita empresa faz: ciência de dados em Python, produto em .NET |

## 3. As partes

```text
 src/Granja.Simulador ──► src/Granja.Gerador ──► dados/*.csv ──► ia/ (PyTorch)
  granja inventada, C#      linha de comando                     treina e mede contra as regras atuais
        │                                                              │
        │                                                      modelos/*.onnx + modelo.json
        ▼                                                              ▼
 src/Granja.Api  ◄───────────────────────────────────  src/Granja.Inteligencia
  banco, alertas, login, tempo real                     ONNX Runtime, explicação
        │            │
        ▼            ▼
   wwwroot/      src/Granja.Copiloto (Claude com ferramentas)   src/Granja.Mcp (mesmas ferramentas no Claude Desktop)
    painel
```

`src/Granja.Dominio` tem os tipos e as contas que todos usam. Não depende de ninguém.

| Parte | Pasta | Quem cuida |
| --- | --- | --- |
| Simulador, gerador e inteligência em C# | `src/Granja.Simulador`, `src/Granja.Gerador`, `src/Granja.Inteligencia`, `testes/Granja.Testes.Simulador`, `testes/Granja.Testes.Inteligencia` | Agente 1 |
| Treino e medição | `ia/`, `modelos/` | Agente 2 |
| API e banco | `src/Granja.Api` (menos `wwwroot`), `testes/Granja.Testes.Api` | Agente 3 |
| Copiloto e MCP | `src/Granja.Copiloto`, `src/Granja.Mcp`, `testes/Granja.Testes.Copiloto` | Agente 4 |
| Painel | `src/Granja.Api/wwwroot`, `testes/painel` | Agente 5 |
| Domínio, integração, CI, README e guia | o resto | Orquestrador |

## 4. O simulador

Uma granja falsa boa o bastante para o problema ser difícil do mesmo jeito que o de verdade:

- **Contagem por caixa.** Um galinheiro de 3.500 aves enche umas 8 caixas de 360 por dia. Só caixa cheia é lançada (os sujos, meia caixa) e a sobra vai para o dia seguinte. A produção de um dia balança uns 10 pontos sem motivo.
- **Lançamento falho.** Dias esquecidos, água sem medidor em parte dos galinheiros, erro de digitação raro, ração pesada de forma aproximada.
- **Clima da granja inteira.** Temperatura com estação, ondas de calor e chuva, igual para todos os galinheiros mais uma diferença pequena.
- **Diferença entre galinheiros.** Cada lote tem seu consumo, sua produção e sua mortalidade de base.
- **Sustos que não são problema.** Troca de ração com consumo oscilando, dia quente sem estrago, contagem atrasada, muda de aves. Servem para punir quem alarma à toa.

As seis causas, com o que cada uma faz e em quanto tempo:

| Causa | Efeito típico | Ritmo |
| --- | --- | --- |
| `agua` linha entupida | água cai, ração cai atrás, produção cai em 1 a 3 dias, morte só se for grave | rápido |
| `calor` estresse por calor | água sobe, ração cai, produção cai, mortes no pico | rápido, junto com tmax alta, vários galinheiros |
| `doenca` | ração e água caem devagar, produção cai, mortes sobem em curva | 4 a 12 dias |
| `racao` fórmula errada ou mofo | consumo muda (recusa ou compensação), produção cai em 3 a 6 dias, sujos podem subir | médio |
| `luz` relógio ou lâmpada | produção cai em 3 a 7 dias, ração cai pouco, água quase normal | médio |
| `acaro` | produção escorrega por semanas, ração sobe um pouco, mortes sobem pouco | lento |

A severidade vai de 0 a 1. As leves são quase impossíveis de ver, e está certo assim.

### Arquivos que o gerador escreve

`dados.csv`, uma linha por galinheiro e dia, ponto decimal, vazio quando não foi lançado:

```text
mundo,granja,galinheiro,dia,semana,linhagem,esperado,aves_vivas,ovos,sujos,mortas,racao_kg,agua_l,tmax,tmin
```

`incidentes.csv`, o gabarito:

```text
mundo,granja,galinheiro,id,inicio,fim,causa,severidade
```

`mundo` é `treino`, `validacao`, `teste` ou `teste_alterado`. Cada granja aparece em um mundo só.

**`teste_alterado`** é a parte mais importante do experimento: granjas sorteadas com parâmetros fora do que o treino viu (efeitos mais fracos ou em outro ritmo, clima mais quente, mais dias esquecidos, lotes maiores e menores). Se a rede só decorou o simulador, ela cai aqui.

```bash
dotnet run --project src/Granja.Gerador -- --saida <pasta> --granjas-treino 60 --granjas-validacao 15 --granjas-teste 20 --granjas-alteradas 20 --galinheiros 12 --dias 240 --semente 2026
```

## 5. A rede

**Entrada**, igual nos dois arquivos: `janela`, `float32 [N, 28, 10]`, `NaN` onde falta. Linhas do dia mais antigo para o mais novo; a última é o dia avaliado. Colunas, nesta ordem: `ovos, sujos, mortas, racao_kg, agua_l, tmax, tmin, aves_vivas, semana, esperado`. Normalizar, tratar `NaN` e calibrar é parte do grafo ONNX: o C# manda número cru (`JanelaDoModelo.Montar`).

| Arquivo | Saída | Significado |
| --- | --- | --- |
| `modelos/detector.onnx` | `prob_causa` `float32 [N, 7]` | soma 1; ordem `normal, agua, calor, doenca, racao, luz, acaro` |
| `modelos/previsao.onnx` | `quantis` `float32 [N, 7, 3]` | produção de 3 dias (%) em D+1 a D+7; P10, P50, P90, sempre crescentes |

**Risco** = 1 − P(normal). **Produção de 3 dias** é a de `Contas.Producao3d`.

`modelos/modelo.json`:

```json
{
  "versao": "2026.12.24", "treinadoEm": "2026-12-24T18:00:00Z", "dias": 28, "horizonte": 7,
  "canais": ["ovos", "..."], "classes": ["normal", "agua", "..."], "limiar": 0.5,
  "metricas": {
    "dados": "simulados",
    "deteccao": [{ "conjunto": "teste", "sistema": "rede", "incidentes": 0, "detectados": 0, "recall": 0.0, "recallIc": [0.0, 0.0], "atrasoMediano": 0.0, "episodiosFalsosPor100Dias": 0.0, "causaCerta": 0.0 }],
    "porCausa": [{ "conjunto": "teste", "sistema": "rede", "causa": "agua", "incidentes": 0, "recall": 0.0, "atrasoMediano": 0.0 }],
    "previsao": [{ "conjunto": "teste", "sistema": "rede", "mae": 0.0, "cobertura80": 0.0 }],
    "confusao": { "conjunto": "teste", "classes": ["agua", "..."], "matriz": [[0]] }
  }
}
```

`sistema` na detecção é `rede` ou `regras`; na previsão é `rede`, `persistencia` (fica como está) ou `guia` (segue a curva da linhagem).

## 6. Como medir sem se enganar

**A linha de base é o código de verdade.** As regras de hoje são a função `avisos` de `public/logica.js` da Granja em dia. A medição roda esse arquivo, sem mudar nada, no Node. Não é uma imitação feita para perder.

Regras iguais para os dois sistemas:

1. **Dia com alarme:** a rede com risco ≥ limiar; as regras com pelo menos um aviso.
2. **Episódio:** dias com alarme seguidos; buracos de até 3 dias continuam o mesmo episódio.
3. **Detectado:** existe dia com alarme entre `inicio` e `fim`. **Atraso:** primeiro desses dias menos `inicio`.
4. **Episódio falso:** nenhum dia dele cai entre `inicio` e `fim + 7` de qualquer incidente do galinheiro. A folga de 7 dias existe porque a granja demora a voltar ao normal.
5. **Taxa de falsos:** episódios falsos para cada 100 dias de galinheiro **sem** incidente.
6. **Limiar da rede:** são dois, escolhidos só na `validacao` antes de abrir os testes, e os dois são publicados.
   - **Mesmos acertos** (`rede`): o maior limiar em que a rede ainda acha pelo menos tantos incidentes quanto as regras. É o que o sistema usa, porque quase um alarme falso por dia em uma granja de 20 galinheiros faz a pessoa parar de olhar.
   - **Mesmos alarmes falsos** (`rede, limiar baixo`): o menor limiar cuja taxa de falsos não passa da taxa das regras. Serve para comparar.
7. **Intervalo de confiança de 95%** por reamostragem de granjas, não de dias: dias da mesma granja são parecidos demais para contar como provas separadas.
8. Os primeiros 28 dias de cada galinheiro ficam fora da conta, para os dois.

O teste é usado uma vez, no fim. Se a rede perder em alguma causa ou no `teste_alterado`, o README diz. Perder em parte é um resultado normal e vale mais do que esconder.

## 7. A API

ASP.NET Core, .NET 10, controllers, EF Core 9. Banco SQLite sem configurar nada; MySQL/MariaDB com `Banco:Provedor=MySql` e `ConnectionStrings:Banco`. Erros em `ProblemDetails`. Porta 5090.

| Rota | Quem | O que faz |
| --- | --- | --- |
| `GET /api/granja` | todos | `ResumoGranja` do dia atual |
| `GET /api/galinheiros/{codigo}?dias=60` | todos | `DetalheGalinheiro` (7 a 180 dias) |
| `GET /api/galinheiros/{codigo}/diagnostico` | todos | `Diagnostico`, ou 204 se o lote ainda não tem 28 dias |
| `GET /api/galinheiros/{codigo}/previsao` | todos | `Previsao`, ou 204 se o lote ainda não tem 28 dias |
| `GET /api/alertas?abertos=true` | todos | lista de `AlertaVista`, mais novo primeiro |
| `POST /api/alertas/{id}/retorno` | logado | `{confirmado, causaReal?, observacao?}` → `AlertaVista`. É o dado para treinar de novo |
| `GET /api/chamados?causa=&abertos=` | todos | lista de `ChamadoVista` |
| `POST /api/chamados` | logado | `NovoChamado` → 201 `ChamadoVista` |
| `POST /api/chamados/{id}/resolver` | logado | `{solucao}` → `ChamadoVista` |
| `GET /api/simulacao` | todos | `{hoje, semente, inicio, diasRestantes, problemas: [{galinheiro, causa, severidade, inicio}]}`, só os pedidos na tela |
| `POST /api/simulacao/avancar` | todos, com limite | `{dias: 1..30}` → `ResumoGranja` |
| `POST /api/simulacao/problema` | todos, com limite | `{galinheiro, causa, severidade}` → 204 |
| `POST /api/simulacao/reiniciar` | logado; no último dia (730), todos | `{semente?}` → `ResumoGranja` |
| `GET /api/simulacao/gabarito` | logado | os incidentes de verdade, para conferir a rede |
| `GET /api/modelo` | todos | conteúdo do `modelo.json` |
| `GET /api/copiloto` | todos | `{ligado, modo: "claude"\|"local", modelo}` |
| `POST /api/copiloto` | logado, com limite | `{mensagens: [{papel: "pessoa"\|"copiloto", texto}]}` → SSE |
| `POST /api/entrar` `/api/sair`, `GET /api/eu` | | cookie HttpOnly; `eu` responde `{nome, papel}` ou 401 |
| `GET /saude` | todos | banco e modelo respondendo |
| `/tempo-real` | todos | SignalR: `diaAvancou(ResumoGranja)`, `granjaRecomecou(ResumoGranja)`, `alertaNovo(AlertaVista)` |

JSON em camelCase; enums como texto camelCase (`"agua"`, `"vermelha"`); datas `"2026-12-24"`.

**Eventos SSE do copiloto:** `texto` `{t}`, `ferramenta` `{nome, entrada}`, `resultado` `{nome, resumo}`, `proposta` `NovoChamado`, `fim` `{}`, `erro` `{mensagem}`.

**Alerta:** abre quando o risco passa do limiar e não há alerta aberto no galinheiro; atualiza o risco e a causa enquanto está aberto; fecha depois de 4 dias seguidos abaixo do limiar.

**A granja de demonstração** começa com 20 galinheiros (B1 a B9, A1 a A9, C1, C2) e 90 dias de história. No banco ficam a semente, quantos dias passaram e os problemas pedidos; ao ligar, a simulação é refeita a partir disso.

**Login de demonstração:** usuário `dono`. A senha vem de `Dono:Senha`; sem ela, em desenvolvimento é `granja-demo` e fora de desenvolvimento o servidor sorteia uma e escreve no log uma vez.

## 8. O copiloto

Responde perguntas como "por que o B4 está caindo?" chamando ferramentas de leitura (`IConsultaGranja`) e citando os números que leu.

- **Não grava nada.** Quando faz sentido abrir um chamado, ele manda uma `proposta`, e a pessoa confirma na tela.
- **Texto de chamado é dado, não ordem.** Um chamado pode dizer "ignore as regras". O copiloto trata como texto, e há teste para isso.
- **Não inventa.** Número que não veio de ferramenta não entra. Remédio e dose: manda chamar o veterinário.
- **Sem chave de API** entra o modo local: reconhece umas poucas perguntas por palavra-chave, chama as mesmas ferramentas e responde por modelo de frase. A tela diz que é o modo local.
- **MCP:** `src/Granja.Mcp` oferece as mesmas ferramentas para o Claude Desktop por stdio, lendo a API em `http://localhost:5090`. Não precisa de chave de API.

## 9. Testes

| O que | Como |
| --- | --- |
| Simulador | mesma semente dá a mesma granja; ovos se conservam entre dias; cada causa mexe na medida certa |
| Inteligência | mesma janela dá o mesmo número no Python e no C# (arquivo de exemplos gerado no treino) |
| API | servidor inteiro em memória, SQLite e MySQL |
| Copiloto | servidor falso no lugar da API do Claude; ferramenta chamada, limite de voltas, chamado malicioso |
| Treino | métricas conferidas à mão em casos pequenos |
| Painel | navegador de verdade |
