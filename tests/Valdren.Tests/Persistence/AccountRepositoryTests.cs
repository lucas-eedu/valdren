using Microsoft.EntityFrameworkCore;
using Valdren.Server.Accounts;
using Valdren.Server.Persistence;
using Valdren.Shared.Messages;

namespace Valdren.Tests.Persistence;

/// <summary>Repositório de contas num PostgreSQL real (Testcontainers).</summary>
[Collection("Postgres")]
public sealed class AccountRepositoryTests
{
    private readonly PostgresFixture _postgres;

    public AccountRepositoryTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    private async Task<IDbContextFactory<ValdrenDbContext>> MigratedFactoryAsync()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();
        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, new StringWriter(), CancellationToken.None));
        return DatabaseSetup.CreateFactory(connectionString);
    }

    private static Account NewAccount(string username) => new()
    {
        Username = username,
        NormalizedUsername = username.ToUpperInvariant(),
        PasswordHash = "$argon2id$v=19$m=1024,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA",
        CreatedAt = DateTimeOffset.UtcNow,
    };

    [Fact]
    public async Task Migrations_IncludeAccountsAndModelHasNoPendingChanges()
    {
        var factory = await MigratedFactoryAsync();
        await using var context = await factory.CreateDbContextAsync();

        var migrations = context.Database.GetMigrations().ToList();
        Assert.EndsWith("_InitialCreate", migrations[0]);
        Assert.Contains(migrations, m => m.EndsWith("_AddAccounts", StringComparison.Ordinal));
        Assert.Contains(migrations, m => m.EndsWith("_AddCharacters", StringComparison.Ordinal));
        Assert.Contains(migrations, m => m.EndsWith("_AddCharacterVitals", StringComparison.Ordinal));
        Assert.Contains(migrations, m => m.EndsWith("_AddCharacterItems", StringComparison.Ordinal));
        Assert.Contains(migrations, m => m.EndsWith("_AddCharacterEquipment", StringComparison.Ordinal));
        Assert.Contains(migrations, m => m.EndsWith("_AddCharacterSkills", StringComparison.Ordinal));
        Assert.Contains(migrations, m => m.EndsWith("_AddCharacterQuests", StringComparison.Ordinal));
        Assert.EndsWith("_AddCharacterActionBar", migrations[^1]);
        Assert.EndsWith("_AddCharacterAppearance", migrations[^2]);
        Assert.False(context.Database.HasPendingModelChanges());
        Assert.Equal(0, await context.Accounts.CountAsync());
    }

    [Fact]
    public async Task TryAdd_ThenFind_ReturnsAccountWithGeneratedId()
    {
        var repository = new EfAccountRepository(await MigratedFactoryAsync());
        var account = NewAccount("Aldric");

        Assert.True(await repository.TryAddAsync(account, CancellationToken.None));
        Assert.True(account.Id > 0);

        var found = await repository.FindByNormalizedUsernameAsync("ALDRIC", CancellationToken.None);
        Assert.NotNull(found);
        Assert.Equal(account.Id, found.Id);
        Assert.Equal("Aldric", found.Username);
        Assert.Equal(account.PasswordHash, found.PasswordHash);
        Assert.Null(await repository.FindByNormalizedUsernameAsync("NINGUEM", CancellationToken.None));
    }

    [Fact]
    public async Task TryAdd_SameUsernameInOtherCase_ReturnsFalseByUniqueIndex()
    {
        var repository = new EfAccountRepository(await MigratedFactoryAsync());

        Assert.True(await repository.TryAddAsync(NewAccount("Aldric"), CancellationToken.None));
        Assert.False(await repository.TryAddAsync(NewAccount("aLDRIC"), CancellationToken.None));
        Assert.True(await repository.TryAddAsync(NewAccount("Brann"), CancellationToken.None));
    }

    [Fact]
    public async Task Service_WithRealDatabase_CreatesVerifiesAndRefusesRepeatedUsername()
    {
        var repository = new EfAccountRepository(await MigratedFactoryAsync());
        var service = new AccountService(
            repository, new PasswordHasher(new Argon2Parameters(1024, 1, 1)), new StringWriter());

        Assert.True((await service.CreateAsync("Aldric_1", "senha-boa-1")).Success);
        Assert.Equal(
            AccountOutcome.Failed(AccountOperation.CreateAccount, RejectReason.UsernameTaken),
            await service.CreateAsync("aldric_1", "outra-senha-1"));

        var login = await service.VerifyAsync("ALDRIC_1", "senha-boa-1");
        Assert.True(login.Success);
        Assert.Equal("Aldric_1", login.Username);
        Assert.Equal(
            AccountOutcome.Failed(AccountOperation.Login, RejectReason.InvalidCredentials),
            await service.VerifyAsync("Aldric_1", "senha-errada"));
    }
}
