using Microsoft.EntityFrameworkCore.Design;
using Valdren.Server.Network;

namespace Valdren.Server.Persistence;

/// <summary>
/// Fábrica usada só pelo <c>dotnet ef</c> (tempo de design) para gerar e listar
/// migrações. Usa a variável <c>VALDREN_DB</c> ou a conexão padrão de
/// <see cref="ServerOptions"/>; não abre conexão ao criar o contexto.
/// </summary>
public sealed class ValdrenDbContextFactory : IDesignTimeDbContextFactory<ValdrenDbContext>
{
    /// <inheritdoc />
    public ValdrenDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(ServerOptions.DatabaseEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = ServerOptions.DefaultDatabaseConnectionString;
        }

        return new ValdrenDbContext(DatabaseSetup.CreateOptions(connectionString));
    }
}
