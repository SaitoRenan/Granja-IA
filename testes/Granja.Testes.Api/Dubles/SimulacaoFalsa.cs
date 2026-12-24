using Granja.Dominio;

namespace Granja.Testes.Api.Dubles;

/// <summary>
/// Uma granja previsível, para o teste saber de antemão o que vai acontecer. Um problema pedido dura
/// <see cref="DiasDeProblema"/> dias e aparece no lançamento como tmax = 100 + número da causa, que a
/// <see cref="InteligenciaFalsa"/> sabe ler. As mortes acumulam: se um dia for pulado ou repetido, os números mudam.
/// </summary>
public sealed class SimulacaoFalsa(ConfiguracaoDaSimulacao config) : ISimulacao
{
    public const int DiasDeProblema = 5;

    /// <summary>Com severidade 1 o problema volta, este número de dias depois de ter começado.</summary>
    public const int DiasAteVoltar = 12;

    /// <summary>O B3 troca de lote no fim deste dia de simulação.</summary>
    public const int DiaDaTrocaDoB3 = 40;

    private readonly List<Incidente> _incidentes = [];
    private readonly int[] _mortas = new int[config.Galinheiros];
    private int _dias;

    public DateOnly Hoje => config.Inicio.AddDays(_dias - 1);
    public IReadOnlyList<Incidente> Incidentes => _incidentes;

    public IReadOnlyList<GalinheiroSimulado> Galinheiros =>
        [.. Enumerable.Range(0, config.Galinheiros).Select(i => Trocou(i)
            ? new GalinheiroSimulado(Codigo(i), "Bloco B", Linhagem.Branca, 2000, EntradaNova.AddDays(-17 * 7), EntradaNova)
            : new GalinheiroSimulado(Codigo(i), "Bloco B", Linhagem.Vermelha, 3000, config.Inicio.AddDays(-30 * 7), config.Inicio))];

    private DateOnly EntradaNova => config.Inicio.AddDays(DiaDaTrocaDoB3);

    public IReadOnlyList<LancamentoSimulado> AvancarDia()
    {
        _dias++;
        return [.. Enumerable.Range(0, config.Galinheiros).Select(i => new LancamentoSimulado(Codigo(i), Lancar(i)))];
    }

    public Incidente CausarProblema(string galinheiro, Causa causa, double severidade)
    {
        var novo = Marcar(Hoje.AddDays(1));
        if (severidade == 1) Marcar(novo.Inicio.AddDays(DiasAteVoltar));
        return novo;

        Incidente Marcar(DateOnly inicio)
        {
            _incidentes.Add(new(_incidentes.Count + 1, galinheiro, inicio, inicio.AddDays(DiasDeProblema - 1), causa, severidade));
            return _incidentes[^1];
        }
    }

    private DiaDoGalinheiro Lancar(int i)
    {
        var aves = 3000 - _mortas[i];
        var mortas = (config.Semente + _dias * (i + 1)) % 4;
        _mortas[i] += mortas;
        var problema = _incidentes.Find(x => x.Galinheiro == Codigo(i) && x.Inicio <= Hoje && Hoje <= x.Fim);
        double tmax = problema is null ? 28 : 100 + (int)problema.Causa;
        return new(Hoje, 30 + _dias / 7, aves, 2700 + mortas * 10, 20, mortas, 330, 600, tmax, 18);
    }

    private bool Trocou(int i) => i == 2 && _dias >= DiaDaTrocaDoB3;

    private static string Codigo(int i) => $"B{i + 1}";
}
