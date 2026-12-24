using System.Globalization;
using Granja.Dominio;
using Granja.Simulador;

namespace Granja.Gerador;

/// <summary>Escreve os dados de treino e de teste, e o gabarito em um arquivo separado.</summary>
public static class GeradorDeDados
{
    /// <summary>Por mundo. Mantém o número da granja único: 1001 em diante é treino, 2001 é validação e assim por diante.</summary>
    public const int MaximoDeGranjas = 999;

    public static int Gerar(Opcoes o, TextWriter tela)
    {
        (string Mundo, int Granjas, ParametrosDoMundo Regras)[] mundos =
        [
            ("treino", o.GranjasTreino, ParametrosDoMundo.Normal),
            ("validacao", o.GranjasValidacao, ParametrosDoMundo.Normal),
            ("teste", o.GranjasTeste, ParametrosDoMundo.Normal),
            ("teste_alterado", o.GranjasAlteradas, ParametrosDoMundo.Alterado),
        ];

        Directory.CreateDirectory(o.Saida);
        using var dados = Abrir(o.Saida, "dados.csv", "mundo,granja,galinheiro,dia,semana,linhagem,esperado,aves_vivas,ovos,sujos,mortas,racao_kg,agua_l,tmax,tmin");
        using var incidentes = Abrir(o.Saida, "incidentes.csv", "mundo,granja,galinheiro,id,inicio,fim,causa,severidade");

        for (var m = 0; m < mundos.Length; m++)
        {
            var (mundo, granjas, regras) = mundos[m];
            var causas = new List<Causa>();
            for (var i = 0; i < granjas; i++)
            {
                var granja = (m + 1) * 1000 + i + 1;
                causas.AddRange(GerarGranja(o, mundo, granja, i, regras, dados, incidentes));
            }
            var porCausa = causas.CountBy(c => c).OrderBy(c => c.Key).Select(c => $"{c.Key.ToString().ToLowerInvariant()} {c.Value}");
            tela.WriteLine($"{mundo}: {granjas} granjas, {granjas * o.Galinheiros * o.Dias} linhas, {causas.Count} incidentes ({string.Join(", ", porCausa)})");
        }
        return 0;
    }

    private static IEnumerable<Causa> GerarGranja(Opcoes o, string mundo, int granja, int i, ParametrosDoMundo regras, TextWriter dados, TextWriter incidentes)
    {
        // A semente depende do número da granja, e não da ordem: pôr mais granjas no treino não muda o teste.
        var semente = unchecked(o.Semente * 10_007 + granja);
        // Cada granja começa em uma época do ano, senão a rede confundiria estação com idade do lote.
        var inicio = new DateOnly(2024, 1, 1).AddDays(i * 37 % 365);
        var granjaSimulada = GranjaSimulada.Criar(new(semente, inicio, o.Galinheiros, ProblemasPorConta: true), regras);

        for (var d = 0; d < o.Dias; d++)
        {
            // A ficha é lida antes de avançar porque a troca de lote acontece no fim do dia.
            var linhagens = granjaSimulada.Galinheiros.ToDictionary(g => g.Codigo, g => g.Linhagem);
            foreach (var x in granjaSimulada.AvancarDia()) dados.WriteLine(Linha(mundo, granja, linhagens[x.Galinheiro], x));
        }
        foreach (var x in granjaSimulada.Incidentes)
        {
            incidentes.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{mundo},{granja},{x.Galinheiro},{x.Id},{x.Inicio:yyyy-MM-dd},{x.Fim:yyyy-MM-dd},{x.Causa.ToString().ToLowerInvariant()},{x.Severidade}"));
        }
        return granjaSimulada.Incidentes.Select(x => x.Causa);
    }

    private static string Linha(string mundo, int granja, Linhagem linhagem, LancamentoSimulado x)
    {
        var d = x.Dia;
        var esperado = CurvaDeProducao.Meio(linhagem, d.Semana);
        // Ponto decimal em qualquer computador; campo null vira vazio.
        return string.Create(CultureInfo.InvariantCulture,
            $"{mundo},{granja},{x.Galinheiro},{d.Dia:yyyy-MM-dd},{d.Semana},{linhagem.ToString().ToLowerInvariant()},{esperado},{d.AvesVivas},{d.Ovos},{d.Sujos},{d.Mortas},{d.RacaoKg},{d.AguaL},{d.Tmax},{d.Tmin}");
    }

    private static StreamWriter Abrir(string pasta, string nome, string cabecalho)
    {
        var arquivo = new StreamWriter(Path.Combine(pasta, nome)) { NewLine = "\n" };
        arquivo.WriteLine(cabecalho);
        return arquivo;
    }
}
