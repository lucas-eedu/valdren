using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Valdren.Server.Persistence;
using Valdren.Shared;
using Valdren.Shared.Messages;

namespace Valdren.Server.Accounts;

/// <summary>
/// Criação e verificação de contas: regras de usuário e senha, hash Argon2id
/// e banco. Assíncrono e nunca chamado na thread do ciclo.
/// </summary>
/// <remarks>
/// Usuário inexistente também calcula um hash (contra um hash fictício feito
/// uma vez com os parâmetros atuais), para o tempo de resposta não revelar
/// quem existe. Um semáforo limita os hashes simultâneos, porque cada um usa
/// a memória dos parâmetros (64 MiB no padrão). Falha do banco vira
/// <see cref="RejectReason.Unknown"/>, com log sem a senha e sem a string de
/// conexão.
/// </remarks>
public sealed class AccountService
{
    /// <summary>
    /// Hashes simultâneos no máximo. PROVISÓRIO: com 64 MiB cada, o pico fica
    /// perto de 256 MiB (ver <c>docs/tecnico/contas.md</c>).
    /// </summary>
    public const int MaxConcurrentHashes = 4;

    // Texto fixo só para o hash fictício; não é senha de ninguém.
    private const string DummyPassword = "valdren-conta-inexistente";

    private readonly IAccountRepository _repository;
    private readonly PasswordHasher _hasher;
    private readonly TextWriter _log;
    private readonly SemaphoreSlim _hashSlots;
    private readonly string _dummyHash;
    private long _hashesComputed;

    /// <summary>Cria o serviço.</summary>
    /// <param name="repository">Repositório das contas.</param>
    /// <param name="hasher">Hash das senhas.</param>
    /// <param name="log">Onde registrar falhas do banco.</param>
    /// <param name="maxConcurrentHashes">Limite de hashes simultâneos; padrão <see cref="MaxConcurrentHashes"/>.</param>
    public AccountService(
        IAccountRepository repository,
        PasswordHasher hasher,
        TextWriter log,
        int maxConcurrentHashes = MaxConcurrentHashes)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(hasher);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxConcurrentHashes, 1);

        _repository = repository;
        _hasher = hasher;
        _log = log;
        _hashSlots = new SemaphoreSlim(maxConcurrentHashes, maxConcurrentHashes);
        _dummyHash = hasher.Hash(DummyPassword);
    }

    /// <summary>
    /// Hashes calculados para pedidos (criar ou verificar), sem contar o hash
    /// fictício feito ao criar o serviço.
    /// </summary>
    public long HashesComputed => Interlocked.Read(ref _hashesComputed);

    /// <summary>
    /// Cria a conta. Usuário já existente (sem diferença de caixa) dá
    /// <see cref="RejectReason.UsernameTaken"/>; formato fora das regras dá
    /// <see cref="RejectReason.InvalidCredentials"/>.
    /// </summary>
    public async Task<AccountOutcome> CreateAsync(string? username, string? password, CancellationToken cancellationToken = default)
    {
        const AccountOperation operation = AccountOperation.CreateAccount;

        if (!AccountRules.IsValidUsername(username) || !AccountRules.IsValidPassword(password))
        {
            return AccountOutcome.Failed(operation, RejectReason.InvalidCredentials);
        }

        var normalized = AccountRules.NormalizeUsername(username!);
        try
        {
            if (await _repository.FindByNormalizedUsernameAsync(normalized, cancellationToken) is not null)
            {
                return AccountOutcome.Failed(operation, RejectReason.UsernameTaken);
            }

            var hash = await HashAsync(password!, cancellationToken);
            var account = new Account
            {
                Username = username!,
                NormalizedUsername = normalized,
                PasswordHash = hash,
                CreatedAt = DateTimeOffset.UtcNow,
            };

            return await _repository.TryAddAsync(account, cancellationToken)
                ? AccountOutcome.Created()
                : AccountOutcome.Failed(operation, RejectReason.UsernameTaken);
        }
        catch (Exception ex) when (IsDatabaseFailure(ex))
        {
            await LogFailureAsync("criar conta", ex);
            return AccountOutcome.Failed(operation, RejectReason.Unknown);
        }
    }

    /// <summary>
    /// Confere usuário e senha. Formato fora das regras, usuário inexistente e
    /// senha errada dão o mesmo <see cref="RejectReason.InvalidCredentials"/>.
    /// </summary>
    public async Task<AccountOutcome> VerifyAsync(string? username, string? password, CancellationToken cancellationToken = default)
    {
        const AccountOperation operation = AccountOperation.Login;

        if (!AccountRules.IsValidUsername(username) || !AccountRules.IsValidPassword(password))
        {
            return AccountOutcome.Failed(operation, RejectReason.InvalidCredentials);
        }

        try
        {
            var account = await _repository.FindByNormalizedUsernameAsync(
                AccountRules.NormalizeUsername(username!), cancellationToken);

            // Sem conta, confere contra o hash fictício: o custo é o mesmo.
            var verified = await VerifyHashAsync(password!, account?.PasswordHash ?? _dummyHash, cancellationToken);

            return account is not null && verified
                ? AccountOutcome.LoggedIn(account.Id, account.Username)
                : AccountOutcome.Failed(operation, RejectReason.InvalidCredentials);
        }
        catch (Exception ex) when (IsDatabaseFailure(ex))
        {
            await LogFailureAsync("verificar conta", ex);
            return AccountOutcome.Failed(operation, RejectReason.Unknown);
        }
    }

    private async Task<string> HashAsync(string password, CancellationToken cancellationToken)
    {
        await _hashSlots.WaitAsync(cancellationToken);
        try
        {
            Interlocked.Increment(ref _hashesComputed);
            return _hasher.Hash(password);
        }
        finally
        {
            _hashSlots.Release();
        }
    }

    private async Task<bool> VerifyHashAsync(string password, string stored, CancellationToken cancellationToken)
    {
        await _hashSlots.WaitAsync(cancellationToken);
        try
        {
            Interlocked.Increment(ref _hashesComputed);
            return _hasher.Verify(password, stored);
        }
        finally
        {
            _hashSlots.Release();
        }
    }

    private static bool IsDatabaseFailure(Exception ex) =>
        ex is DbException or DbUpdateException or InvalidOperationException or TimeoutException;

    private Task LogFailureAsync(string action, Exception ex) =>
        // Tipo e mensagem do erro: as do Npgsql e do EF Core não trazem a senha
        // da conexão, e a senha da conta nunca entra aqui.
        _log.WriteLineAsync($"Falha no banco ao {action}: {ex.GetType().Name}: {ex.Message}");
}
