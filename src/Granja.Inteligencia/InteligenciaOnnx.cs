using Granja.Dominio;
using Microsoft.ML.OnnxRuntime;

namespace Granja.Inteligencia;

/// <summary>
/// Roda em C# as duas redes treinadas em Python. Depois de carregada não muda mais nada por dentro,
/// então várias requisições podem usar a mesma instância ao mesmo tempo.
/// </summary>
public sealed class InteligenciaOnnx : IInteligencia
{
    private const string Entrada = "janela";
    private const string SaidaDoDetector = "prob_causa";
    private const string SaidaDaPrevisao = "quantis";
    private const int TamanhoDaJanela = JanelaDoModelo.Dias * JanelaDoModelo.Canais;
    private const int QuantisPorDia = 3;

    private static readonly int Classes = ArquivoDoModelo.ClassesEsperadas.Count;

    private readonly InferenceSession _detector;
    private readonly InferenceSession _previsao;

    private InteligenciaOnnx(ModeloInfo modelo, InferenceSession detector, InferenceSession previsao) =>
        (Modelo, _detector, _previsao) = (modelo, detector, previsao);

    /// <summary><c>MetricasJson</c> é o texto do modelo.json inteiro, do jeito que a rota /api/modelo devolve.</summary>
    public ModeloInfo Modelo { get; }

    public static IInteligencia Carregar(string pastaDosModelos) => CarregarOnnx(pastaDosModelos);

    internal static InteligenciaOnnx CarregarOnnx(string pasta)
    {
        var json = File.ReadAllText(Achar(pasta, "modelo.json"));
        var arquivo = ArquivoDoModelo.Ler(json);
        arquivo.Conferir();

        var detector = Abrir(Achar(pasta, "detector.onnx"), SaidaDoDetector, [Classes]);
        try
        {
            var previsao = Abrir(Achar(pasta, "previsao.onnx"), SaidaDaPrevisao, [ArquivoDoModelo.DiasPrevistos, QuantisPorDia]);
            return new(new(arquivo.Versao ?? "", arquivo.TreinadoEm, arquivo.Limiar, json), detector, previsao);
        }
        catch
        {
            detector.Dispose();
            throw;
        }
    }

    public IReadOnlyList<Avaliacao> Avaliar(IReadOnlyList<HistoricoDoGalinheiro> historicos)
    {
        // Um lote só: 20 galinheiros de uma vez custam quase o mesmo que um.
        var janelas = new float[historicos.Count * TamanhoDaJanela];
        for (var i = 0; i < historicos.Count; i++) Janela(historicos[i]).CopyTo(janelas, i * TamanhoDaJanela);

        var probabilidades = RodarDetector(janelas);
        return [.. historicos.Select((h, i) => Ler(h, probabilidades.AsSpan(i * Classes, Classes)))];
    }

    public Diagnostico Diagnosticar(HistoricoDoGalinheiro historico)
    {
        var janela = Janela(historico);
        var medidas = Medida.Todas;

        // A primeira janela é a de verdade. Em cada uma das outras, uma medida volta ao normal do galinheiro.
        var janelas = new float[(1 + medidas.Count) * TamanhoDaJanela];
        janela.CopyTo(janelas, 0);
        for (var i = 0; i < medidas.Count; i++) medidas[i].VoltarAoNormal(janela).CopyTo(janelas, (i + 1) * TamanhoDaJanela);
        var probabilidades = RodarDetector(janelas);

        var avaliacao = Ler(historico, probabilidades.AsSpan(0, Classes));
        var achados = medidas
            .Select((m, i) => (Peso: Math.Max(0, avaliacao.Risco - Risco(probabilidades.AsSpan((i + 1) * Classes, Classes))), Achado: m.Olhar(janela), m.Nome))
            .OrderByDescending(x => x.Peso)
            .ToList();

        return new(
            historico.Codigo, avaliacao.Dia, avaliacao.Risco, Modelo.Limiar, avaliacao.CausaProvavel, avaliacao.Causas,
            [.. achados.Select(x => new Contribuicao(x.Nome, x.Peso, x.Achado.Texto))],
            Conselhos.OQueConferir(avaliacao.CausaProvavel, historico.Dias),
            Conselhos.Explicar(avaliacao, [.. achados.Where(x => x.Peso >= 0.05).Select(x => x.Achado)]));
    }

