using Valdren.Server.Accounts;
using Valdren.Server.Persistence;

namespace Valdren.Tests;

/// <summary>
/// Repositório de contas em memória, para os testes sem banco. A unicidade é
/// pelo <see cref="Account.NormalizedUsername"/>, como o índice único do banco.
/// </summary>
public sealed class FakeAccountRepository : IAccountRepository
{
    private readonly Dictionary<string, Account> _byNormalized = new(StringComparer.Ordinal);
    private readonly object _lock = new();
    private long _nextId = 1;

    /// <summary>Se definido, toda operação lança esta exceção (falha do banco).</summary>
    public Exception? FailWith { get; set; }

    /// <summary>Se verdadeiro, a busca não acha nada (simula a corrida de duas criações).</summary>
    public bool HideOnFind { get; set; }

    /// <summary>Chamadas a qualquer operação.</summary>
    public int Calls { get; private set; }

    /// <summary>Contas gravadas.</summary>
    public IReadOnlyCollection<Account> Accounts
    {
        get
        {
            lock (_lock)
            {
                return _byNormalized.Values.ToList();
            }
        }
    }

    public Task<Account?> FindByNormalizedUsernameAsync(string normalizedUsername, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            Calls++;
            if (FailWith is not null)
            {
                throw FailWith;
            }

            if (HideOnFind)
            {
                return Task.FromResult<Account?>(null);
            }

            return Task.FromResult(_byNormalized.GetValueOrDefault(normalizedUsername));
        }
    }

    public Task<bool> TryAddAsync(Account account, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            Calls++;
            if (FailWith is not null)
            {
                throw FailWith;
            }

            if (!_byNormalized.TryAdd(account.NormalizedUsername, account))
            {
                return Task.FromResult(false);
            }

            account.Id = _nextId++;
            return Task.FromResult(true);
        }
    }
}
