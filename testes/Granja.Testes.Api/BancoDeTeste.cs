using System.Reflection;
using Microsoft.Data.Sqlite;
using MySqlConnector;
using Xunit.Sdk;

namespace Granja.Testes.Api;

/// <summary>Repete o teste em cada banco. O MySQL só entra quando a variável TESTE_MYSQL diz onde ele está.</summary>
public sealed class EmCadaBancoAttribute : DataAttribute
{
    public override IEnumerable<object[]> GetData(MethodInfo metodo)
    {
        yield return ["sqlite"];
        if (BancoDeTeste.MySql is not null) yield return ["mysql"];
    }
}

/// <summary>Um banco vazio só deste teste, apagado no fim. Dois servidores podem usar o mesmo.</summary>
public sealed class BancoDeTeste(string tipo) : IDisposable
{
    public static string? MySql { get; } = Environment.GetEnvironmentVariable("TESTE_MYSQL") is { Length: > 0 } s ? s : null;

    private readonly string _nome = $"granja_teste_{Guid.NewGuid():N}";

    private string Arquivo => Path.Combine(Path.GetTempPath(), $"{_nome}.db");

    public Dictionary<string, string> Configuracao => tipo == "mysql"
        ? new()
        {
            ["Banco:Provedor"] = "MySql",
            ["ConnectionStrings:Banco"] = new MySqlConnectionStringBuilder(MySql!) { Database = _nome }.ConnectionString,
        }
        : new() { ["Banco:Provedor"] = "Sqlite", ["Banco:Arquivo"] = Arquivo };

    public void Dispose()
    {
        if (tipo == "mysql")
        {
            using var conexao = new MySqlConnection(MySql);
            conexao.Open();
            using var comando = new MySqlCommand($"DROP DATABASE IF EXISTS `{_nome}`", conexao);
            comando.ExecuteNonQuery();
            return;
        }
        SqliteConnection.ClearAllPools(); // senão o Windows não deixa apagar o arquivo
        foreach (var fim in new[] { "", "-wal", "-shm" }) File.Delete(Arquivo + fim);
    }
}
