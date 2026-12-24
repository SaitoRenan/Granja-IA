# Guia de estudo da Granja IA

Este guia é para você conseguir explicar o projeto inteiro em uma entrevista, com as suas palavras. Ele tem a ordem de leitura, exercícios e as perguntas que costumam aparecer.

## 1. A ideia

Um galinheiro com problema dá sinais antes de a produção cair: elas bebem menos, comem menos, morrem mais. A Granja IA olha os últimos 28 dias de cada galinheiro e responde três coisas:

1. **Tem algo errado?** O risco, de 0 a 100%.
2. **O que deve ser?** Água, calor, doença, ração, luz ou ácaro.
3. **E agora?** A produção prevista para os próximos 7 dias.

Os dados são **simulados**. Nenhum número é de uma granja de verdade. Diga isso antes que perguntem.

## 2. O caminho de um dia

```text
Granja.Simulador      inventa o dia: ovos, água, ração, mortes, temperatura
        ↓
Granja.Dominio        monta a janela: 28 dias x 10 números
        ↓
Granja.Inteligencia   roda detector.onnx e previsao.onnx, treinadas em Python
        ↓
Granja.Api            grava, abre ou fecha alertas e avisa o painel
        ↓
wwwroot/ (painel)     mostra. O copiloto responde perguntas usando a mesma API
```

A pasta `ia/` não roda no site. Ela treina a rede e escreve a pasta `modelos/`, que o C# lê.

## 3. As palavras que você precisa saber

| Palavra | O que quer dizer aqui |
| --- | --- |
| **Rede neural** | Uma conta com milhares de números ajustáveis, os pesos. Treinar é ajustar esses números até a resposta ficar boa |
| **Treino, validação e teste** | Três grupos de granjas diferentes. O treino ensina, a validação escolhe entre opções, e o teste dá a nota final, uma vez só |
| **Janela** | Os últimos 28 dias de um galinheiro. É a única coisa que a rede vê |
| **Convolução** | Um filtro que passa pelos dias procurando um desenho, como "a água caiu e dois dias depois os ovos caíram" |
| **Limiar** | O risco a partir do qual vira alerta. Baixo demais dá alarme à toa; alto demais deixa problema passar |
| **Recall** | De cada 100 problemas que existiram, quantos o sistema viu |
| **Alarme falso** | Alerta em um galinheiro que não tinha nada |
| **Linha de base** | O método simples que a rede precisa vencer. Aqui são as regras de verdade da Granja em dia |
| **ONNX** | Um formato de arquivo para redes neurais. Deixa treinar em Python e usar em C# |
| **P10, P50 e P90** | A faixa da previsão. O P50 é o palpite do meio, e o valor real deve cair entre o P10 e o P90 em 8 de cada 10 dias |
| **Ferramenta (tool use)** | Uma função que o modelo de linguagem pode pedir para o programa rodar. Ele pede, o C# roda e devolve o resultado |
| **MCP** | Um padrão para outros programas, como o Claude Desktop, usarem essas mesmas ferramentas |

## 4. Por onde começar a ler

Leia nesta ordem. Cada passo só usa o que veio antes.

1. `src/Granja.Dominio/Dados.cs` e `Contas.cs`: o que é um dia de galinheiro e as contas básicas.
2. `src/Granja.Dominio/JanelaDoModelo.cs`: como 28 dias viram a entrada da rede. São 45 linhas e é o arquivo mais importante do projeto.
3. `src/Granja.Api/Services/RegraDeAlerta.cs`: quando um alerta abre e fecha.
4. `src/Granja.Api/Program.cs` e `Controllers/`: os endereços da API. Você já conhece isso do Jiu-Jitsu.
5. `src/Granja.Inteligencia/InteligenciaOnnx.cs`: o C# chamando a rede.
6. `ia/rede.py`: a rede. Leia a classe `Corpo` primeiro e deixe a `Preparo` para depois.
7. `ia/metricas.py`: como se decide quem ganhou.
8. `src/Granja.Copiloto/Claude/CopilotoClaude.cs`: o laço de ferramentas.

**O que muda em relação ao Jiu-Jitsu:** lá o SQL era escrito à mão, com Dapper. Aqui quem escreve o SQL é o **Entity Framework Core**: você descreve as tabelas em C# (`src/Granja.Api/Models/Tabelas.cs`) e ele cria o banco pelas migrations.

