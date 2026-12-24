# Granja IA

**Uma rede neural que vigia os galinheiros de uma granja de ovos.** Ela lê os últimos 28 dias de cada galinheiro, avisa quando algo parece errado, diz a causa provável e prevê os próximos 7 dias de produção. Treinada em PyTorch, exportada para ONNX e servida por ASP.NET Core no .NET 10.

[Read in English](README.md)

> **Todos os dados são simulados.** A granja, as galinhas e os problemas vêm de um simulador que está neste repositório. Em granja de verdade ela ainda não foi testada.

![O painel: o mapa com 20 galinheiros, quatro deles em vermelho](docs/imagens/dashboard.png)

| Um galinheiro | O desafio |
| --- | --- |
| ![Produção, risco, água e previsão de 7 dias de um galinheiro com problema de água](docs/imagens/hen-house.png) | ![A rede acha um problema de água escondido](docs/imagens/challenge.png) |

## O que faz

- **Avisa:** um risco por galinheiro, todo dia, a partir de ovos, sujos, mortes, ração, água e temperatura.
- **Diz por quê:** seis causas possíveis (água, calor, doença, ração, luz e ácaro), as medidas que mais pesaram e a lista do que conferir.
- **Prevê:** a produção dos próximos 7 dias, com uma faixa de 80% em vez de um número só.
- **Desafio:** cause um problema escondido em um galinheiro, passe os dias e veja quanto a rede demora para perceber.
- **Copiloto:** responde perguntas em português. Com uma chave da Anthropic, usa o Claude com ferramentas. Sem chave, responde as perguntas comuns com regras fixas, sem custo.
- **Servidor MCP:** as mesmas ferramentas, só de leitura, dentro do Claude Desktop.

## A rede ganha das regras antigas?

Em parte, e o projeto mostra onde ela não ganha. O adversário é o código de avisos da [Granja em dia](https://github.com/SaitoRenan/granja-em-dia), meu sistema anterior, sem nenhuma mudança.

| | Granjas parecidas com as do treino | | Granjas diferentes | |
| --- | --- | --- | --- | --- |
| | **Rede** | **Regras** | **Rede** | **Regras** |
| Problemas achados | 92% | 94% | **77%** | **93%** |
| Alarmes falsos a cada 100 dias normais | 2,4 | 4,0 | 3,4 | 3,9 |
| Causa certa, entre os achados | 65% | 44% | 50% | 26% |
| Dias até o aviso, na metade dos casos | 1 | 0 | 2 | 0 |

- Em granjas parecidas com as que estudou, ela acha quase o mesmo tanto de problemas com 42% menos alarmes falsos, e acerta mais a causa.
- Ela **não avisa antes** das regras.
- Em granjas que se comportam de outro jeito, ela **deixa passar muito mais problemas** do que as regras. Aprendeu bem o simulador, não qualquer granja.
- Os alarmes falsos das regras vêm quase todos de dois avisos que dependem de números escolhidos no simulador. Sem os dois, a vantagem nos alarmes falsos quase some. O que sobra é achar mais problemas: 12 pontos a mais nas granjas parecidas e 10 nas outras.
- Ração ruim ela quase nunca reconhece pelo nome (12% das vezes).

![Problemas achados contra alarmes falsos, para a rede em cada limiar e para as regras](docs/imagens/recall-vs-false-alarms.png)

O método, as margens de erro e o resultado por causa estão em [ia/RESULTADOS.md](ia/RESULTADOS.md).

## Decisões que valem a leitura

- **A rede recebe os números crus.** Normalizar e tratar o que falta acontece dentro do arquivo ONNX, então o Python e o C# nunca fazem contas diferentes. Um teste compara as respostas dos dois.
- **O adversário é código de verdade.** A rede compete com o JavaScript original das regras antigas, rodando no Node, e não com uma cópia que poderia ser feita para perder.
- **As granjas de teste são usadas uma vez.** O ponto em que o alerta abre é escolhido em outras granjas. Um segundo teste usa um simulador alterado, com granjas que se comportam de outro jeito.
- **O modelo de linguagem não muda nada.** As ferramentas dele só leem. O máximo que ele faz é propor um chamado, que uma pessoa confirma na tela.

## Rodar no computador

Você precisa do [SDK do .NET 10](https://dotnet.microsoft.com/download).

```bash
dotnet run --project src/Granja.Api
```

Abra http://localhost:5090. Não precisa configurar mais nada: o banco é um arquivo SQLite e a rede treinada já está em `modelos/`. Para abrir chamados e usar o copiloto, entre com `dono` / `granja-demo`. Essa senha só existe em desenvolvimento; em produção, o servidor sorteia uma e mostra no log uma vez.

Para o copiloto usar o Claude, guarde a sua chave fora do projeto. Isso gasta créditos da API:

```bash
dotnet user-secrets set "Copiloto:Chave" "SUA_CHAVE" --project src/Granja.Api
```

Para ligar no Claude Desktop, veja [src/Granja.Mcp/README.md](src/Granja.Mcp/README.md).

## Testar

```bash
dotnet test Granja.slnx
python -m pytest ia
node --test ia/testes/regras.test.js
node --test "testes/painel/**/*.test.*js"
```

Os testes de Python precisam dos pacotes de `ia/requirements.txt`. Os de C# também rodam no MySQL quando a variável `TESTE_MYSQL` tem uma conexão.

## Como foi feito

O problema e o sistema anterior são meus, do dia a dia de uma granja de família. A primeira versão deste código foi escrita pelo Claude, com cinco agentes trabalhando ao mesmo tempo, e os commits dizem isso. O [guia de estudo](docs/guia.md) é como eu aprendo cada parte, e o [design](docs/design.md) explica as escolhas.
