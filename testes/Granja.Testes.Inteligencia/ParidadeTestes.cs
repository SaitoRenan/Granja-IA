using System.Text.Json;
using Granja.Dominio;
using Granja.Inteligencia;

namespace Granja.Testes.Inteligencia;

/// <summary>A mesma janela precisa dar o mesmo número no Python, onde a rede foi treinada, e no C#, onde ela trabalha.</summary>
public class ParidadeTestes
{
    private sealed record Exemplos(float?[][][] Janelas, double[][] ProbCausa, double[][][] Quantis);

    private static readonly Exemplos Dados = JsonSerializer.Deserialize<Exemplos>(
        File.ReadAllText(Path.Combine(Ajuda.PastaDosModelos, "exemplos.json")), JsonSerializerOptions.Web)!;

    private static float[] Janelas => [.. Dados.Janelas.SelectMany(j => j).SelectMany(dia => dia).Select(v => v ?? float.NaN)];

    [Fact]
    public void Os_exemplos_cobrem_dia_faltando()
    {
        Assert.True(Dados.Janelas.Length >= 5);
        Assert.All(Dados.Janelas, j => Assert.Equal((JanelaDoModelo.Dias, JanelaDoModelo.Canais), (j.Length, j[0].Length)));
        Assert.Contains(Janelas, float.IsNaN);
    }

    [Fact]
    public void Detector_da_o_mesmo_que_no_Python()
    {
        using var ia = InteligenciaOnnx.CarregarOnnx(Ajuda.PastaDosModelos);
        Comparar([.. Dados.ProbCausa.SelectMany(p => p)], ia.RodarDetector(Janelas));
    }

    [Fact]
    public void Previsao_da_o_mesmo_que_no_Python()
    {
        using var ia = InteligenciaOnnx.CarregarOnnx(Ajuda.PastaDosModelos);
        Comparar([.. Dados.Quantis.SelectMany(q => q).SelectMany(dia => dia)], ia.RodarPrevisao(Janelas));
    }

    private static void Comparar(double[] python, float[] csharp)
    {
        Assert.Equal(python.Length, csharp.Length);
        for (var i = 0; i < python.Length; i++)
            Assert.True(Math.Abs(python[i] - csharp[i]) < 1e-4, $"Posição {i}: Python {python[i]}, C# {csharp[i]}");
    }
}
