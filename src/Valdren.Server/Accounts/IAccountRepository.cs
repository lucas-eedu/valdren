using Valdren.Server.Persistence;

namespace Valdren.Server.Accounts;

/// <summary>
/// Acesso às contas guardadas. Nunca chamado na thread do ciclo.
/// </summary>
public interface IAccountRepository
{
    /// <summary>Busca a conta pelo usuário normalizado (maiúsculas).</summary>
    /// <returns>A conta, ou <c>null</c> se não existe.</returns>
    Task<Account?> FindByNormalizedUsernameAsync(string normalizedUsername, CancellationToken cancellationToken);

    /// <summary>
    /// Grava a conta nova e preenche o <see cref="Account.Id"/>.
    /// </summary>
    /// <returns><c>false</c> se o usuário normalizado já existe.</returns>
    Task<bool> TryAddAsync(Account account, CancellationToken cancellationToken);
}