    public Previsao Prever(HistoricoDoGalinheiro historico)
    {
        var quantis = RodarPrevisao(Janela(historico));
        var hoje = historico.Dias[^1].Dia;
        return new(historico.Codigo, hoje, [.. Enumerable.Range(0, ArquivoDoModelo.DiasPrevistos).Select(d => new PontoPrevisto(
            hoje.AddDays(d + 1), Porcento(quantis[d * QuantisPorDia]), Porcento(quantis[d * QuantisPorDia + 1]), Porcento(quantis[d * QuantisPorDia + 2])))]);
    }

    public void Dispose()
    {
        _detector.Dispose();
        _previsao.Dispose();
    }

    internal float[] RodarDetector(float[] janelas) => Rodar(_detector, SaidaDoDetector, janelas);

    internal float[] RodarPrevisao(float[] janelas) => Rodar(_previsao, SaidaDaPrevisao, janelas);

    private static float[] Rodar(InferenceSession sessao, string saida, float[] janelas)
    {
        if (janelas.Length == 0) return [];
        long[] formato = [janelas.Length / TamanhoDaJanela, JanelaDoModelo.Dias, JanelaDoModelo.Canais];
        using var entrada = OrtValue.CreateTensorValueFromMemory(janelas, formato);
        using var opcoes = new RunOptions();
        using var saidas = sessao.Run(opcoes, [Entrada], [entrada], [saida]);
        return saidas[0].GetTensorDataAsSpan<float>().ToArray();
    }

    private static float[] Janela(HistoricoDoGalinheiro h) => h.Dias.Count > 0
        ? JanelaDoModelo.Montar(h, h.Dias[^1].Dia)
        : throw new ArgumentException($"O galinheiro {h.Codigo} não tem nenhum dia no histórico.", nameof(h));

    private static double Risco(ReadOnlySpan<float> probabilidades) =>
        Math.Clamp(1.0 - probabilidades[(int)Causa.Normal], 0, 1);

    private Avaliacao Ler(HistoricoDoGalinheiro h, ReadOnlySpan<float> probabilidades)
    {
        var causas = new List<ProbabilidadeDeCausa>(Classes);
        for (var c = 0; c < Classes; c++) causas.Add(new((Causa)c, probabilidades[c]));

        var risco = Risco(probabilidades);
        // Acima do limiar nunca responde "normal", mesmo que nenhuma causa sozinha passe da chance de estar normal.
        var provavel = risco < Modelo.Limiar
            ? Causa.Normal
            : causas.Where(c => c.Causa != Causa.Normal).MaxBy(c => c.Probabilidade)!.Causa;
        return new(h.Codigo, h.Dias[^1].Dia, risco, provavel, causas);
    }

    private static double Porcento(float valor) => Math.Clamp(valor, 0.0, 100.0);

    private static string Achar(string pasta, string nome)
    {
        var caminho = Path.Combine(pasta, nome);
        return File.Exists(caminho) ? caminho : throw new FileNotFoundException($"Não achei {nome} em {Path.GetFullPath(pasta)}. Ele é escrito pelo treino.", caminho);
    }

    private static InferenceSession Abrir(string caminho, string saida, int[] formatoDaSaida)
    {
        // Em bytes, porque o ONNX Runtime pode tropeçar em pasta com acento no Windows ("Área de Trabalho").
        // Uma linha de execução basta: a rede é pequena e o servidor atende várias pessoas.
        using var opcoes = new SessionOptions { IntraOpNumThreads = 1, InterOpNumThreads = 1 };
        InferenceSession sessao;
        try
        {
            sessao = new InferenceSession(File.ReadAllBytes(caminho), opcoes);
        }
        catch (OnnxRuntimeException erro)
        {
            throw new InvalidDataException($"{Path.GetFileName(caminho)} não é um modelo ONNX válido: {erro.Message}", erro);
        }

        try
        {
            ConferirPonta(caminho, sessao.InputMetadata, Entrada, [JanelaDoModelo.Dias, JanelaDoModelo.Canais]);
            ConferirPonta(caminho, sessao.OutputMetadata, saida, formatoDaSaida);
            return sessao;
        }
        catch
        {
            sessao.Dispose();
            throw;
        }
    }

    /// <summary>O primeiro eixo é a quantidade de janelas, que é livre. Os outros têm de bater.</summary>
    private static void ConferirPonta(string caminho, IReadOnlyDictionary<string, NodeMetadata> pontas, string nome, int[] formato)
    {
        var bate = pontas.TryGetValue(nome, out var ponta) && ponta.ElementType == typeof(float) && ponta.Dimensions.Skip(1).SequenceEqual(formato);
        ArquivoDoModelo.Exigir(bate, $"{Path.GetFileName(caminho)} deveria ter \"{nome}\" no formato [N, {string.Join(", ", formato)}]");
    }
}
