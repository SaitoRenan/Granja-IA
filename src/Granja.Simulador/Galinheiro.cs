using Granja.Dominio;

namespace Granja.Simulador;

/// <summary>Um galinheiro com o seu lote, o seu caderno e o que está acontecendo nele.</summary>
internal sealed class Galinheiro
{
    private readonly int _semente;
    private readonly int _indice;
    private readonly ParametrosDoMundo _mundo;
    private readonly double _diferencaDeTemperatura;
    private readonly List<Ocorrencia> _ocorrencias = [];

    public Galinheiro(int semente, int indice, string codigo, DateOnly inicio, ParametrosDoMundo mundo)
    {
        (_semente, _indice, _mundo, Codigo) = (semente, indice, mundo, codigo);
        var s = new Sorteio(semente, Uso.Galinheiro, indice);
        _diferencaDeTemperatura = 0.5 * s.Sino();
        Caderno = new(mundo, s);
        // Até 55 semanas no começo: em 240 dias nenhum lote passa das 90 do guia.
        var idadeEmDias = s.Inteiro(Lote.SemanasNaEntrada * 7, 55 * 7);
        Lote = new(inicio.AddDays(-idadeEmDias), inicio, mundo, new(semente, Uso.Lote, indice));
    }

    public string Codigo { get; }
    public Lote Lote { get; private set; }
    public Caderno Caderno { get; }

    /// <summary>O último dia como ele foi de verdade. Só os testes olham.</summary>
    public DiaReal? Ultimo { get; private set; }

    /// <summary>Com problema ou ainda se recuperando de um. Enquanto isso não se sorteia outro.</summary>
    public bool TemProblema => _ocorrencias.Any(o => o.Incidente is not null);

    public GalinheiroSimulado Ficha =>
        new(Codigo, $"Bloco {Codigo[0]}", Lote.Linhagem, Lote.AvesAlojadas, Lote.Nascimento, Lote.Entrada);

    public void Acrescentar(Ocorrencia o) => _ocorrencias.Add(o);

    public DiaDoGalinheiro Viver(DateOnly dia, int n, ClimaDoDia clima, bool diaEsquecido)
    {
        _ocorrencias.RemoveAll(o => o.Acabou(n));
        var corpo = new Sorteio(_semente, Uso.Corpo, _indice, n);

        var tmax = clima.Tmax + _diferencaDeTemperatura + 0.3 * corpo.Sino();
        var pedido = _ocorrencias.Where(o => o.CausaAtiva(n)).Max(o => o.TmaxNoGalinheiro);
        if (pedido is { } quente) tmax = Math.Max(tmax, quente + 0.6 * corpo.Sino());
        var tmin = Math.Max(clima.Tmin + _diferencaDeTemperatura, tmax - 11);

        Ultimo = Lote.Viver(dia, n, tmax, tmin, clima.Chuva, _ocorrencias, corpo, new(_semente, Uso.Mortes, _indice, n));
        var anotado = Caderno.Anotar(Ultimo, Lote.AvesNoSistema, diaEsquecido, new(_semente, Uso.Caderno, _indice, n));
        Lote.AnotarMortes(anotado.Mortas ?? 0);
        return anotado;
    }

    /// <summary>Lote no fim do guia sai, e entram frangas novas no dia seguinte.</summary>
    /// <returns>Os problemas que foram embora junto com o lote velho.</returns>
    public IReadOnlyList<Incidente> TrocarLoteVelho(DateOnly hoje, int n)
    {
        var amanha = hoje.AddDays(1);
        if (Lote.Semana(amanha) <= Lote.UltimaSemana) return [];

        var interrompidos = _ocorrencias.Where(o => o.CausaAtiva(n + 1) && o.Incidente is not null).Select(o => o.Incidente!).ToList();
        _ocorrencias.Clear();
        Lote = new(amanha.AddDays(-Lote.SemanasNaEntrada * 7), amanha, _mundo, new(_semente, Uso.Lote, _indice, n));
        return interrompidos;
    }
}
