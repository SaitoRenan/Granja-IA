using Granja.Dominio;
using Granja.Simulador;
using static Granja.Testes.Simulador.Ajuda;

namespace Granja.Testes.Simulador;

public class DeterminismoTestes
{
    [Fact]
    public void Sorteio_da_os_numeros_do_algoritmo_e_nao_os_do_NET()
    {
        // Calculados à parte, em Python, com um SplitMix64 conferido contra os valores publicados do algoritmo.
        var s = new Sorteio(2026, Uso.Corpo, galinheiro: 4, dia: 90);
        Assert.Equal([0.6991032335702565, 0.2504700469212119, 0.21268922005358915], new[] { s.Numero(), s.Numero(), s.Numero() });

        var negativa = new Sorteio(-1, Uso.Clima);
        Assert.Equal([0.8035317474921745, 0.25143444716995833, 0.22258800071786533], new[] { negativa.Numero(), negativa.Numero(), negativa.Numero() });
    }

    [Fact]
    public void Mesma_semente_e_mesmos_pedidos_dao_a_mesma_granja()
    {
        var (a, b) = (Montar(7, 20, problemas: true), Montar(7, 20, problemas: true));
        var (diasA, diasB) = (ComPedidos(a), ComPedidos(b));

        Assert.Equal(diasA, diasB);
        Assert.Equal(a.Incidentes, b.Incidentes);
        Assert.Equal(a.Galinheiros, b.Galinheiros);

        static List<LancamentoSimulado> ComPedidos(ISimulacao granja)
        {
            var dias = Avancar(granja, 40);
            granja.CausarProblema("B4", Causa.Agua, 0.7);
            dias.AddRange(Avancar(granja, 10));
            granja.CausarProblema("A2", Causa.Calor, 0.4);
            dias.AddRange(Avancar(granja, 50));
            return dias;
        }
    }

    [Fact]
    public void Outra_semente_da_outra_granja() =>
        Assert.NotEqual(Avancar(Montar(7), 10), Avancar(Montar(8), 10));

    [Fact]
    public void Problema_pedido_so_mexe_no_galinheiro_do_pedido()
    {
        var (com, sem) = (Montar(11, 20), Montar(11, 20));
        Avancar(com, 30);
        Avancar(sem, 30);
        com.CausarProblema("B4", Causa.Calor, 0.9);
        var (diasCom, diasSem) = (Avancar(com, 30), Avancar(sem, 30));

        Assert.Equal(diasSem.Where(x => x.Galinheiro != "B4"), diasCom.Where(x => x.Galinheiro != "B4"));
        Assert.NotEqual(diasSem.Where(x => x.Galinheiro == "B4"), diasCom.Where(x => x.Galinheiro == "B4"));
    }
}
