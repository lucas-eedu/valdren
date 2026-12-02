using Microsoft.EntityFrameworkCore;
using Npgsql;
using Valdren.Server.Persistence;

namespace Valdren.Server.Accounts;

/// <summary>
/// Repositório de contas com EF Core: cada operação abre um
/// <see cref="ValdrenDbContext"/> curto pela fábrica e o descarta ao terminar.
/// </summary>
public sealed class EfAccountRepository : IAccountRepository
{
    private readonly IDbContextFactory<ValdrenDbContext> _factory;

    /// <summary>Cria o repositório com a fábrica de <see cref="DatabaseSetup.CreateFactory"/>.</summary>
    public EfAccountRepository(IDbContextFactory<ValdrenDbContext> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
    }

    /// <inheritdoc />
    public async Task<Account?> FindByNormalizedUsernameAsync(string normalizedUsername, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(normalizedUsername);

        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        return await context.Accounts
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.NormalizedUsername == normalizedUsername, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> TryAddAsync(Account account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);

        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        context.Accounts.Add(account);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Duas criações do mesmo usuário ao mesmo tempo: o índice único decide.
            return false;
        }
    }
}
