namespace Granja.Dominio;

/// <summary>O que pode estar acontecendo em um galinheiro. A ordem é a mesma das saídas da rede neural.</summary>
public enum Causa
{
    Normal = 0,
    Agua = 1,
    Calor = 2,
    Doenca = 3,
    Racao = 4,
    Luz = 5,
    Acaro = 6,
}

public enum Linhagem
{
    Vermelha = 0,
    Branca = 1,
}

/// <summary>
/// Um dia de um galinheiro, do jeito que o funcionário lança. Campo vazio (null) é o que não foi anotado.
/// <c>AvesVivas</c> é o que o sistema sabe no começo do dia: aves alojadas menos as mortes já lançadas.
/// </summary>
public sealed record DiaDoGalinheiro(
    DateOnly Dia,
    int Semana,
    int AvesVivas,
    int? Ovos,
    int? Sujos,
    int? Mortas,
    double? RacaoKg,
    double? AguaL,
    double? Tmax,
    double? Tmin);

/// <summary>Todos os dias conhecidos de um galinheiro, do mais antigo para o mais novo, sem repetir dia.</summary>
public sealed record HistoricoDoGalinheiro(string Codigo, Linhagem Linhagem, IReadOnlyList<DiaDoGalinheiro> Dias);

/// <summary>Um problema de verdade, com começo e fim. Só o simulador sabe; a rede tenta descobrir.</summary>
public sealed record Incidente(int Id, string Galinheiro, DateOnly Inicio, DateOnly Fim, Causa Causa, double Severidade);
