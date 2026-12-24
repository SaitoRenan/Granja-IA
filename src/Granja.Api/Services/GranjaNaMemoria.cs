using Granja.Dominio;

namespace Granja.Api.Services;

/// <summary>
/// A granja simulada, viva na memória do servidor. Existe uma só para todo mundo, e uma pessoa mexe por vez.
/// O banco manda: se a versão daqui não é a de lá, a granja é refeita a partir do banco.
/// </summary>
public sealed class GranjaNaMemoria : IDisposable
{
    private readonly SemaphoreSlim _vez = new(1, 1);

    public ISimulacao? Simulacao { get; private set; }
    public Guid Versao { get; private set; }

    /// <summary>Espera a vez. Quem recebe precisa descartar (<c>using</c>) para o próximo entrar.</summary>
    public async Task<IDisposable> EsperarVezAsync(CancellationToken ct)
    {
        await _vez.WaitAsync(ct);
        return new Vez(_vez);
    }

    public void Guardar(ISimulacao simulacao, Guid versao) => (Simulacao, Versao) = (simulacao, versao);

    public void Esquecer() => Simulacao = null;

    public void Dispose() => _vez.Dispose();

    private sealed class Vez(SemaphoreSlim fila) : IDisposable
    {
        public void Dispose() => fila.Release();
    }
}
