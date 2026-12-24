using Granja.Api.Models;
using Granja.Api.Services;
using Granja.Dominio;

namespace Granja.Testes.Api;

public class RegraDeAlertaTests
{
    private const double Limiar = 0.5;
    private static readonly DateOnly Dia1 = new(2026, 3, 1);

    [Fact]
    public void Abre_quando_o_risco_chega_no_limiar()
    {
        Assert.Null(RegraDeAlerta.Aplicar(null, Avaliacao(1, 0.49, Causa.Normal), Limiar));

        var alerta = RegraDeAlerta.Aplicar(null, Avaliacao(1, 0.5, Causa.Agua), Limiar);

        Assert.NotNull(alerta);
        Assert.Equal(("B4", Dia1, Causa.Agua, 0.5), (alerta.Galinheiro, alerta.AbertoEm, alerta.Causa, alerta.Risco));
        Assert.Contains("água", alerta.Texto);
    }

    [Fact]
    public void Enquanto_aberto_segue_o_ultimo_dia_com_alarme()
    {
        var alerta = RegraDeAlerta.Aplicar(null, Avaliacao(1, 0.6, Causa.Agua), Limiar)!;

        Assert.Null(RegraDeAlerta.Aplicar(alerta, Avaliacao(2, 0.8, Causa.Doenca), Limiar));
        Assert.Equal((0.8, Causa.Doenca), (alerta.Risco, alerta.Causa));
        Assert.Contains("veterinário", alerta.Texto);

        RegraDeAlerta.Aplicar(alerta, Avaliacao(3, 0.1, Causa.Normal), Limiar);
        Assert.Equal((0.8, Causa.Doenca), (alerta.Risco, alerta.Causa));
        Assert.Equal(Dia1, alerta.AbertoEm);
    }

    [Fact]
    public void Fecha_no_quarto_dia_seguido_abaixo_e_um_alarme_no_meio_zera_a_conta()
    {
        var alerta = RegraDeAlerta.Aplicar(null, Avaliacao(1, 0.9, Causa.Agua), Limiar)!;

        foreach (var dia in new[] { 2, 3, 4 }) RegraDeAlerta.Aplicar(alerta, Avaliacao(dia, 0.1, Causa.Normal), Limiar);
        RegraDeAlerta.Aplicar(alerta, Avaliacao(5, 0.7, Causa.Agua), Limiar);
        foreach (var dia in new[] { 6, 7, 8 }) RegraDeAlerta.Aplicar(alerta, Avaliacao(dia, 0.1, Causa.Normal), Limiar);
        Assert.Null(alerta.FechadoEm);

        RegraDeAlerta.Aplicar(alerta, Avaliacao(9, 0.1, Causa.Normal), Limiar);
        Assert.Equal(Dia1.AddDays(8), alerta.FechadoEm);
    }

    private static Avaliacao Avaliacao(int dia, double risco, Causa causa) =>
        new("B4", Dia1.AddDays(dia - 1), risco, causa, []);
}
