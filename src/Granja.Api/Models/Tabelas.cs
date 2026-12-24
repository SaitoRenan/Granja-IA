using System.ComponentModel.DataAnnotations;
using Granja.Dominio;

namespace Granja.Api.Models;

// Cada classe daqui é uma tabela do banco e cada propriedade é uma coluna.
// Os índices e as regras que o banco garante ficam em Banco/GranjaContexto.cs.

public class Galinheiro
{
    [MaxLength(10)] public string Codigo { get; set; } = "";
    [MaxLength(10)] public string Bloco { get; set; } = "";
    public Linhagem Linhagem { get; set; }
    public int AvesAlojadas { get; set; }
    public DateOnly Nascimento { get; set; }
    public DateOnly Entrada { get; set; }

    /// <summary>A posição na lista da granja: os B primeiro, depois os A e os C.</summary>
    public int Ordem { get; set; }
}

/// <summary>Um dia de um galinheiro: o que foi lançado e o que a rede achou dele.</summary>
public class Lancamento
{
    [MaxLength(10)] public string Galinheiro { get; set; } = "";
    public DateOnly Dia { get; set; }
    public int Semana { get; set; }
    public int AvesVivas { get; set; }
    public int? Ovos { get; set; }
    public int? Sujos { get; set; }
    public int? Mortas { get; set; }
    public double? RacaoKg { get; set; }
    public double? AguaL { get; set; }
    public double? Tmax { get; set; }
    public double? Tmin { get; set; }

    /// <summary>Quanto a linhagem deveria botar nesta semana. Fica gravado porque o lote pode ser trocado por outro.</summary>
    public double? Esperado { get; set; }

    /// <summary>Fica vazio enquanto o galinheiro não tem os 28 dias que a rede precisa ver.</summary>
    public double? Risco { get; set; }
    public Causa? CausaProvavel { get; set; }

    public DiaDoGalinheiro ParaDia() =>
        new(Dia, Semana, AvesVivas, Ovos, Sujos, Mortas, RacaoKg, AguaL, Tmax, Tmin);

    public static Lancamento De(Galinheiro g, DiaDoGalinheiro d, Avaliacao? avaliacao) => new()
    {
        Galinheiro = g.Codigo,
        Dia = d.Dia,
        Semana = d.Semana,
        AvesVivas = d.AvesVivas,
        Ovos = d.Ovos,
        Sujos = d.Sujos,
        Mortas = d.Mortas,
        RacaoKg = d.RacaoKg,
        AguaL = d.AguaL,
        Tmax = d.Tmax,
        Tmin = d.Tmin,
        Esperado = CurvaDeProducao.Meio(g.Linhagem, d.Semana),
        Risco = avaliacao?.Risco,
        CausaProvavel = avaliacao?.CausaProvavel,
    };
}

public class Alerta
{
    public int Id { get; set; }
    [MaxLength(10)] public string Galinheiro { get; set; } = "";
    public DateOnly AbertoEm { get; set; }
    public DateOnly? FechadoEm { get; set; }
    public double Risco { get; set; }
    public Causa Causa { get; set; }
    [MaxLength(300)] public string Texto { get; set; } = "";

    /// <summary>Dias seguidos com o risco abaixo do limiar. No quarto o alerta fecha.</summary>
    public int DiasAbaixo { get; set; }

    // O retorno da pessoa que foi olhar. Tudo vazio até ela responder.
    public bool? Confirmado { get; set; }
    public Causa? CausaReal { get; set; }
    [MaxLength(500)] public string? Observacao { get; set; }
    [MaxLength(40)] public string? RetornoDe { get; set; }
    public DateTime? RetornoEm { get; set; }
}

public class Chamado
{
    public int Id { get; set; }
    [MaxLength(10)] public string Galinheiro { get; set; } = "";
    public Causa? Causa { get; set; }
    [MaxLength(80)] public string Titulo { get; set; } = "";
    [MaxLength(1000)] public string Texto { get; set; } = "";
    public int Urgencia { get; set; }
    public DateOnly AbertoEm { get; set; }
    [MaxLength(40)] public string AbertoPor { get; set; } = "";
    public DateOnly? ResolvidoEm { get; set; }
    [MaxLength(1000)] public string? Solucao { get; set; }
}

/// <summary>Um problema que alguém pediu na tela de simulação.</summary>
public class ProblemaCausado
{
    public int Id { get; set; }
    [MaxLength(10)] public string Galinheiro { get; set; } = "";
    public Causa Causa { get; set; }
    public double Severidade { get; set; }

    /// <summary>Quantos dias a granja tinha na hora do pedido. Sem isso não dá para refazer a mesma granja.</summary>
    public int DepoisDeDias { get; set; }
    public DateOnly Inicio { get; set; }
    public DateOnly Fim { get; set; }
}

/// <summary>Uma linha só. Com ela e os problemas pedidos, a granja inteira pode ser refeita do zero.</summary>
public class EstadoDaSimulacao
{
    public int Id { get; set; } = 1;
    public int Semente { get; set; }
    public DateOnly Inicio { get; set; }
    public int Galinheiros { get; set; }
    public bool ProblemasPorConta { get; set; }
    public int DiasPassados { get; set; }

    /// <summary>A versão da rede que avaliou os dias da história.</summary>
    [MaxLength(40)] public string Modelo { get; set; } = "";

    /// <summary>Muda a cada gravação. Se mudou desde a leitura, outra pessoa mexeu na granja no meio.</summary>
    [ConcurrencyCheck] public Guid Versao { get; set; } = Guid.NewGuid();

    public DateOnly Hoje => Inicio.AddDays(DiasPassados - 1);

    public ConfiguracaoDaSimulacao Configuracao() => new(Semente, Inicio, Galinheiros, ProblemasPorConta);
}

public class Usuario
{
    public int Id { get; set; }
    [MaxLength(40)] public string Nome { get; set; } = "";
    [MaxLength(20)] public string Papel { get; set; } = "";
    [MaxLength(200)] public string SenhaHash { get; set; } = "";
}
