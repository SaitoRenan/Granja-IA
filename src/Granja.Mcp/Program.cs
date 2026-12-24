using Granja.Copiloto.Ferramentas;
using Granja.Dominio;
using Granja.Mcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// Servidor MCP da Granja IA. O Claude Desktop liga este programa e conversa com ele pela entrada e saída padrão.
var builder = Host.CreateApplicationBuilder(args);

// A saída padrão é do protocolo: uma linha de log ali quebraria a conversa. Todo log vai para a saída de erro.
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

var endereco = Environment.GetEnvironmentVariable("GRANJA_URL");
if (string.IsNullOrWhiteSpace(endereco)) endereco = "http://localhost:5090";

builder.Services.AddSingleton(new HttpClient { BaseAddress = new Uri(endereco), Timeout = TimeSpan.FromSeconds(20) });
builder.Services.AddSingleton<IConsultaGranja, GranjaPorHttp>();
builder.Services.AddSingleton<CaixaDeFerramentas>();
builder.Services.AddMcpServer()
    .WithStdioServerTransport()
    .WithTools(Catalogo.Leitura.Select(f => new FerramentaMcp(f)));

await builder.Build().RunAsync();
