using Granja.Api.Models;
using Granja.Dominio;

namespace Granja.Api.Services;

/// <summary>Quando um alerta abre, muda e fecha. Não mexe com banco: recebe a avaliação do dia e decide.</summary>
public static class RegraDeAlerta
{
    /// <summary>Um dia bom no meio não quer dizer que passou: a contagem dos ovos balança muito de um dia para o outro.</summary>
    public const int DiasParaFechar = 4;

    /// <summary>Aplica a avaliação do dia. Muda o alerta aberto, se houver, e devolve um novo quando for hora de abrir.</summary>
    public static Alerta? Aplicar(Alerta? aberto, Avaliacao avaliacao, double limiar)
    {
        if (avaliacao.Risco < limiar)
        {
            if (aberto is not null && ++aberto.DiasAbaixo >= DiasParaFechar) aberto.FechadoEm = avaliacao.Dia;
            return null;
        }

        var alerta = aberto ?? new Alerta { Galinheiro = avaliacao.Galinheiro, AbertoEm = avaliacao.Dia };
        alerta.DiasAbaixo = 0;
        // Risco e causa são sempre os do último dia com alarme. Num dia calmo a causa é "normal" e não diria nada.
        alerta.Risco = avaliacao.Risco;
        alerta.Causa = avaliacao.CausaProvavel;
        alerta.Texto = Texto(alerta.Causa);
        return aberto is null ? alerta : null;
    }

    private static string Texto(Causa causa) => causa switch
    {
        Causa.Agua => "Pode ser falta de água. Confira a linha, o filtro e os bicos.",
        Causa.Calor => "Pode ser estresse por calor. Confira os ventiladores, a nebulização e se a água está fresca.",
        Causa.Doenca => "Pode ser começo de doença. Olhe as aves de perto e chame o veterinário.",
        Causa.Racao => "Pode ser a ração. Confira cheiro, mofo e a última entrega.",
        Causa.Luz => "Pode ser falha na luz. Confira o relógio e as lâmpadas.",
        Causa.Acaro => "Pode ser ácaro. À noite, olhe os ninhos, as frestas e a pele das aves.",
        _ => "Os números saíram do normal. Vá ver o galinheiro.",
    };
}
