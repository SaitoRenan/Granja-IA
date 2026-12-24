using System.Globalization;
using Granja.Gerador;

namespace Granja.Testes.Simulador;

public sealed class GeradorTestes : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("granja-gerador").FullName;

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private string[] Gerar(string nome, int treino, string arquivo = "dados.csv")
    {
        var saida = Path.Combine(_pasta, nome);
        GeradorDeDados.Gerar(new(saida, treino, 1, 1, 1, Galinheiros: 3, Dias: 100, Semente: 5), TextWriter.Null);
        return File.ReadAllLines(Path.Combine(saida, arquivo));
    }

    [Fact]
    public void Dados_no_formato_do_contrato_mesmo_em_computador_com_virgula()
    {
        var antes = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
        string[] linhas;
        try { linhas = Gerar("a", treino: 2); }
        finally { CultureInfo.CurrentCulture = antes; }

        Assert.Equal("mundo,granja,galinheiro,dia,semana,linhagem,esperado,aves_vivas,ovos,sujos,mortas,racao_kg,agua_l,tmax,tmin", linhas[0]);
        Assert.Equal(1 + 5 * 3 * 100, linhas.Length);
        Assert.All(linhas, l => Assert.Equal(15, l.Split(',').Length));
        Assert.Equal(["treino", "validacao", "teste", "teste_alterado"], linhas.Skip(1).Select(l => l.Split(',')[0]).Distinct());
        Assert.All(linhas.Skip(1), l => Assert.True(DateOnly.TryParseExact(l.Split(',')[3], "yyyy-MM-dd", out _)));
    }

    [Fact]
    public void Gabarito_aponta_para_galinheiros_que_existem()
    {
        var dados = Gerar("b", treino: 6).Skip(1).Select(l => l.Split(',')).Select(c => (c[0], c[1], c[2], c[3])).ToHashSet();
        var incidentes = File.ReadAllLines(Path.Combine(_pasta, "b", "incidentes.csv"));

        Assert.Equal("mundo,granja,galinheiro,id,inicio,fim,causa,severidade", incidentes[0]);
        Assert.True(incidentes.Length > 5);
        foreach (var c in incidentes.Skip(1).Select(l => l.Split(',')))
        {
            Assert.Contains((c[0], c[1], c[2], c[4]), dados);
            Assert.Contains(c[6], new[] { "agua", "calor", "doenca", "racao", "luz", "acaro" });
        }
    }

    [Fact]
    public void Mais_granjas_no_treino_nao_mudam_o_teste()
    {
        static IEnumerable<string> SoTeste(string[] linhas) => linhas.Where(l => l.StartsWith("teste"));
        Assert.Equal(SoTeste(Gerar("c", treino: 1)), SoTeste(Gerar("d", treino: 3)));
    }

    [Fact]
    public void Linha_de_comando_do_design_e_entendida()
    {
        var o = Opcoes.Ler("--saida x --granjas-treino 60 --granjas-validacao 15 --granjas-teste 20 --granjas-alteradas 21 --galinheiros 12 --dias 240 --semente 2026".Split(' '));
        Assert.Equal(new Opcoes("x", 60, 15, 20, 21, 12, 240, 2026), o);
    }

    [Theory]
    [InlineData("--dias 240")]
    [InlineData("--saida x --dia 240")]
    [InlineData("--saida x --dias muitos")]
    [InlineData("--saida x --galinheiros 21")]
    [InlineData("--saida x --dias")]
    public void Comando_errado_para_com_aviso(string comando) =>
        Assert.Throws<ArgumentException>(() => Opcoes.Ler(comando.Split(' ')));
}
