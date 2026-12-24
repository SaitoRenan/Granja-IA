using Granja.Dominio;

namespace Granja.Simulador;

/// <summary>
/// A granja inventada. Começa na véspera do primeiro dia: <c>Hoje</c> só vira <c>Inicio</c> no primeiro <c>AvancarDia</c>.
/// Não é feita para duas requisições mexerem ao mesmo tempo; quem usa precisa pôr em fila.
/// </summary>
public sealed class GranjaSimulada : ISimulacao
{
    /// <summary>Na ordem em que os galinheiros ficam na granja.</summary>
    private static readonly string[] Codigos =
        [.. Enumerable.Range(1, 9).Select(n => $"B{n}"), .. Enumerable.Range(1, 9).Select(n => $"A{n}"), "C1", "C2"];

    private readonly ConfiguracaoDaSimulacao _config;
    private readonly ParametrosDoMundo _mundo;
    private readonly Clima _clima;
    private readonly List<Galinheiro> _galinheiros;
    private readonly List<Incidente> _incidentes = [];
    private readonly double _chanceDeEsquecer;
    private int _diasSimulados;
    private int _pedidos;

    private GranjaSimulada(ConfiguracaoDaSimulacao config, ParametrosDoMundo mundo)
    {
        (_config, _mundo) = (config, mundo);
        _clima = new(config.Semente, mundo, config.ProblemasPorConta);
        _chanceDeEsquecer = new Sorteio(config.Semente, Uso.GranjaToda, galinheiro: -1).Entre(mundo.DiaEsquecido);
        _galinheiros = [.. Codigos.Take(config.Galinheiros)
            .Select((codigo, i) => new Galinheiro(config.Semente, i, codigo, config.Inicio, mundo))];
    }

    public static ISimulacao Criar(ConfiguracaoDaSimulacao config) => Criar(config, ParametrosDoMundo.Normal);

    public static ISimulacao Criar(ConfiguracaoDaSimulacao config, ParametrosDoMundo mundo)
    {
        if (config.Galinheiros < 1 || config.Galinheiros > Codigos.Length)
            throw new ArgumentOutOfRangeException(nameof(config), config.Galinheiros, $"A granja tem de 1 a {Codigos.Length} galinheiros.");
        return new GranjaSimulada(config, mundo);
    }

    public DateOnly Hoje => _config.Inicio.AddDays(_diasSimulados - 1);
    public IReadOnlyList<GalinheiroSimulado> Galinheiros => [.. _galinheiros.Select(g => g.Ficha)];
    public IReadOnlyList<Incidente> Incidentes => _incidentes;

    /// <summary>O que os testes usam para conferir o anotado com o que aconteceu.</summary>
    internal Galinheiro Abrir(string codigo) =>
        _galinheiros.Find(g => g.Codigo == codigo) ?? throw new ArgumentException($"Não existe o galinheiro {codigo}.", nameof(codigo));

    public IReadOnlyList<LancamentoSimulado> AvancarDia()
    {
        var n = _diasSimulados++;
        var clima = _clima.Avancar(n, Hoje);
        ComecarOndaComEstrago(n);

        var granjaEsquecida = new Sorteio(_config.Semente, Uso.GranjaToda, dia: n).Chance(_mundo.DiaEsquecidoPorTodos);
        var lancamentos = new List<LancamentoSimulado>(_galinheiros.Count);
        for (var i = 0; i < _galinheiros.Count; i++)
        {
            var g = _galinheiros[i];
            var esquecido = SortearDia(g, i, n) || granjaEsquecida;
            lancamentos.Add(new(g.Codigo, g.Viver(Hoje, n, clima, esquecido)));
            foreach (var x in g.TrocarLoteVelho(Hoje, n)) Encerrar(x);
        }
        return lancamentos;
    }

    public Incidente CausarProblema(string galinheiro, Causa causa, double severidade)
    {
        var g = Abrir(galinheiro);
        if (causa == Causa.Normal || !Enum.IsDefined(causa))
            throw new ArgumentException("Escolha um problema: água, calor, doença, ração, luz ou ácaro.", nameof(causa));
        if (!(severidade >= 0 && severidade <= 1))
            throw new ArgumentOutOfRangeException(nameof(severidade), severidade, "A severidade vai de 0 a 1.");

        var s = new Sorteio(_config.Semente, Uso.Pedidos, dia: _pedidos++);
        // O calor sorteado vem do clima da granja. O pedido é só neste galinheiro, então ele esquenta sozinho.
        double? tmax = causa == Causa.Calor ? 34 + 4 * severidade : null;
        return Comecar(g, causa, severidade, _diasSimulados, Problemas.SortearDuracao(causa, severidade, s), s, tmax);
    }

    /// <summary>Sorteia o que começa hoje em um galinheiro.</summary>
    /// <returns>Se hoje ninguém vai anotar nada neste galinheiro.</returns>
    private bool SortearDia(Galinheiro g, int indice, int n)
    {
        var s = new Sorteio(_config.Semente, Uso.Problemas, indice, n);
        var esquecido = s.Chance(_chanceDeEsquecer);
        foreach (var susto in Problemas.SortearSustos(n, g.Lote.Semana(Hoje), s)) g.Acrescentar(susto);

        if (!_config.ProblemasPorConta || g.TemProblema) return esquecido;
        foreach (var (causa, chance) in _mundo.ChancePorDia)
        {
            if (!s.Chance(chance)) continue;
            var severidade = s.Entre(0.1, 1);
            Comecar(g, causa, severidade, n, Problemas.SortearDuracao(causa, severidade, s), s);
            break;
        }
        return esquecido;
    }

    /// <summary>A onda é da granja inteira, mas cada galinheiro sente de um jeito: depende do ventilador, da sombra e da sorte.</summary>
    private void ComecarOndaComEstrago(int n)
    {
        if (_clima.Onda is not { ComEstrago: true } onda || onda.Inicio != n) return;

        var atingidos = new Sorteio(_config.Semente, Uso.GranjaToda, galinheiro: -2, n).Entre(0.4, 0.95);
        for (var i = 0; i < _galinheiros.Count; i++)
        {
            var s = new Sorteio(_config.Semente, Uso.GranjaToda, i, n);
            if (!s.Chance(atingidos) || _galinheiros[i].TemProblema) continue;
            var severidade = 0.1 + 0.9 * (onda.Intensidade + s.Numero()) / 2;
            Comecar(_galinheiros[i], Causa.Calor, severidade, n, onda.Duracao, s);
        }
    }

    private Incidente Comecar(Galinheiro g, Causa causa, double severidade, int n, int duracao, Sorteio s, double? tmax = null)
    {
        var inicio = _config.Inicio.AddDays(n);
        var incidente = new Incidente(_incidentes.Count + 1, g.Codigo, inicio, inicio.AddDays(duracao - 1), causa, Math.Round(severidade, 3));
        _incidentes.Add(incidente);
        g.Acrescentar(new(n, duracao, Problemas.Efeitos(causa, severidade, _mundo, s), incidente, tmax));
        return incidente;
    }

    /// <summary>O lote saiu antes do conserto: a causa acaba junto com ele.</summary>
    private void Encerrar(Incidente x) => _incidentes[x.Id - 1] = x with { Fim = Hoje };
}
