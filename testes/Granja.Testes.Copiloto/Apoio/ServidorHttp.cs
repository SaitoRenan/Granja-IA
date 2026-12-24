using System.Net;
using System.Net.Sockets;

namespace Granja.Testes.Copiloto.Apoio;

/// <summary>Um servidor HTTP de verdade em uma porta livre deste computador. Só existe durante o teste.</summary>
internal abstract class ServidorHttp : IAsyncDisposable
{
    private readonly HttpListener ouvinte = new();
    private readonly Task atendimento;
    private volatile bool fechando;

    protected ServidorHttp()
    {
        Endereco = $"http://localhost:{PortaLivre()}";
        ouvinte.Prefixes.Add(Endereco + "/");
        ouvinte.Start();
        atendimento = AtenderTodosAsync();
    }

    public string Endereco { get; }

    protected abstract Task ResponderAsync(HttpListenerContext contexto);

    public static int PortaLivre()
    {
        using var sonda = new TcpListener(IPAddress.Loopback, 0);
        sonda.Start();
        return ((IPEndPoint)sonda.LocalEndpoint).Port;
    }

    public async ValueTask DisposeAsync()
    {
        fechando = true; // antes do Close: ele cancela a espera antes de se declarar fechado
        ouvinte.Close();
        await atendimento;
        GC.SuppressFinalize(this);
    }

    private async Task AtenderTodosAsync()
    {
        while (true)
        {
            HttpListenerContext contexto;
            try { contexto = await ouvinte.GetContextAsync(); }
            catch (Exception) when (fechando) { return; }
            _ = Task.Run(() => ResponderAsync(contexto));
        }
    }
}
