using Granja.Dominio;

namespace Granja.Simulador;

/// <summary>
/// O que cada problema e cada susto faz com os números do galinheiro.
/// Os valores saem de faixas largas: se cada causa tivesse sempre a mesma cara, a rede decoraria a cara.
/// </summary>
internal static class Problemas
{
    /// <summary>Quantos dias até alguém perceber e consertar. O grave se percebe antes, menos na doença e no ácaro.</summary>
    public static int SortearDuracao(Causa causa, double severidade, Sorteio s)
    {
        var (min, max) = causa switch
        {
            Causa.Agua => (2, 8 - 3 * severidade),
            Causa.Calor => (3, 8),
            Causa.Doenca => (9, 24),
            Causa.Racao => (5, 14 - 3 * severidade),
            Causa.Luz => (5, 17 - 4 * severidade),
            Causa.Acaro => (21, 50),
            _ => throw new ArgumentOutOfRangeException(nameof(causa), causa, "Não é um problema."),
        };
        return s.Inteiro(min, (int)max);
    }

    /// <summary>Os efeitos de um problema. Os máximos abaixo são os de severidade 1.</summary>
    public static IReadOnlyList<Efeito> Efeitos(Causa causa, double severidade, ParametrosDoMundo mundo, Sorteio s)
    {
        var tamanho = severidade * s.Entre(mundo.ForcaDosEfeitos);
        var ritmo = s.Entre(mundo.RitmoDosEfeitos);
        // Morte em massa só aparece no caso grave: com o quadrado, meia severidade dá um quarto das mortes.
        var tamanhoDasMortes = tamanho * severidade;

        Efeito Novo(Medida medida, Faixa maximo, Faixa atraso, Faixa subida, Faixa descida) => new(
            medida,
            s.Entre(maximo) * (medida == Medida.Mortes ? tamanhoDasMortes : tamanho),
            s.Entre(atraso) * ritmo,
            Math.Max(1, s.Entre(subida) * ritmo),
            Math.Max(1, s.Entre(descida) * ritmo));

        return causa switch
        {
            // Linha entupida: primeiro falta água, depois elas comem menos, depois botam menos.
            Causa.Agua =>
            [
                Novo(Medida.Agua, new(-0.2, -0.65), new(0, 0), new(1, 2), new(1, 2)),
                Novo(Medida.Racao, new(-0.08, -0.32), new(0, 1.5), new(1, 3), new(2, 4)),
                Novo(Medida.Producao, new(-0.08, -0.36), new(1, 3), new(2, 4), new(4, 10)),
                Novo(Medida.Mortes, new(0, 0.3), new(1, 2), new(1, 3), new(1, 3)),
            ],
            // Bebem mais e comem menos na hora; os ovos caem um ou dois dias depois.
            Causa.Calor =>
            [
                Novo(Medida.Agua, new(0.08, 0.4), new(0, 0.5), new(1, 2), new(1, 3)),
                Novo(Medida.Racao, new(-0.06, -0.26), new(0, 0.5), new(1, 2), new(2, 4)),
                Novo(Medida.Producao, new(-0.05, -0.22), new(1, 2), new(2, 4), new(4, 9)),
                Novo(Medida.Mortes, new(0.03, 0.6), new(0, 1), new(1, 3), new(1, 2)),
                Novo(Medida.Sujos, new(0, 2), new(1, 2), new(2, 4), new(3, 6)),
            ],
            // Tudo em curva: começa quase sem dar para ver. Em alguns casos a febre faz beber mais, e não menos.
            Causa.Doenca =>
            [
                Novo(Medida.Racao, new(-0.08, -0.36), new(0, 3), new(4, 9), new(5, 10)),
                Novo(Medida.Agua, s.Chance(0.15) ? new(0.04, 0.15) : new(-0.05, -0.3), new(0, 3), new(4, 9), new(5, 10)),
                Novo(Medida.Producao, new(-0.1, -0.5), new(1, 4), new(5, 12), new(8, 18)),
                Novo(Medida.Mortes, new(0.06, 0.9), new(2, 5), new(5, 10), new(4, 8)),
                Novo(Medida.Sujos, new(0, 4), new(1, 5), new(4, 9), new(5, 10)),
            ],
            // Ou elas recusam a ração, ou comem mais para compensar a que está fraca.
            Causa.Racao => ComConsumoAlterado(s.Chance(0.6) ? new(-0.07, -0.3) : new(0.05, 0.17)),
            // Menos horas de luz: o corpo leva dias para sentir, e elas quase não mudam o que bebem.
            Causa.Luz =>
            [
                Novo(Medida.Producao, new(-0.07, -0.32), new(2, 4), new(3, 6), new(7, 15)),
                Novo(Medida.Racao, new(-0.02, -0.1), new(1, 4), new(3, 5), new(4, 8)),
                Novo(Medida.Agua, new(0, -0.04), new(1, 4), new(3, 5), new(4, 8)),
            ],
            // Escorrega por semanas. Elas perdem sangue e comem mais para repor.
            Causa.Acaro =>
            [
                Novo(Medida.Producao, new(-0.05, -0.22), new(3, 8), new(16, 32), new(10, 20)),
                Novo(Medida.Racao, new(0.02, 0.12), new(2, 6), new(12, 25), new(8, 15)),
                Novo(Medida.Agua, new(0, 0.05), new(2, 6), new(12, 25), new(8, 15)),
                Novo(Medida.Mortes, new(0.005, 0.05), new(5, 12), new(12, 25), new(6, 12)),
            ],
            _ => throw new ArgumentOutOfRangeException(nameof(causa), causa, "Não é um problema."),
        };

        IReadOnlyList<Efeito> ComConsumoAlterado(Faixa consumo)
        {
            var racao = Novo(Medida.Racao, consumo, new(0, 1), new(1, 3), new(2, 5));
            var efeitos = new List<Efeito>
            {
                racao,
                racao with { Medida = Medida.Agua, Maximo = racao.Maximo * s.Entre(0.2, 0.6) },
                Novo(Medida.Producao, new(-0.06, -0.3), new(2, 4), new(2, 5), new(4, 10)),
            };
            if (s.Chance(0.5)) efeitos.Add(Novo(Medida.Sujos, new(1, 7), new(1, 3), new(2, 5), new(2, 6)));
            if (s.Chance(0.25)) efeitos.Add(Novo(Medida.Mortes, new(0.02, 0.12), new(2, 4), new(2, 5), new(2, 5)));
            return efeitos;
        }
    }

