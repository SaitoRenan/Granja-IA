namespace Granja.Dominio;

/// <summary>Tudo o que dá para perguntar sobre a granja. Só leitura: o copiloto recebe isto e nada mais.</summary>
public interface IConsultaGranja
{
    Task<ResumoGranja> ResumoAsync(CancellationToken ct = default);
    Task<DetalheGalinheiro?> GalinheiroAsync(string codigo, int dias, CancellationToken ct = default);

    /// <returns>Null se o galinheiro não existe ou se o lote dele ainda não tem 28 dias.</returns>
    Task<Diagnostico?> DiagnosticoAsync(string codigo, CancellationToken ct = default);

    /// <inheritdoc cref="DiagnosticoAsync" path="/returns"/>
    Task<Previsao?> PrevisaoAsync(string codigo, CancellationToken ct = default);

    Task<IReadOnlyList<AlertaVista>> AlertasAsync(bool soAbertos, CancellationToken ct = default);
    Task<IReadOnlyList<ChamadoVista>> ChamadosAsync(Causa? causa, bool soAbertos, CancellationToken ct = default);
}

/// <summary>O que muda dados. Fica separado para o copiloto não conseguir gravar nada sozinho.</summary>
public interface IAcoesGranja
{
    Task<ChamadoVista> AbrirChamadoAsync(NovoChamado novo, string autor, CancellationToken ct = default);
}

/// <summary>A rede neural treinada em Python, rodando em C#.</summary>
public interface IInteligencia : IDisposable
{
    ModeloInfo Modelo { get; }

    /// <summary>Avalia o último dia de cada histórico, todos de uma vez.</summary>
    IReadOnlyList<Avaliacao> Avaliar(IReadOnlyList<HistoricoDoGalinheiro> historicos);

    Diagnostico Diagnosticar(HistoricoDoGalinheiro historico);

    Previsao Prever(HistoricoDoGalinheiro historico);
}

public sealed record ModeloInfo(string Versao, DateTime TreinadoEm, double Limiar, string MetricasJson);

/// <summary>Uma granja inventada que anda um dia por vez. A mesma semente e os mesmos pedidos dão sempre a mesma granja.</summary>
public interface ISimulacao
{
    DateOnly Hoje { get; }
    IReadOnlyList<GalinheiroSimulado> Galinheiros { get; }

    /// <summary>O gabarito: os problemas que existem de verdade. Nunca mostrar para a rede nem para o copiloto.</summary>
    IReadOnlyList<Incidente> Incidentes { get; }

    /// <summary>Simula mais um dia em todos os galinheiros e devolve o que o funcionário lançaria.</summary>
    IReadOnlyList<LancamentoSimulado> AvancarDia();

    /// <summary>Faz um problema começar no próximo dia simulado.</summary>
    Incidente CausarProblema(string galinheiro, Causa causa, double severidade);
}

public sealed record GalinheiroSimulado(string Codigo, string Bloco, Linhagem Linhagem, int AvesAlojadas, DateOnly Nascimento, DateOnly Entrada);

public sealed record LancamentoSimulado(string Galinheiro, DiaDoGalinheiro Dia);

/// <param name="ProblemasPorConta">Se a granja também tem problemas sorteados, além dos pedidos.</param>
public sealed record ConfiguracaoDaSimulacao(int Semente, DateOnly Inicio, int Galinheiros, bool ProblemasPorConta);
