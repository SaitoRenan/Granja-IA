namespace Granja.Dominio;

// O que a API devolve, o painel desenha e o copiloto lê. Em JSON os nomes ficam em camelCase
// e as causas em minúsculas ("agua", "calor"...).

/// <summary>Risco é null enquanto o lote não tem 28 dias: a rede ainda não opina.</summary>
public sealed record GalinheiroNaLista(
    string Codigo, string Bloco, Linhagem Linhagem, int Semana, int AvesVivas,
    double? Producao3d, double? Esperado, double? Risco, Causa CausaProvavel, bool AlertaAberto,
    IReadOnlyList<double?> Producao14d);

public sealed record ResumoGranja(
    DateOnly Dia, int Aves, int Ovos, double Caixas, double? Producao, double? ProducaoSemanaAnterior,
    int Mortas, double RacaoKg, int GalinheirosComRegistro, int GalinheirosTotal, int AlertasAbertos,
    IReadOnlyList<GalinheiroNaLista> Galinheiros);

public sealed record DiaVista(
    DateOnly Dia, int AvesVivas, int? Ovos, int? Sujos, int? Mortas, double? RacaoKg, double? AguaL,
    double? Tmax, double? Tmin, double? Producao, double? Producao3d, double? Esperado,
    double? GramasPorAve, double? MlPorAve, double? Risco, Causa? CausaProvavel);

public sealed record DetalheGalinheiro(GalinheiroNaLista Atual, IReadOnlyList<DiaVista> Dias);

public sealed record ProbabilidadeDeCausa(Causa Causa, double Probabilidade);

/// <summary>Quanto cada medida pesou. <c>Peso</c> é quanto o risco cai (0 a 1) quando ela é trocada pelo normal do galinheiro.</summary>
public sealed record Contribuicao(string Medida, double Peso, string Observacao);

/// <summary>Resposta da rede para o último dia do histórico. Risco é 1 menos a chance de estar normal.</summary>
public sealed record Avaliacao(
    string Galinheiro, DateOnly Dia, double Risco, Causa CausaProvavel, IReadOnlyList<ProbabilidadeDeCausa> Causas);

public sealed record Diagnostico(
    string Galinheiro, DateOnly Dia, double Risco, double Limiar, Causa CausaProvavel,
    IReadOnlyList<ProbabilidadeDeCausa> Causas, IReadOnlyList<Contribuicao> Contribuicoes,
    IReadOnlyList<string> OQueConferir, string Explicacao);

/// <summary>Produção de 3 dias prevista. Em 8 de cada 10 vezes o valor real deve cair entre P10 e P90.</summary>
public sealed record PontoPrevisto(DateOnly Dia, double P10, double P50, double P90);

public sealed record Previsao(string Galinheiro, DateOnly Base, IReadOnlyList<PontoPrevisto> Pontos);

public sealed record RetornoDoAlerta(bool Confirmado, Causa? CausaReal, string? Observacao, string Autor, DateTime Quando);

public sealed record AlertaVista(
    int Id, string Galinheiro, DateOnly AbertoEm, DateOnly? FechadoEm, double Risco, Causa Causa, string Texto,
    RetornoDoAlerta? Retorno);

public sealed record ChamadoVista(
    int Id, string Galinheiro, Causa? Causa, string Titulo, string Texto, int Urgencia,
    DateOnly AbertoEm, string AbertoPor, DateOnly? ResolvidoEm, string? Solucao);

public sealed record NovoChamado(string Galinheiro, Causa? Causa, string Titulo, string Texto, int Urgencia);
