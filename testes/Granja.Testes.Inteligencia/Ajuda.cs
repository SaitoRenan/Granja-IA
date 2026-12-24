using Granja.Dominio;
using Granja.Inteligencia;
using Granja.Simulador;

namespace Granja.Testes.Inteligencia;

internal static class Ajuda
{
    public static readonly string PastaDosModelos = Path.Combine(AppContext.BaseDirectory, "modelos");
    public static readonly DateOnly Inicio = new(2026, 5, 1);

    /// <summary>Histórico inventado, sem surpresa: 3.600 aves, 9 caixas por dia, 110 g de ração e 220 ml de água por ave.</summary>
    public static HistoricoDoGalinheiro Calmo(int dias = 28, Func<int, DiaDoGalinheiro, DiaDoGalinheiro>? mudar = null) => new("B4", Linhagem.Vermelha,
        [.. Enumerable.Range(0, dias).Select(i =>
        {
            var dia = new DiaDoGalinheiro(Inicio.AddDays(i), 40, 3600, Ovos: 3240, Sujos: 0, Mortas: 0, RacaoKg: 396, AguaL: 792, Tmax: 29, Tmin: 21);
            return mudar?.Invoke(i, dia) ?? dia;
        })]);

    public static float[] Janela(HistoricoDoGalinheiro h) => JanelaDoModelo.Montar(h, h.Dias[^1].Dia);

    public static List<HistoricoDoGalinheiro> DaSimulacao(int semente, int dias, Action<ISimulacao, int>? antesDoDia = null)
    {
        var granja = GranjaSimulada.Criar(new(semente, Inicio, 20, ProblemasPorConta: false));
        var porGalinheiro = granja.Galinheiros.ToDictionary(g => g.Codigo, _ => new List<DiaDoGalinheiro>());
        for (var i = 0; i < dias; i++)
        {
            antesDoDia?.Invoke(granja, i);
            foreach (var x in granja.AvancarDia()) porGalinheiro[x.Galinheiro].Add(x.Dia);
        }
        return [.. granja.Galinheiros.Select(g => new HistoricoDoGalinheiro(g.Codigo, g.Linhagem, porGalinheiro[g.Codigo]))];
    }
}

/// <summary>Uma cópia dos modelos que o teste pode estragar.</summary>
internal sealed class PastaDeTeste : IDisposable
{
    public PastaDeTeste()
    {
        // Com espaço e acento, como a pasta em que o projeto mora.
        Caminho = Path.Combine(Directory.CreateTempSubdirectory("granja").FullName, "Área de Códigos");
        Directory.CreateDirectory(Caminho);
        foreach (var nome in new[] { "modelo.json", "detector.onnx", "previsao.onnx" })
            File.Copy(Path.Combine(Ajuda.PastaDosModelos, nome), Arquivo(nome));
    }

    public string Caminho { get; }

    public string Arquivo(string nome) => Path.Combine(Caminho, nome);

    public void Trocar(string de, string para)
    {
        var json = File.ReadAllText(Arquivo("modelo.json"));
        Assert.Contains(de, json);
        File.WriteAllText(Arquivo("modelo.json"), json.Replace(de, para));
    }

    public void TrocarLimiar(string limiar)
    {
        var json = File.ReadAllText(Arquivo("modelo.json"));
        var novo = System.Text.RegularExpressions.Regex.Replace(json, "\"limiar\": *[0-9.eE-]+", $"\"limiar\": {limiar}");
        Assert.NotEqual(json, novo);
        File.WriteAllText(Arquivo("modelo.json"), novo);
    }

    public void Dispose() => Directory.Delete(Path.GetDirectoryName(Caminho)!, recursive: true);
}