    /// <summary>
    /// Sustos: mexem nos números, mas não são problema e não entram no gabarito.
    /// Servem para punir quem dá alarme à toa. O dia quente sem estrago fica no clima e a contagem atrasada, no caderno.
    /// </summary>
    public static IEnumerable<Ocorrencia> SortearSustos(int dia, int semana, Sorteio s)
    {
        // Troca de ração: elas estranham por uns dias e comem um pouco mais ou um pouco menos.
        if (s.Chance(0.008))
        {
            var consumo = s.Entre(0.04, 0.1) * (s.Chance(0.6) ? -1 : 1);
            yield return new(dia, s.Inteiro(1, 4), [new(Medida.Racao, consumo, 0, 1, s.Entre(1, 3))]);
        }
        // Muda de penas de parte das aves, comum em lote velho: bota menos por umas semanas e volta sozinho.
        if (semana >= 50 && s.Chance(0.0012))
        {
            yield return new(dia, s.Inteiro(8, 20),
            [
                new(Medida.Producao, s.Entre(-0.02, -0.07), 0, s.Entre(6, 12), s.Entre(8, 18)),
                new(Medida.Racao, s.Entre(-0.04, 0.01), 0, s.Entre(4, 8), s.Entre(4, 8)),
            ]);
        }
        // Amontoaram em um canto por causa de um barulho: morrem algumas em um dia e pronto.
        if (s.Chance(0.002)) yield return new(dia, 1, [new(Medida.Mortes, s.Entre(0.05, 0.25), 0, 1, 1)]);
    }
}
