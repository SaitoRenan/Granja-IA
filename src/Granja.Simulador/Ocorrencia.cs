using Granja.Dominio;

namespace Granja.Simulador;

/// <summary>O que um problema pode mudar. Ovos, ração e água mudam em proporção; mortes e sujos somam pontos de porcentagem.</summary>
internal enum Medida { Producao, Racao, Agua, Mortes, Sujos }

/// <summary>
/// Uma mudança em uma medida: começa depois de <c>Atraso</c> dias, leva <c>Subida</c> dias para chegar ao máximo
/// e, consertada a causa, leva <c>Descida</c> dias para sumir.
/// </summary>
internal sealed record Efeito(Medida Medida, double Maximo, double Atraso, double Subida, double Descida)
{
    /// <param name="dia">Dias desde o começo. O primeiro é 0.</param>
    /// <param name="duracao">Quantos dias a causa fica ativa.</param>
    public double Valor(int dia, int duracao)
    {
        // O corpo da ave responde atrasado tanto no começo quanto no fim.
        var d = dia - Atraso;
        if (d < 0) return 0;
        if (d < duracao) return Maximo * Math.Min(1, (d + 1) / Subida);

        var ondeParou = Math.Min(1, duracao / Subida);
        return Maximo * ondeParou * Math.Max(0, 1 - (d - duracao + 1) / Descida);
    }

    public double UltimoDia(int duracao) => Atraso + duracao + Descida;
}

/// <summary>
/// Alguma coisa que aconteceu em um galinheiro: um problema de verdade ou só um susto.
/// Os dois mexem nos números do mesmo jeito; a diferença é que só o problema tem <c>Incidente</c> e entra no gabarito.
/// </summary>
/// <param name="TmaxNoGalinheiro">Calor pedido na tela: a temperatura do galinheiro chega pelo menos nisto.</param>
internal sealed record Ocorrencia(
    int Inicio, int Duracao, IReadOnlyList<Efeito> Efeitos, Incidente? Incidente = null, double? TmaxNoGalinheiro = null)
{
    public bool CausaAtiva(int dia) => dia >= Inicio && dia < Inicio + Duracao;

    /// <summary>A causa pode ter sido consertada e o galinheiro ainda estar voltando ao normal.</summary>
    public bool Acabou(int dia) => Efeitos.All(e => dia - Inicio > e.UltimoDia(Duracao));

    public double Multiplica(Medida medida, int dia)
    {
        var fator = 1.0;
        foreach (var e in Efeitos)
            if (e.Medida == medida) fator *= 1 + e.Valor(dia - Inicio, Duracao);
        return fator;
    }

    public double Soma(Medida medida, int dia)
    {
        var pontos = 0.0;
        foreach (var e in Efeitos)
            if (e.Medida == medida) pontos += e.Valor(dia - Inicio, Duracao);
        return pontos;
    }
}
