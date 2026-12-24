using Granja.Dominio;

namespace Granja.Api.Models;

// O que a API devolve e só ela usa. As vistas da granja ficam em Granja.Dominio/Vistas.cs.

public sealed record EuVista(string Nome, string Papel);

public sealed record ProblemaVista(string Galinheiro, Causa Causa, double Severidade, DateOnly Inicio);

public sealed record SimulacaoVista(DateOnly Hoje, int Semente, DateOnly Inicio, int DiasRestantes, IReadOnlyList<ProblemaVista> Problemas);

public sealed record SaudeVista(string Banco, string Modelo);
