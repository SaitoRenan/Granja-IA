# Granja IA

A neural network that watches the hen houses of an egg farm. It reads the last 28 days of each house, raises an alert when something looks wrong, says the likely cause and forecasts the next 7 days of production. Trained in PyTorch, exported to ONNX, and served by ASP.NET Core on .NET 10.

[Leia em português](README.pt-BR.md)

> **All data is simulated.** The farm, the hens and the problems come from a simulator in this repository. It has not been tested on a real farm.

![The dashboard: a map of 20 hen houses, four of them in red](docs/imagens/dashboard.png)

| One hen house | The challenge |
| --- | --- |
| ![Production, risk, water and the 7-day forecast of a hen house with a water problem](docs/imagens/hen-house.png) | ![The network finds a hidden water problem](docs/imagens/challenge.png) |

## What it does

- **Raises alerts:** a risk score per hen house, every day, from eggs, dirty eggs, deaths, feed, water and temperature.
- **Says why:** six possible causes (water, heat, disease, feed, light, mites), the measurements that weighed the most and a list of what to check.
- **Forecasts:** production for the next 7 days, with an 80% range instead of a single number.
- **Challenge screen:** cause a hidden problem in a hen house, let the days pass and see how long the network takes to notice.
- **Copilot:** ask questions in Portuguese. With an Anthropic API key it uses Claude with tools; without one it answers common questions with fixed rules, at no cost.
- **MCP server:** the same read-only tools, available in Claude Desktop.

## Does the network beat the old rules?

Partly, and the repository shows where it doesn't. The baseline is the alert code of [Granja em dia](https://github.com/SaitoRenan/granja-em-dia), my previous system, running unmodified.

| | Farms like the training ones | | Farms unlike them | |
| --- | --- | --- | --- | --- |
| | **Network** | **Rules** | **Network** | **Rules** |
| Problems found | 92% | 94% | **77%** | **93%** |
| False alarms per 100 healthy days | 2.4 | 4.0 | 3.4 | 3.9 |
| Right cause, among those found | 65% | 44% | 50% | 26% |
| Median days until the alert | 1 | 0 | 2 | 0 |

- On farms like the ones it learned from, it finds about as many problems with 42% fewer false alarms, and names the right cause more often.
- It does **not** warn earlier than the rules.
- On farms that behave differently, it **misses many more problems** than the rules do. It learned the simulator well, not farms in general.
- The rules' false alarms come mostly from two alerts that depend on numbers chosen in the simulator. Without those two, the advantage in false alarms almost disappears. What remains is finding more problems: 12 points more on farms like the training ones, 10 on the others.
- It rarely recognizes bad feed by name (12% of the time).

![Problems found against false alarms, for the network at every threshold and for the rules](docs/imagens/recall-vs-false-alarms.png)

The method, the confidence intervals and the results by cause are in [ia/RESULTADOS.md](ia/RESULTADOS.md) (Portuguese).

## How it works

```mermaid
flowchart LR
  S[Simulator<br/>C#] -->|CSV| T[Training<br/>PyTorch]
  T -->|detector.onnx<br/>previsao.onnx| I[Inference<br/>C# + ONNX Runtime]
  S -->|one day at a time| A[API<br/>ASP.NET Core + EF Core]
  I --> A
  A -->|REST + SignalR| W[Dashboard]
  A --> C[Copilot<br/>Claude + tools]
  A --> M[MCP server]
```

Decisions worth knowing:

- **The network receives raw numbers.** Normalization and missing values are handled inside the ONNX file, so Python and C# can never calculate them differently. A test compares the answers of both.
- **The baseline is real code.** The network competes against the original JavaScript of the old rules, executed in Node, not against a copy that could be made to lose.
- **The test farms are used once.** The alert threshold is chosen on separate validation farms. A second test set uses a modified simulator, with farms that behave differently from the training ones.
- **The language model cannot change anything.** Its tools only read. The most it can do is propose a maintenance ticket, which a person has to confirm on the screen.

## Tech stack

| Part | Technology |
| --- | --- |
| Back end | C#, .NET 10, ASP.NET Core Web API, SignalR, OpenAPI |
| Database | EF Core with SQLite by default, or MySQL/MariaDB |
| Machine learning | PyTorch for training, ONNX Runtime for inference |
| Copilot | Anthropic C# SDK with tool use and streaming, Model Context Protocol |
| Front end | HTML, CSS and JavaScript modules, no framework, charts in plain SVG |
| Tests | xUnit, pytest and the Node test runner, all in GitHub Actions |

## Project structure

```text
src/
├── Granja.Dominio/       the farm's data and calculations, with no dependencies
├── Granja.Simulador/     the simulated farm
├── Granja.Gerador/       writes the training data
├── Granja.Inteligencia/  runs the neural network and explains its answer
├── Granja.Copiloto/      the assistant: Claude mode and local mode
├── Granja.Mcp/           MCP server for Claude Desktop
└── Granja.Api/           the API and, in wwwroot/, the dashboard
ia/                       training, evaluation and charts (Python)
modelos/                  the trained network and its measured results
testes/                   automated tests
docs/                     design and study guide (Portuguese)
```

The code and its comments are in Portuguese, the language of the people who work on the farm.

## Run locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project src/Granja.Api
```

Open http://localhost:5090. Nothing else to configure: the database is a SQLite file and the trained network is already in `modelos/`. To open tickets and use the copilot, sign in with `dono` / `granja-demo` (this password only exists in development; in production the server generates one and prints it in the log once).

To use Claude in the copilot, save your key outside the project. This spends API credits:

```bash
dotnet user-secrets set "Copiloto:Chave" "YOUR_KEY" --project src/Granja.Api
```

API documentation: http://localhost:5090/docs. Claude Desktop setup: [src/Granja.Mcp/README.md](src/Granja.Mcp/README.md) (Portuguese).

## Tests

```bash
dotnet test Granja.slnx
python -m pytest ia
node --test ia/testes/regras.test.js
node --test "testes/painel/**/*.test.*js"
```

The Python tests need the packages in `ia/requirements.txt`. The C# tests also run on MySQL when the `TESTE_MYSQL` variable has a connection string.

## How it was built

The problem and the previous system are mine, from the daily work of a real family farm. The first version of this code was written by Claude, working as five agents in parallel, and its commits say so. The study guide in [docs/guia.md](docs/guia.md) is how I learn each part of it.

## License

The Asap font is under the SIL Open Font License ([details](src/Granja.Api/wwwroot/fontes/LICENCA.txt)).
