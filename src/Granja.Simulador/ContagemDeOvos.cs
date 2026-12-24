using Granja.Dominio;

namespace Granja.Simulador;

/// <summary>
/// Os ovos são contados em caixas. Só a caixa cheia entra na conta do dia (nos sujos, a meia caixa),
/// e o que não encheu fica para o dia seguinte. Nenhum ovo some: o que foi botado é o que foi contado mais a sobra.
/// </summary>
internal sealed class ContagemDeOvos
{
    private const int MeiaCaixa = Contas.OvosPorCaixa / 2;

    public int SobraLimpos { get; private set; }
    public int SobraSujos { get; private set; }

    /// <param name="ficamParaAmanha">Ovos limpos de hoje que ninguém chegou a contar.</param>
    /// <returns>O total contado no dia (limpos e sujos juntos) e quantos deles eram sujos.</returns>
    public (int Ovos, int Sujos) Contar(int limpos, int sujos, int ficamParaAmanha)
    {
        SobraLimpos += limpos;
        SobraSujos += sujos;
        var limposContados = (SobraLimpos - ficamParaAmanha) / Contas.OvosPorCaixa * Contas.OvosPorCaixa;
        var sujosContados = SobraSujos / MeiaCaixa * MeiaCaixa;
        SobraLimpos -= limposContados;
        SobraSujos -= sujosContados;
        return (limposContados + sujosContados, sujosContados);
    }
}