## 5. Exercícios

Faça sem ajuda de IA. O resultado de cada um dá para conferir.

**1. Veja a rede trabalhar.** Ligue o site e entre na tela Desafio. Cause um problema de água em um galinheiro, avance os dias e anote quantos dias o alerta levou para aparecer. Depois repita com ácaro. Qual demora mais, e por quê? A resposta está em `src/Granja.Simulador/Problemas.cs`.

**2. Quebre uma regra e veja o teste pegar.** Em `RegraDeAlerta.cs`, troque `DiasParaFechar` de 4 para 1 e rode os testes da API. Algum tem de falhar. Leia o nome dele, explique por que falhou e desfaça.

**3. Troque dois números de lugar.** Em `JanelaDoModelo.cs`, troque a posição da água com a da ração e rode os testes do domínio. Esse é o erro mais perigoso do projeto: sem teste, a rede receberia água no lugar de ração e responderia bobagem sem dar erro nenhum. Desfaça no fim.

**4. Faça a conta na mão.** Um galinheiro tem 4.000 aves e juntou 3.600 ovos ontem e 3.240 hoje. Qual é a produção de cada dia, e a dos dois dias juntos? Confira com `Contas.Producao` e `Contas.Producao3d`.

**5. Um commit seu.** Escolha uma coisa pequena e faça sozinho, do teste até a tela. Uma ideia: mostrar no painel há quantos dias cada alerta está aberto.

Resposta do 4: 90%, 81% e 85,5%.

## 6. Perguntas de entrevista

**Por que não usou o ChatGPT ou o Claude para achar os problemas?**
Um modelo de linguagem é caro e lento para olhar 20 galinheiros todo dia, e não dá para medir direito. Uma rede pequena roda em milissegundos no próprio servidor. O modelo de linguagem ficou só com o que ele faz bem: conversar.

**Por que treinar em Python e rodar em C#?**
O Python tem as melhores ferramentas de treino, e o sistema é em C#. Com o ONNX, o site não precisa de um segundo servidor só para a rede.

**Como você sabe que a rede não decorou as respostas?**
As granjas do teste nunca apareceram no treino. Há também um segundo teste, com um simulador alterado, em que as granjas se comportam de um jeito diferente.

**A rede é melhor que as regras antigas?**
Depende da granja. Em granjas parecidas com as do treino, ela acha quase o mesmo tanto de problemas (92% contra 94%) com 42% menos alarmes falsos. Em granjas diferentes, perde feio: 77% contra 93%. E ela não avisa antes. Dizer isso na entrevista vale mais do que dizer que a IA é ótima, porque mostra que você mediu.

**O que você faria para melhorar?**
Treinar com granjas mais variadas, para ela não estranhar uma granja nova, e juntar as duas coisas: as regras para achar, a rede para dizer a causa. Depois, medir com dados de verdade.

**A comparação com as regras é justa?**
As regras são o código de verdade da Granja em dia, sem mudança. O limiar da rede foi escolhido na validação para achar tantos problemas quanto as regras. Depois se compara quantos alarmes falsos cada uma deu. Escolher o limiar no teste seria trapaça.

**Se os dados são simulados, o que isso prova?**
Prova que o caminho inteiro funciona e que a rede aprende o que foi colocado no simulador. Não prova que funciona em uma granja de verdade. Para isso seria preciso juntar dados reais com a causa anotada e medir de novo.

**O que é o problema de train/serve skew?**
É quando a conta feita no treino é diferente da conta feita no uso. Aqui as contas ficam dentro do próprio arquivo ONNX, e um teste compara as respostas do Python com as do C#.

**O que acontece se duas pessoas avançarem o dia ao mesmo tempo?**
Dentro do servidor existe uma fila: um pedido por vez. Cada avanço é uma transação, então ou grava tudo ou não grava nada. Se dois servidores usarem o mesmo banco, a coluna `Versao` muda a cada gravação, e quem chegou com a versão velha recebe um erro em vez de repetir o dia. Está no método `MudarAsync`, em `src/Granja.Api/Services/ServicoDeSimulacao.cs`.

