namespace Granja.Dominio;

/// <summary>
/// A entrada da rede neural: os últimos 28 dias do galinheiro, 10 números por dia, sem nenhuma conta antes.
/// O que falta vai como NaN. Normalizar e tratar o NaN é trabalho da própria rede, dentro do arquivo .onnx.
/// Assim o Python que treina e o C# que usa nunca fazem uma conta diferente um do outro.
/// </summary>
public static class JanelaDoModelo
{
    public const int Dias = 28;
    public const int Canais = 10;

    /// <summary>A ordem destes nomes é parte do contrato com o Python. Não mudar sem treinar de novo.</summary>
    public static readonly IReadOnlyList<string> Nomes =
        ["ovos", "sujos", "mortas", "racao_kg", "agua_l", "tmax", "tmin", "aves_vivas", "semana", "esperado"];

    /// <summary>Janela que termina em <paramref name="fim"/>. A última linha é o próprio dia.</summary>
    public static float[] Montar(HistoricoDoGalinheiro h, DateOnly fim)
    {
        var janela = new float[Dias * Canais];
        Array.Fill(janela, float.NaN);
        var primeiro = fim.DayNumber - Dias + 1;

        foreach (var d in h.Dias)
        {
            var linha = d.Dia.DayNumber - primeiro;
            if (linha < 0 || linha >= Dias) continue;
            var p = linha * Canais;
            janela[p + 0] = d.Ovos ?? float.NaN;
            janela[p + 1] = d.Sujos ?? float.NaN;
            janela[p + 2] = d.Mortas ?? float.NaN;
            janela[p + 3] = (float)(d.RacaoKg ?? double.NaN);
            janela[p + 4] = (float)(d.AguaL ?? double.NaN);
            janela[p + 5] = (float)(d.Tmax ?? double.NaN);
            janela[p + 6] = (float)(d.Tmin ?? double.NaN);
            janela[p + 7] = d.AvesVivas;
            janela[p + 8] = d.Semana;
            janela[p + 9] = (float)(CurvaDeProducao.Meio(h.Linhagem, d.Semana) ?? double.NaN);
        }
        return janela;
    }
}
