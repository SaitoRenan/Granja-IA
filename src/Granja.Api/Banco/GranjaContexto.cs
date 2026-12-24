using Granja.Api.Models;
using Granja.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Granja.Api.Banco;

/// <summary>
/// O banco visto pelo C#. O Entity Framework transforma as consultas em LINQ em SQL.
/// Os serviços usam esta classe; qual banco está por baixo é escolhido na configuração.
/// </summary>
public abstract class GranjaContexto(DbContextOptions opcoes) : DbContext(opcoes)
{
    public DbSet<Galinheiro> Galinheiros => Set<Galinheiro>();
    public DbSet<Lancamento> Lancamentos => Set<Lancamento>();
    public DbSet<Alerta> Alertas => Set<Alerta>();
    public DbSet<Chamado> Chamados => Set<Chamado>();
    public DbSet<ProblemaCausado> ProblemasCausados => Set<ProblemaCausado>();
    public DbSet<EstadoDaSimulacao> Simulacao => Set<EstadoDaSimulacao>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        // Causa e linhagem vão como texto: dá para entender a tabela sem abrir o código.
        c.Properties<Causa>().HaveConversion<string>().HaveMaxLength(10);
        c.Properties<Linhagem>().HaveConversion<string>().HaveMaxLength(10);
        c.Properties<DateTime>().HaveConversion<EmUtc>();
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<Galinheiro>().HasKey(g => g.Codigo);

        m.Entity<Lancamento>(t =>
        {
            // Um galinheiro só tem um lançamento por dia. É a chave que impede um dia de entrar duas vezes.
            t.HasKey(l => new { l.Galinheiro, l.Dia });
            t.HasIndex(l => l.Dia);
            t.HasOne<Galinheiro>().WithMany().HasForeignKey(l => l.Galinheiro).OnDelete(DeleteBehavior.Restrict);
        });

        m.Entity<Alerta>(t =>
        {
            // Só um alerta aberto por galinheiro, garantido pelo banco. A coluna "Aberto" é calculada por ele:
            // tem o código do galinheiro enquanto o alerta está aberto e fica nula depois. O índice único não
            // deixa repetir código, mas aceita quantos nulos existirem.
            t.Property<string?>("Aberto").HasMaxLength(10)
                .HasComputedColumnSql("CASE WHEN FechadoEm IS NULL THEN Galinheiro END", stored: true);
            t.HasIndex("Aberto").IsUnique();
            t.HasOne<Galinheiro>().WithMany().HasForeignKey(a => a.Galinheiro).OnDelete(DeleteBehavior.Restrict);
            t.ToTable(x => x.HasCheckConstraint("CK_Alertas_Risco", "Risco BETWEEN 0 AND 1"));
        });

        m.Entity<Chamado>(t =>
        {
            t.HasOne<Galinheiro>().WithMany().HasForeignKey(c => c.Galinheiro).OnDelete(DeleteBehavior.Restrict);
            t.ToTable(x => x.HasCheckConstraint("CK_Chamados_Urgencia", "Urgencia BETWEEN 1 AND 3"));
        });

        m.Entity<ProblemaCausado>(t =>
        {
            t.HasOne<Galinheiro>().WithMany().HasForeignKey(p => p.Galinheiro).OnDelete(DeleteBehavior.Restrict);
            t.ToTable(x => x.HasCheckConstraint("CK_ProblemasCausados_Severidade", "Severidade BETWEEN 0 AND 1"));
        });

        m.Entity<EstadoDaSimulacao>(t =>
        {
            t.Property(e => e.Id).ValueGeneratedNever();
            t.ToTable("Simulacao", x => x.HasCheckConstraint("CK_Simulacao_UmaLinha", "Id = 1"));
        });

        m.Entity<Usuario>().HasIndex(u => u.Nome).IsUnique();
    }

    /// <summary>O banco não guarda o fuso. Sem isto a hora voltaria sem o "Z" e o navegador mostraria errado.</summary>
    private sealed class EmUtc() : ValueConverter<DateTime, DateTime>(
        d => d.ToUniversalTime(), d => DateTime.SpecifyKind(d, DateTimeKind.Utc));
}

// Um contexto por banco, porque cada um tem as suas migrations: os tipos das colunas são diferentes.

public sealed class GranjaContextoSqlite(DbContextOptions<GranjaContextoSqlite> opcoes) : GranjaContexto(opcoes);

public sealed class GranjaContextoMySql(DbContextOptions<GranjaContextoMySql> opcoes) : GranjaContexto(opcoes);