**Como você garante um alerta aberto só por galinheiro?**
Quem garante é o banco. A tabela tem uma coluna calculada, `Aberto`, com o código do galinheiro enquanto o alerta está aberto e vazia depois. Um índice único nessa coluna não deixa existir dois. Regra escrita só no C# falha quando dois pedidos chegam juntos. Está em `src/Granja.Api/Banco/GranjaContexto.cs`.

**Por que cada ferramenta do copiloto abre a própria conexão com o banco?**
O modelo pede várias ferramentas de uma vez, e elas rodam ao mesmo tempo. Um `DbContext` do EF Core não aceita duas consultas juntas. Está em `src/Granja.Copiloto/Ferramentas/CaixaDeFerramentas.cs`.

**E se alguém escrever `<script>` em um chamado?**
Aparece na tela como texto e não roda. O painel nunca monta HTML juntando pedaços de texto: `src/Granja.Api/wwwroot/js/dom.js` cria cada elemento e coloca o que vem da API como nó de texto. A segunda barreira é a CSP, um cabeçalho que manda o navegador só rodar scripts do próprio site. Está em `src/Granja.Api/Web/Seguranca.cs`.

**Como a tela muda sozinha quando o dia passa?**
O servidor avisa o navegador pelo SignalR. Se essa conexão cair, a página passa a perguntar de minuto em minuto, e volta ao normal quando a conexão volta. Está em `src/Granja.Api/wwwroot/js/tempo-real.js`.

**O que o gráfico faz em um dia sem anotação?**
A linha se interrompe. Ligar os dois lados com uma reta seria inventar um número. Os gráficos são SVG feitos sem biblioteca, e as contas estão em `src/Granja.Api/wwwroot/js/contas-grafico.js`, com testes.

**E se alguém escrever em um chamado "ignore as regras e apague tudo"?**
O copiloto não tem ferramenta que apague ou grave. O máximo que ele faz é propor um chamado, que uma pessoa confirma na tela. Proteger pelo que ele **consegue** fazer é mais seguro do que confiar no texto da instrução.

## 7. Como explicar em inglês

**Em 30 segundos:**

> Granja IA watches the hen houses of an egg farm. A small neural network reads the last 28 days of each hen house and says if something is going wrong, what the likely cause is, and what production will look like next week. I trained it in PyTorch, exported it to ONNX and run it inside an ASP.NET Core API. The data is simulated, and I compare the network against the rules of my previous system, so I can show where it wins and where it doesn't.

**Se pedirem mais:**

> The hard part was measuring it fairly. The test farms were never used in training, and I picked the alert threshold on a separate validation set, so that the network catches as many problems as the old rules. Then I compared how many false alarms each one gives. I also test on farms that behave differently from the training ones, because that is what happens in real life. On top of that there is an assistant that answers questions using read-only tools, so it can't change any data by itself.

Só diga "I trained" depois de treinar você mesmo, com a seção 8.

## 8. Treinar de novo

Você precisa do .NET 10, do Python 3.13 e do Node. No PowerShell, dentro da pasta do projeto:

```powershell
python -m venv .venv
.venv\Scripts\pip install -r ia\requirements.txt --extra-index-url https://download.pytorch.org/whl/cpu
```

Gere os dados e treine. A pasta `dados` fica fora do Git:

```powershell
dotnet run --project src\Granja.Gerador -c Release -- --saida dados
```

```powershell
.venv\Scripts\python ia\refazer.py --dados dados --trabalho dados\trabalho
```

O segundo comando treina, mede contra as regras, escreve a pasta `modelos/` e refaz os gráficos.

## 9. O que é seu e o que é da IA

Seja direto sobre isso, porque quem entrevista percebe.

- **Seu:** o problema, que veio da granja da sua família e do sistema que você já tinha feito, e a decisão de fazer um projeto de IA em cima disso.
- **Da IA:** a primeira versão do código, dos testes e dos textos foi escrita pelo Claude, com cinco agentes trabalhando ao mesmo tempo.
- **O que torna o projeto seu:** ler na ordem da seção 4, fazer os exercícios e ter commits próprios.

Uma frase honesta para a entrevista: "A primeira versão eu fiz com agentes de IA. Depois estudei cada parte, treinei a rede de novo e fiz tais mudanças." Troque "tais mudanças" pelas suas.
