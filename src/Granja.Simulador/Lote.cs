using Granja.Dominio;

namespace Granja.Simulador;

/// <summary>O que aconteceu de verdade no galinheiro em um dia, antes de alguém anotar.</summary>
internal sealed record DiaReal(
    DateOnly Dia, int Semana, int Limpos, int Sujos, int Mortas, double RacaoKg, double AguaL, double Tmax, double Tmin);

/// <summary>As aves de um galinheiro, com o jeito próprio de cada lote botar, comer, beber e morrer.</summary>
internal sealed class Lote
{
    /// <summary>As frangas chegam prontas. Com 20 semanas as duas linhagens já estão no guia de produção.</summary>
    public const int SemanasNaEntrada = 20;

    /// <summary>Última semana do guia. Depois disso o lote é trocado.</summary>
    public const int UltimaSemana = 90;

    private readonly double _rendimento;
    private readonly double _desgastePorSemana;
    private readonly int _atrasoEmDias;
    private readonly double _gramasPorAve;
    private readonly double _aguaPorRacao;
    private readonly double _mortalidade;
    private readonly double _sujos;
    private readonly double _sedeNoCalor;
    private double _balancoDaProducao;
    private double _balancoDoConsumo;

    public Lote(DateOnly nascimento, DateOnly hoje, ParametrosDoMundo mundo, Sorteio s)
    {
        Nascimento = nascimento;
        Entrada = nascimento.AddDays(SemanasNaEntrada * 7);
        Linhagem = s.Chance(0.35) ? Linhagem.Branca : Linhagem.Vermelha;
        AvesAlojadas = (int)s.Entre(mundo.AvesPorLote[s.Inteiro(0, mundo.AvesPorLote.Count - 1)]);

        // Granja de verdade costuma ficar um pouco abaixo do guia do fabricante.
        _rendimento = Math.Clamp(0.97 + 0.018 * s.Sino(), 0.92, 1.01);
        _desgastePorSemana = s.Entre(0, 0.001);
        _atrasoEmDias = s.Inteiro(-5, 5);
        _gramasPorAve = s.Entre(105, 118);
        _aguaPorRacao = s.Entre(1.8, 2.1);
        _mortalidade = s.Entre(0.011, 0.028);
        _sujos = s.Entre(2, 4.4);
        _sedeNoCalor = s.Entre(0.012, 0.028);

        var mortasAntes = (int)(AvesAlojadas * _mortalidade / 100 * (hoje.DayNumber - Entrada.DayNumber));
        AvesVivas = AvesNoSistema = AvesAlojadas - mortasAntes;
    }

    public Linhagem Linhagem { get; }
    public DateOnly Nascimento { get; }
    public DateOnly Entrada { get; }
    public int AvesAlojadas { get; }

    /// <summary>Quantas estão vivas de verdade.</summary>
    public int AvesVivas { get; private set; }

    /// <summary>Quantas o sistema acha que estão vivas: morte que ninguém anotou não é descontada.</summary>
    public int AvesNoSistema { get; private set; }

    public int Semana(DateOnly dia) => (dia.DayNumber - Nascimento.DayNumber) / 7;

    public void AnotarMortes(int mortas) => AvesNoSistema -= mortas;

    public DiaReal Viver(DateOnly dia, int n, double tmax, double tmin, bool chuva, IReadOnlyList<Ocorrencia> ocorrencias, Sorteio s, Sorteio sorteioDasMortes)
    {
        double Fator(Medida m) => ocorrencias.Aggregate(1.0, (f, o) => f * o.Multiplica(m, n));
        double Pontos(Medida m) => ocorrencias.Sum(o => o.Soma(m, n));

        var ovos = (int)(AvesVivas * ProducaoNormal(dia, s) / 100 * Fator(Medida.Producao));
        var pctSujos = Math.Clamp(_sujos + 0.5 * s.Sino() + (chuva ? 0.7 : 0) + Pontos(Medida.Sujos), 0.2, 40);
        var sujos = (int)(ovos * pctSujos / 100);

        // No calor comem um pouco menos e bebem mais, mesmo quando está tudo bem.
        var gramas = ConsumoNormal(dia, s) * (1 - 0.006 * Math.Max(0, tmax - 28));
        var ml = gramas * _aguaPorRacao * (1 + _sedeNoCalor * Math.Max(0, tmax - 26)) * (1 + 0.02 * s.Sino());
        var racao = AvesVivas * gramas / 1000 * Fator(Medida.Racao);
        var agua = AvesVivas * ml / 1000 * Fator(Medida.Agua);

        var mortas = Morrer((_mortalidade + Pontos(Medida.Mortes)) / 100, sorteioDasMortes);
        return new(dia, Semana(dia), ovos - sujos, sujos, mortas, racao, agua, tmax, tmin);
    }

    private double ProducaoNormal(DateOnly dia, Sorteio s)
    {
        _balancoDaProducao = 0.85 * _balancoDaProducao + 0.35 * s.Sino();
        var idade = (dia.DayNumber - Nascimento.DayNumber - _atrasoEmDias) / 7.0;
        var desgaste = 1 - _desgastePorSemana * Math.Max(0, idade - 40);
        return Math.Clamp(Guia(idade) * _rendimento * desgaste + _balancoDaProducao + 0.7 * s.Sino(), 0, 99);
    }

    /// <summary>O guia dá um número por semana. Aqui ele anda um pouco por dia, sem degrau na virada da semana.</summary>
    private double Guia(double idade)
    {
        var semana = Math.Clamp((int)idade, SemanasNaEntrada - 1, UltimaSemana);
        var esta = CurvaDeProducao.Meio(Linhagem, semana)!.Value;
        var proxima = CurvaDeProducao.Meio(Linhagem, semana + 1) ?? esta;
        return esta + (proxima - esta) * Math.Clamp(idade - semana, 0, 1);
    }

    private double ConsumoNormal(DateOnly dia, Sorteio s)
    {
        _balancoDoConsumo = 0.8 * _balancoDoConsumo + 0.006 * s.Sino();
        // Ave nova ainda está crescendo e come menos.
        var tamanho = Math.Min(1, 0.82 + 0.03 * (Semana(dia) - SemanasNaEntrada));
        return _gramasPorAve * tamanho * (1 + _balancoDoConsumo + 0.01 * s.Sino());
    }

    /// <summary>Sorteia ave por ave.</summary>
    private int Morrer(double chance, Sorteio s)
    {
        var mortas = 0;
        for (var i = 0; i < AvesVivas; i++)
            if (s.Chance(chance)) mortas++;
        AvesVivas -= mortas;
        return mortas;
    }
}
