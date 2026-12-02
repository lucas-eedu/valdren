using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql;

namespace Valdren.Server.Persistence;

/// <summary>
/// Monta o acesso ao banco (EF Core com Npgsql) e aplica as migrações ao subir.
/// </summary>
/// <remarks>
/// Regras de uso do banco (decisão 7): nunca é chamado na thread do ciclo
/// (<c>FixedTickLoop</c>/<c>GameStep</c>); cada operação pede um
/// <see cref="ValdrenDbContext"/> curto à fábrica de <see cref="CreateFactory"/>
/// e o descarta ao terminar. As mensagens nunca trazem a string de conexão
/// inteira, porque ela contém a senha.
/// </remarks>
public static class DatabaseSetup
{
    /// <summary>Instrução mostrada quando o banco não responde.</summary>
    public const string StartDatabaseHint =
        "Suba o banco local com \"docker compose up -d\" na raiz do repositório, " +
        "ou informe outra conexão com --db ou com a variável VALDREN_DB.";

    /// <summary>Monta as opções do contexto com o provedor Npgsql.</summary>
    public static DbContextOptions<ValdrenDbContext> CreateOptions(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        return new DbContextOptionsBuilder<ValdrenDbContext>()
            .UseNpgsql(connectionString)
            .Options;
    }

    /// <summary>
    /// Cria a fábrica de contextos curtos (com pool), sem injeção de dependência.
    /// </summary>
    public static IDbContextFactory<ValdrenDbContext> CreateFactory(string connectionString) =>
        new PooledDbContextFactory<ValdrenDbContext>(CreateOptions(connectionString));

    /// <summary>
    /// Descreve a conexão sem a senha: host, porta e banco.
    /// </summary>
    public static string DescribeConnection(string connectionString)
    {
        try
        {
            var builder = new NpgsqlConnectionStringBuilder(connectionString);
            return $"host {builder.Host ?? "(sem host)"}, porta {builder.Port}, banco {builder.Database ?? "(sem banco)"}";
        }
        catch (ArgumentException)
        {
            return "conexão em formato inválido";
        }
    }

    /// <summary>
    /// Testa a conexão e aplica as migrações pendentes. Em falha, escreve em
    /// <paramref name="error"/> uma mensagem em português, sem a senha.
    /// </summary>
    /// <param name="connectionString">String de conexão do PostgreSQL.</param>
    /// <param name="error">Onde escrever a mensagem de falha.</param>
    /// <param name="cancellationToken">Cancela a espera pelo banco.</param>
    /// <returns><c>true</c> se o banco respondeu e as migrações foram aplicadas.</returns>
    public static async Task<bool> TryMigrateAsync(
        string connectionString,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(error);

        var target = DescribeConnection(connectionString);

        DbContextOptions<ValdrenDbContext> options;
        try
        {
            options = CreateOptions(connectionString);
        }
        catch (ArgumentException)
        {
            await error.WriteLineAsync($"Conexão do banco inválida ({target}).");
            return false;
        }

        try
        {
            await using var context = new ValdrenDbContext(options);

            if (!await context.Database.CanConnectAsync(cancellationToken))
            {
                await error.WriteLineAsync($"Não foi possível conectar ao banco ({target}). {StartDatabaseHint}");
                return false;
            }

            await context.Database.MigrateAsync(cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException or ArgumentException)
        {
            // Tipo e mensagem do erro: as do Npgsql e do EF Core não trazem a senha.
            await error.WriteLineAsync(
                $"Falha ao aplicar as migrações do banco ({target}): {ex.GetType().Name}: {ex.Message} {StartDatabaseHint}");
            return false;
        }
    }
}
