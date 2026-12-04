using Microsoft.EntityFrameworkCore;
using Valdren.Server.Accounts;
using Valdren.Server.Characters;
using Valdren.Server.Persistence;
using Valdren.Shared.Items;

namespace Valdren.Tests.Persistence;

/// <summary>
/// Inventário num PostgreSQL real (Testcontainers): a cópia grava o
/// personagem e o inventário inteiro numa única transação, e erro no meio
/// não deixa nada gravado pela metade.
/// </summary>
[Collection("Postgres")]
public sealed class InventoryPersistenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 16, 0, 0, TimeSpan.Zero);

    private readonly PostgresFixture _postgres;

    public InventoryPersistenceTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    private async Task<IDbContextFactory<ValdrenDbContext>> MigratedFactoryAsync()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();
        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, new StringWriter(), CancellationToken.None));
        return DatabaseSetup.CreateFactory(connectionString);
    }

    /// <summary>Cria uma conta e um DK nível 1 na Vila de Tharn; devolve o id do personagem.</summary>
    private static async Task<long> AddCharacterAsync(IDbContextFactory<ValdrenDbContext> factory)
    {
        var account = new Account
        {
            Username = "conta_ana",
            NormalizedUsername = "CONTA_ANA",
            PasswordHash = "$argon2id$v=19$m=1024,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA",
            CreatedAt = Now,
        };
        Assert.True(await new EfAccountRepository(factory).TryAddAsync(account, CancellationToken.None));

        var character = new Character
        {
            AccountId = account.Id,
            Name = "Aldric",
            NormalizedName = "ALDRIC",
            ClassId = "dk",
            Level = 1,
            ZoneId = "vila-de-tharn",
            X = 1,
            Y = 1,
            CurrentHp = 120,
            CurrentMp = 30,
            CreatedAt = Now,
            LastSeenAt = Now,
        };
        Assert.True(await new EfCharacterRepository(factory).TryAddAsync(character, [], [], [], CancellationToken.None));
        return character.Id;
    }

    private static CharacterSnapshot Snapshot(long id, int level, int x, params InventoryEntry[] inventory) =>
        new(id, "vila-de-tharn", x, 2, level, 0, 100, 20, Now, inventory, []);

    private static async Task<int> CountItemsAsync(IDbContextFactory<ValdrenDbContext> factory)
    {
        await using var context = await factory.CreateDbContextAsync();
        return await context.CharacterItems.CountAsync();
    }

    [Fact]
    public async Task SaveAndLoad_RoundTripsAndReplacesTheWholeInventory()
    {
        var factory = await MigratedFactoryAsync();
        var id = await AddCharacterAsync(factory);
        var repository = new EfCharacterRepository(factory);

        InventoryEntry[] full =
        [
            new(0, "espada-de-desbravador", 1),
            new(3, "pedra-com-marca", 17),
            new(29, "escudo-de-tabuas", 1),
        ];
        Assert.True(await repository.SaveSnapshotAsync(Snapshot(id, 1, 5, full), CancellationToken.None));
        Assert.Equal(full, await repository.LoadInventoryAsync(id, CancellationToken.None));

        // Inventário menor: as linhas que saíram da cópia somem.
        InventoryEntry[] smaller = [new(3, "pedra-com-marca", 4)];
        Assert.True(await repository.SaveSnapshotAsync(Snapshot(id, 1, 6, smaller), CancellationToken.None));
        Assert.Equal(smaller, await repository.LoadInventoryAsync(id, CancellationToken.None));
        Assert.Equal(1, await CountItemsAsync(factory));

        Assert.True(await repository.SaveSnapshotAsync(Snapshot(id, 1, 6), CancellationToken.None));
        Assert.Empty(await repository.LoadInventoryAsync(id, CancellationToken.None));
    }

    [Fact]
    public async Task ErrorInTheMiddle_LeavesNothingHalfSaved()
    {
        var factory = await MigratedFactoryAsync();
        var id = await AddCharacterAsync(factory);
        var repository = new EfCharacterRepository(factory);

        InventoryEntry[] good = [new(0, "espada-de-desbravador", 1), new(1, "pedra-com-marca", 5)];
        Assert.True(await repository.SaveSnapshotAsync(Snapshot(id, 2, 7, good), CancellationToken.None));

        // Nível, tile e inventário novos, mas duas entradas no mesmo espaço:
        // viola a chave (CharacterId, Slot) depois de o personagem já ter sido atualizado.
        var bad = Snapshot(id, 9, 12, new(0, "gibao-de-tharn", 1), new(0, "capa-de-viagem", 1), new(4, "pedra-com-marca", 2));
        await Assert.ThrowsAnyAsync<Exception>(() => repository.SaveSnapshotAsync(bad, CancellationToken.None));

        await using var context = await factory.CreateDbContextAsync();
        var saved = await context.Characters.AsNoTracking().SingleAsync(c => c.Id == id);
        Assert.Equal((2, 7, 2), (saved.Level, saved.X, saved.Y));
        Assert.Equal(good, await repository.LoadInventoryAsync(id, CancellationToken.None));
    }

    [Fact]
    public async Task MissingCharacter_ReturnsFalseAndCreatesNoItem()
    {
        var factory = await MigratedFactoryAsync();
        var id = await AddCharacterAsync(factory);
        var repository = new EfCharacterRepository(factory);

        Assert.False(await repository.SaveSnapshotAsync(
            Snapshot(id + 1000, 1, 1, new InventoryEntry(0, "pedra-com-marca", 3)), CancellationToken.None));

        Assert.Equal(0, await CountItemsAsync(factory));
    }

    [Fact]
    public async Task Enter_LoadsTheSavedInventory()
    {
        var factory = await MigratedFactoryAsync();
        var id = await AddCharacterAsync(factory);
        var repository = new EfCharacterRepository(factory);
        var service = new CharacterService(
            repository, new CharacterSaver(repository, TextWriter.Null), TestGameData.Real, "vila-de-tharn", 1, 1, new StringWriter());
        InventoryEntry[] inventory = [new(2, "cajado-de-aprendiz", 1), new(8, "pedra-com-marca", 20)];
        Assert.True(await repository.SaveSnapshotAsync(Snapshot(id, 1, 1, inventory), CancellationToken.None));

        await using var context = await factory.CreateDbContextAsync();
        var accountId = (await context.Characters.AsNoTracking().SingleAsync(c => c.Id == id)).AccountId;
        var outcome = await service.EnterAsync(accountId, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal(inventory, outcome.Character!.Inventory);
    }
}
