using Granja.Dominio;

namespace Granja.Testes.Api.Dubles;

/// <summary>No lugar da rede neural: risco 0,9 quando a <see cref="SimulacaoFalsa"/> marcou um problema no dia, 0,05 sem problema.</summary>
public sealed class InteligenciaFalsa : IInteligencia
{
    public const double RiscoComProblema = 0.9;
    public const double RiscoNormal = 0.05;

    private int _avaliacoes;

    /// <summary>Faz a avaliação de número N falhar, para ver o que sobra no banco.</summary>
    public int? FalharNaAvaliacao { get; set; }

    public ModeloInfo Modelo { get; } = new("teste", new(2026, 12, 24, 18, 0, 0, DateTimeKind.Utc), 0.5, """{"versao":"teste","limiar":0.5}""");

    public IReadOnlyList<Avaliacao> Avaliar(IReadOnlyList<HistoricoDoGalinheiro> historicos)
    {
        if (++_avaliacoes == FalharNaAvaliacao) throw new InvalidOperationException("Falha de propósito.");
        Assert.All(historicos, h => Assert.Equal(JanelaDoModelo.Dias, h.Dias.Count));
        return [.. historicos.Select(Avaliar)];
    }

    public void ContarDoZero() => _avaliacoes = 0;

    public Diagnostico Diagnosticar(HistoricoDoGalinheiro h)
    {
        var a = Avaliar(h);
        return new(h.Codigo, a.Dia, a.Risco, Modelo.Limiar, a.CausaProvavel, a.Causas,
            [new("agua", 0.4, "20% abaixo do normal")], ["Confira os bicos."], "A água caiu.");
    }

    public Previsao Prever(HistoricoDoGalinheiro h)
    {
        var hoje = h.Dias[^1].Dia;
        return new(h.Codigo, hoje, [.. Enumerable.Range(1, 7).Select(d => new PontoPrevisto(hoje.AddDays(d), 80, 90, 95))]);
    }

    public void Dispose() { }

    private static Avaliacao Avaliar(HistoricoDoGalinheiro h)
    {
        var ultimo = h.Dias[^1];
        var causa = ultimo.Tmax >= 100 ? (Causa)(int)(ultimo.Tmax - 100) : Causa.Normal;
        var risco = causa == Causa.Normal ? RiscoNormal : RiscoComProblema;
        var suspeita = causa == Causa.Normal ? Causa.Luz : causa;
        return new(h.Codigo, ultimo.Dia, risco, causa, [.. Enum.GetValues<Causa>().Select(c => new ProbabilidadeDeCausa(
            c, c == Causa.Normal ? 1 - risco : c == suspeita ? risco : 0))]);
    }
}
