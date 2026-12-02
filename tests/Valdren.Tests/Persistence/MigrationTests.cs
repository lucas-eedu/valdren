using Microsoft.EntityFrameworkCore;
using Npgsql;
using Valdren.Server.Network;
using Valdren.Server.Persistence;

namespace Valdren.Tests.Persistence;

/// <summary>Migrações do EF Core aplicadas num PostgreSQL real (Testcontainers).</summary>
[Collection("Postgres")]
public sealed class MigrationTests
{
    private readonly PostgresFixture _postgres;

    public MigrationTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task TryMigrate_EmptyDatabase_AppliesAllMigrations()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();
        var error = new StringWriter();

        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, error, CancellationToken.None));
        Assert.Equal(string.Empty, error.ToString());

        await using var context = await DatabaseSetup.CreateFactory(connectionString).CreateDbContextAsync();
        var known = context.Database.GetMigrations().ToList();
        var applied = (await context.Database.GetAppliedMigrationsAsync()).ToList();
        var pending = await context.Database.GetPendingMigrationsAsync();

        Assert.Contains(known, id => id.EndsWith("_InitialCreate", StringComparison.Ordinal));
        Assert.Equal(known, applied);
        Assert.Empty(pending);
    }

    [Fact]
    public async Task TryMigrate_AppliedTwice_KeepsHistory()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();

        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, new StringWriter(), CancellationToken.None));
        var firstApplied = await AppliedAsync(connectionString);
        var firstCount = await HistoryCountAsync(connectionString);

        var error = new StringWriter();
        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, error, CancellationToken.None));

        Assert.Equal(string.Empty, error.ToString());
        Assert.Equal(firstApplied, await AppliedAsync(connectionString));
        Assert.Equal(firstCount, await HistoryCountAsync(connectionString));
        Assert.Equal(firstApplied.Count, firstCount);
    }

    private static async Task<List<string>> AppliedAsync(string connectionString)
    {
        await using var context = await DatabaseSetup.CreateFactory(connectionString).CreateDbContextAsync();
        return (await context.Database.GetAppliedMigrationsAsync()).ToList();
    }

    private static async Task<long> HistoryCountAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM \"__EFMigrationsHistory\"";
        return (long)(await command.ExecuteScalarAsync())!;
    }
}

/// <summary>Falha de conexão ao subir, sem container.</summary>
public sealed class DatabaseSetupTests
{
    [Fact]
    public async Task TryMigrate_NoDatabase_FailsWithComposeHintAndWithoutPassword()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(ServerOptions.DefaultDatabaseConnectionString)
        {
            Port = 1,
            Timeout = 3,
        }.ConnectionString;
        var error = new StringWriter();

        Assert.False(await DatabaseSetup.TryMigrateAsync(connectionString, error, CancellationToken.None));

        var message = error.ToString();
        Assert.Contains("docker compose up -d", message);
        Assert.Contains("porta 1", message);
        Assert.Contains("banco valdren", message);
        Assert.DoesNotContain("valdren_dev", message);
    }

    [Fact]
    public void DescribeConnection_OmitsPassword()
    {
        var description = DatabaseSetup.DescribeConnection(ServerOptions.DefaultDatabaseConnectionString);

        Assert.Equal("host 127.0.0.1, porta 5432, banco valdren", description);
    }
}
