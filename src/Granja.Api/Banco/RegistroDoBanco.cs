using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Granja.Api.Banco;

public static class RegistroDoBanco
{
    /// <summary>
    /// SQLite sem configurar nada. Para MySQL ou MariaDB: <c>Banco:Provedor=MySql</c> e <c>ConnectionStrings:Banco</c>.
    /// </summary>
    public static IServiceCollection AddBanco(this IServiceCollection servicos, IConfiguration configuracao)
    {
        var provedor = configuracao["Banco:Provedor"] ?? "Sqlite";
        if (provedor.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var arquivo = ArquivoDoSqlite(configuracao["Banco:Arquivo"]);
            var conexao = new SqliteConnectionStringBuilder { DataSource = arquivo }.ToString();
            return servicos.AddDbContext<GranjaContexto, GranjaContextoSqlite>(o => SemAlarmeFalso(o.UseSqlite(conexao)));
        }
        if (provedor.Equals("MySql", StringComparison.OrdinalIgnoreCase))
        {
            var conexao = configuracao.GetConnectionString("Banco");
            if (string.IsNullOrWhiteSpace(conexao))
                throw new InvalidOperationException("Com Banco:Provedor=MySql, preencha também ConnectionStrings:Banco.");
            var versao = ServerVersion.AutoDetect(conexao); // MySQL e MariaDB falam SQL um pouco diferente
            return servicos.AddDbContext<GranjaContexto, GranjaContextoMySql>(o => SemAlarmeFalso(o.UseMySql(conexao, versao)));
        }
        throw new InvalidOperationException($"Banco:Provedor \"{provedor}\" não existe. Use Sqlite ou MySql.");
    }

    /// <summary>
    /// Quem troca de tela no meio de um pedido cancela a conexão, e o EF escreve isso no log como falha. Uma falha de
    /// verdade continua aparecendo: a exceção chega ao <c>TratadorDeErros</c>, que a registra com a rota.
    /// </summary>
    private static void SemAlarmeFalso(DbContextOptionsBuilder o) =>
        o.ConfigureWarnings(w => w.Log((RelationalEventId.ConnectionError, LogLevel.Debug)));

    /// <summary>Sem configuração, o arquivo vai para a pasta de dados do usuário, fora da pasta do código.</summary>
    private static string ArquivoDoSqlite(string? configurado)
    {
        var arquivo = string.IsNullOrWhiteSpace(configurado)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GranjaIA", "granja.db")
            : configurado;
        arquivo = Path.GetFullPath(arquivo);
        Directory.CreateDirectory(Path.GetDirectoryName(arquivo)!);
        return arquivo;
    }
}

// Só o comando "dotnet ef migrations add" usa estas duas. Assim dá para criar uma migration sem ter o banco ligado.

public sealed class FabricaSqlite : IDesignTimeDbContextFactory<GranjaContextoSqlite>
{
    public GranjaContextoSqlite CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<GranjaContextoSqlite>().UseSqlite("Data Source=:memory:").Options);
}

public sealed class FabricaMySql : IDesignTimeDbContextFactory<GranjaContextoMySql>
{
    public GranjaContextoMySql CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<GranjaContextoMySql>()
            .UseMySql("Server=localhost", new MariaDbServerVersion("10.6")).Options);
}
