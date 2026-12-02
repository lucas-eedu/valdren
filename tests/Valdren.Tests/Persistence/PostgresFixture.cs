using Npgsql;
using Testcontainers.PostgreSql;

namespace Valdren.Tests.Persistence;

/// <summary>
/// Sobe um PostgreSQL real (<c>postgres:17-alpine</c>) num container, uma vez
/// por coleção de testes. Exige Docker. Cada teste que precisa de banco vazio
/// cria um banco próprio no mesmo container com <see cref="CreateDatabaseAsync"/>.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    // Mesmos usuário e senha do docker-compose.yml; valdren_dev é senha só de
    // desenvolvimento, e o container dos testes é descartado ao final.
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("valdren")
        .WithUsername("valdren")
        .WithPassword("valdren_dev")
        .Build();

    /// <summary>Conexão administrativa com o banco inicial do container.</summary>
    public string AdminConnectionString => _container.GetConnectionString();

    /// <inheritdoc />
    public Task InitializeAsync() => _container.StartAsync();

    /// <inheritdoc />
    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>
    /// Cria um banco vazio com nome único e devolve a string de conexão para ele.
    /// </summary>
    public async Task<string> CreateDatabaseAsync()
    {
        var name = "teste_" + Guid.NewGuid().ToString("N");

        await using (var connection = new NpgsqlConnection(AdminConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            // O nome vem de um Guid (só letras, dígitos e _), sem entrada externa.
            command.CommandText = $"CREATE DATABASE \"{name}\"";
            await command.ExecuteNonQueryAsync();
        }

        return new NpgsqlConnectionStringBuilder(AdminConnectionString) { Database = name }.ConnectionString;
    }
}

/// <summary>Coleção dos testes que usam o PostgreSQL do container.</summary>
[CollectionDefinition("Postgres")]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
}
