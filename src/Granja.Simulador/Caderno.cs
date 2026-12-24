using Granja.Dominio;

namespace Granja.Simulador;

/// <summary>
/// O que o funcionário anota. É aqui que o número de verdade vira o número que a granja tem:
/// caixa fechada, ração pesada no olho, campo em branco, dia esquecido e dedo errado no teclado.
/// </summary>
internal sealed class Caderno
{
    private readonly ParametrosDoMundo _mundo;
    private readonly bool _temMedidorDeAgua;
    private readonly int _passoDaBalanca;
    private readonly double _erroDaBalanca;

    public Caderno(ParametrosDoMundo mundo, Sorteio s)
    {
        _mundo = mundo;
        _temMedidorDeAgua = !s.Chance(mundo.SemMedidorDeAgua);
        _passoDaBalanca = new[] { 1, 5, 10, 25 }[s.Inteiro(0, 3)];
        _erroDaBalanca = s.Entre(0.01, 0.025);
    }

    public ContagemDeOvos Ovos { get; } = new();

    public DiaDoGalinheiro Anotar(DiaReal real, int avesNoSistema, bool diaEsquecido, Sorteio s)
    {
        // Contagem atrasada: anoiteceu ou choveu, e parte dos ovos ficou para contar amanhã.
        var ficam = s.Chance(0.01) ? (int)(real.Limpos * s.Entre(0.2, 0.6)) : 0;
        // A contagem acontece mesmo no dia em que ninguém anotou: as caixas foram embora.
        var (ovos, sujos) = Ovos.Contar(real.Limpos, real.Sujos, ficam);

        var racao = Arredondar(real.RacaoKg * (1 + _erroDaBalanca * s.Sino()), _passoDaBalanca);
        racao = DigitarErrado(racao, s);
        var agua = DigitarErrado(Arredondar(real.AguaL, 10), s);
        var caixaErrada = s.Chance(_mundo.ErroDeDigitacao) && ovos > 0 ? Contas.OvosPorCaixa * (s.Chance(0.5) ? 1 : -1) : 0;

        var faltaRacao = s.Chance(_mundo.CampoEsquecido);
        var faltaAgua = s.Chance(_mundo.CampoEsquecido) || !_temMedidorDeAgua;
        var faltaMortas = s.Chance(_mundo.CampoEsquecido);
        var faltaTemperatura = s.Chance(_mundo.CampoEsquecido);

        var vazio = new DiaDoGalinheiro(real.Dia, real.Semana, avesNoSistema, null, null, null, null, null, null, null);
        if (diaEsquecido) return vazio;

        return vazio with
        {
            Ovos = Math.Max(sujos, ovos + caixaErrada),
            Sujos = sujos,
            Mortas = faltaMortas ? null : real.Mortas,
            RacaoKg = faltaRacao ? null : racao,
            AguaL = faltaAgua ? null : agua,
            Tmax = faltaTemperatura ? null : Arredondar(real.Tmax, 0.5),
            Tmin = faltaTemperatura ? null : Arredondar(real.Tmin, 0.5),
        };
    }

    private static double Arredondar(double valor, double passo) => Math.Round(valor / passo) * passo;

    /// <summary>Um zero a mais ou um zero a menos.</summary>
    private double DigitarErrado(double valor, Sorteio s)
    {
        if (!s.Chance(_mundo.ErroDeDigitacao)) return valor;
        return s.Chance(0.5) ? valor * 10 : Math.Round(valor / 10);
    }
}
