using Granja.Inteligencia;

namespace Granja.Testes.Inteligencia;

public sealed class CargaTestes : IDisposable
{
    private readonly PastaDeTeste _pasta = new();

    public void Dispose() => _pasta.Dispose();

    private string ErroAoCarregar() =>
        Assert.Throws<InvalidDataException>(() => { InteligenciaOnnx.Carregar(_pasta.Caminho).Dispose(); }).Message;

    [Fact]
    public void Carrega_de_uma_pasta_com_espaco_e_acento()
    {
        using var ia = InteligenciaOnnx.Carregar(_pasta.Caminho);
        Assert.Equal(File.ReadAllText(_pasta.Arquivo("modelo.json")), ia.Modelo.MetricasJson);
        Assert.InRange(ia.Modelo.Limiar, 0, 1);
        Assert.NotEmpty(ia.Modelo.Versao);
    }

    [Fact]
    public void Ordem_trocada_dos_canais_nao_carrega()
    {
        _pasta.Trocar("\"racao_kg\"", "\"provisorio\"");
        _pasta.Trocar("\"agua_l\"", "\"racao_kg\"");
        _pasta.Trocar("\"provisorio\"", "\"agua_l\"");
        Assert.Contains("canais", ErroAoCarregar());
    }

    [Fact]
    public void Ordem_trocada_das_causas_nao_carrega()
    {
        _pasta.Trocar("\"luz\"", "\"provisorio\"");
        _pasta.Trocar("\"acaro\"", "\"luz\"");
        _pasta.Trocar("\"provisorio\"", "\"acaro\"");
        Assert.Contains("classes", ErroAoCarregar());
    }

    [Theory]
    [InlineData("\"dias\": 28", "\"dias\": 14", "14 dias")]
    [InlineData("\"horizonte\": 7", "\"horizonte\": 5", "5 dias")]
    [InlineData("\"canais\"", "\"colunas\"", "canais")]
    public void Outro_formato_de_janela_nao_carrega(string de, string para, string noErro)
    {
        _pasta.Trocar(de, para);
        Assert.Contains(noErro, ErroAoCarregar());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1.5")]
    public void Limiar_sem_sentido_nao_carrega(string limiar)
    {
        _pasta.TrocarLimiar(limiar);
        Assert.Contains("limiar", ErroAoCarregar());
    }

    [Fact]
    public void Arquivos_das_redes_trocados_nao_carregam()
    {
        File.Copy(Path.Combine(Ajuda.PastaDosModelos, "previsao.onnx"), _pasta.Arquivo("detector.onnx"), overwrite: true);
        Assert.Contains("prob_causa", ErroAoCarregar());
    }

    [Fact]
    public void Arquivo_estragado_ou_faltando_diz_qual_e()
    {
        File.WriteAllText(_pasta.Arquivo("previsao.onnx"), "isto não é uma rede");
        Assert.Contains("previsao.onnx", ErroAoCarregar());

        File.Delete(_pasta.Arquivo("previsao.onnx"));
        Assert.Contains("previsao.onnx", Assert.Throws<FileNotFoundException>(() => InteligenciaOnnx.Carregar(_pasta.Caminho)).Message);

        File.WriteAllText(_pasta.Arquivo("modelo.json"), "{ quebrado");
        Assert.Contains("modelo.json", ErroAoCarregar());
    }
}
