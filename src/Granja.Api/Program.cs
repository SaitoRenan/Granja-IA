using System.Text.Json;
using Granja.Api.Banco;
using Granja.Api.Models;
using Granja.Api.Services;
using Granja.Api.Web;
using Granja.Copiloto;
using Granja.Dominio;
using Granja.Inteligencia;
using Granja.Simulador;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var configuracao = builder.Configuration;
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 1024 * 1024);

// ---------- Banco e granja ----------
// O ASP.NET cria cada peça e entrega para quem pede no construtor (injeção de dependência).
// "Scoped" é uma por requisição; "Singleton" é uma só enquanto o servidor estiver ligado.
builder.Services.AddBanco(configuracao);
builder.Services.Configure<OpcoesDaSimulacao>(configuracao.GetSection("Simulacao"));
builder.Services.AddSingleton<GranjaNaMemoria>();
builder.Services.AddSingleton<Func<ConfiguracaoDaSimulacao, ISimulacao>>(GranjaSimulada.Criar);
builder.Services.AddScoped<ServicoDeSimulacao>();
builder.Services.AddScoped<IConsultaGranja, ServicoDeConsulta>();
builder.Services.AddScoped<ServicoDeAcoes>();
builder.Services.AddScoped<ServicoDeUsuarios>();

// ---------- Inteligência ----------
var pastaDosModelos = configuracao["Modelos:Pasta"] ?? Path.Combine(AppContext.BaseDirectory, "modelos");
builder.Services.AddSingleton<IInteligencia>(_ => InteligenciaOnnx.Carregar(pastaDosModelos));
builder.Services.AddCopiloto(configuracao);

// ---------- Web ----------
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        Json.Configurar(o.JsonSerializerOptions);
        o.AllowInputFormatterExceptionMessages = false; // a mensagem do leitor de JSON é em inglês e mostra nomes internos
    })
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = Erros.EntradaInvalida)
    .AddMvcOptions(o =>
    {
        // O que é obrigatório já está escrito em Models/Pedidos.cs, com a mensagem em português.
        o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
        o.ModelBindingMessageProvider.SetValueIsInvalidAccessor(_ => "Valor inválido.");
        o.ModelBindingMessageProvider.SetNonPropertyAttemptedValueIsInvalidAccessor(_ => "Valor inválido.");
        o.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor((_, _) => "Valor inválido.");
        o.ModelBindingMessageProvider.SetMissingRequestBodyRequiredValueAccessor(() => "Envie os dados em JSON.");
    });
builder.Services.ConfigureHttpJsonOptions(o => Json.Configurar(o.SerializerOptions));
builder.Services.AddSignalR().AddJsonProtocol(o => Json.Configurar(o.PayloadSerializerOptions));
builder.Services.AddOpenApi(o => o.AddDocumentTransformer((documento, _, _) =>
{
    documento.Info.Title = "Granja IA";
    documento.Info.Description = "Uma granja de ovos simulada, com uma rede neural que avisa quando um galinheiro sai do normal.";
    return Task.CompletedTask;
}));
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = c => c.ProblemDetails.Title = Erros.Titulo(c.ProblemDetails.Status ?? 500));
builder.Services.AddExceptionHandler<TratadorDeErros>();
builder.Services.AddLimites(configuracao);

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "granja-ia";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict; // outro site não consegue usar o seu login
    o.ExpireTimeSpan = TimeSpan.FromDays(7);
    // A API responde 401 e 403. Mandar para uma página de login é coisa de site antigo.
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
});
builder.Services.AddAuthorization();

var app = builder.Build();

// ---------- O caminho de cada pedido ----------
// Cada linha é uma etapa, nesta ordem.
app.UseCabecalhosDeSeguranca();
app.UseExceptionHandler();
app.UseStatusCodePages(); // 401, 404 e 429 sem corpo ganham o ProblemDetails
app.UseSomenteDesteSite();
app.UseDefaultFiles(); // "/" abre o wwwroot/index.html
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-cache" });
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<TempoReal>("/tempo-real");
app.MapOpenApi();
app.MapScalarApiReference("/docs", o => o.WithTitle("Granja IA")
    .DisableDefaultFonts().DisableTelemetry().DisableAgent().DisableMcp().HideDeveloperTools()); // nada que chame outro site

app.MapGet("/api/modelo", (IInteligencia ia) => Results.Text(ia.Modelo.MetricasJson, "application/json"))
    .WithTags("Granja").WithSummary("As medidas da rede: o conteúdo de modelo.json.");

app.MapGet("/saude", async (GranjaContexto banco, IInteligencia ia, CancellationToken ct) =>
{
    var bancoResponde = await banco.Database.CanConnectAsync(ct);
    var saude = new SaudeVista(bancoResponde ? "ok" : "fora do ar", ia.Modelo.Versao);
    return Results.Json(saude, statusCode: bancoResponde ? 200 : 503);
}).WithTags("Granja").WithSummary("Se o banco e o modelo respondem.");

// ---------- Ao ligar ----------
// Se o banco ou o modelo falharem aqui, o servidor nem abre, e o motivo aparece no log.
await using (var escopo = app.Services.CreateAsyncScope())
{
    await escopo.ServiceProvider.GetRequiredService<GranjaContexto>().Database.MigrateAsync();
    await escopo.ServiceProvider.GetRequiredService<ServicoDeUsuarios>().GarantirDonoAsync();
    await escopo.ServiceProvider.GetRequiredService<ServicoDeSimulacao>().LigarAsync();
}
app.Run();

public partial class Program; // deixa os testes ligarem o servidor inteiro
