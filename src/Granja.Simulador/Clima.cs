namespace Granja.Simulador;

internal readonly record struct ClimaDoDia(double Tmax, double Tmin, bool Chuva);

/// <param name="Intensidade">De 0 a 1. Nas ondas com estrago, quanto mais forte, mais grave.</param>
internal sealed record OndaDeCalor(int Inicio, int Duracao, double Tmax, bool ComEstrago, double Intensidade)
{
    public bool Ativa(int dia) => dia < Inicio + Duracao;
}

/// <summary>O tempo lá fora, igual para a granja inteira: estação do ano, ondas de calor e chuva.</summary>
internal sealed class Clima
{
    private readonly int _semente;
    private readonly ParametrosDoMundo _mundo;
    private readonly bool _podeFazerEstrago;
    private readonly double _tmaxMedia;
    private double _desvio;
    private double _friagem;
    private int _diasDeChuva;

    public Clima(int semente, ParametrosDoMundo mundo, bool podeFazerEstrago)
    {
        (_semente, _mundo, _podeFazerEstrago) = (semente, mundo, podeFazerEstrago);
        _tmaxMedia = new Sorteio(semente, Uso.Clima, galinheiro: -1).Entre(mundo.TmaxMedia);
    }

    public OndaDeCalor? Onda { get; private set; }

    public ClimaDoDia Avancar(int n, DateOnly dia)
    {
        var s = new Sorteio(_semente, Uso.Clima, dia: n);
        var estacao = Estacao(dia);

        // Um dia quente costuma vir depois de outro dia quente.
        _desvio = 0.7 * _desvio + 1.1 * s.Sino();
        var ruido = 0.6 * s.Sino();
        var amplitude = s.Entre(7, 10);

        if (Onda?.Ativa(n) != true) Onda = SortearOnda(n, estacao, s);
        if (Onda is not null)
        {
            var tmax = Math.Max(_tmaxMedia + 1.5 * estacao + _desvio, Onda.Tmax + ruido);
            return new(tmax, tmax - amplitude, Chuva: false);
        }

        if (_diasDeChuva > 0) _diasDeChuva--;
        else if (s.Chance(0.06)) (_diasDeChuva, _friagem) = (s.Inteiro(1, 4), s.Entre(1.5, 5));
        var chuva = _diasDeChuva > 0;

        var maxima = _tmaxMedia + 1.5 * estacao + _desvio - (chuva ? _friagem : 0);
        return new(maxima, maxima - (chuva ? amplitude - 3 : amplitude), chuva);
    }

    private OndaDeCalor? SortearOnda(int n, double estacao, Sorteio s)
    {
        if (!s.Chance(_mundo.OndaDeCalorPorDia * (1 + 0.8 * estacao))) return null;

        var comEstrago = s.Chance(_mundo.OndaComEstrago);
        if (comEstrago && !_podeFazerEstrago) return null;

        // As faixas se cruzam de propósito: só pelo termômetro não dá para saber se houve estrago.
        var intensidade = s.Numero();
        var acimaDaMedia = comEstrago ? 5.5 + 4 * intensidade : 3 + 3.5 * intensidade;
        return new(n, s.Inteiro(3, 8), _tmaxMedia + acimaDaMedia, comEstrago, intensidade);
    }

    /// <summary>De -1 (meio de julho) a 1 (meio de janeiro), em linha reta.</summary>
    private static double Estacao(DateOnly dia)
    {
        var distancia = Math.Abs(dia.DayOfYear - 15);
        return 1 - 2 * Math.Min(distancia, 365 - distancia) / 182.5;
    }
}
