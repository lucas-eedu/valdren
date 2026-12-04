using Microsoft.EntityFrameworkCore;
using Valdren.Server.Accounts;
using Valdren.Server.Characters;
using Valdren.Server.Persistence;
using Valdren.Shared.Data;
using Valdren.Shared.Items;

namespace Valdren.Tests.Persistence;

/// <summary>
/// Equipamento num PostgreSQL real (Testcontainers): a cópia grava o
/// personagem, o inventário e o equipamento inteiros numa única transação; a
/// criação grava o personagem com o equipamento inicial; erro no meio não
/// deixa nada gravado pela metade.
/// </summary>
[Collection("Postgres")]
public sealed class EquipmentPersistenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 17, 0, 0, TimeSpan.Zero);

    private readonly PostgresFixture _postgres;

    public EquipmentPersistenceTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    private async Task<IDbContextFactory<ValdrenDbContext>> MigratedFactoryAsync()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();
        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, new StringWriter(), CancellationToken.None));
        return DatabaseSetup.CreateFactory(connectionString);
    }

    private static async Task<long> AddAccountAsync(IDbContextFactory<ValdrenDbContext> factory)
    {
        var account = new Account
        {
            Username = "conta_ana",
            NormalizedUsername = "CONTA_ANA",
            PasswordHash = "$argon2id$v=19$m=1024,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA",
            CreatedAt = Now,
        };
        Assert.True(await new EfAccountRepository(factory).TryAddAsync(account, CancellationToken.None));
        return account.Id;
    }

    private static Character NewCharacter(long accountId, string name) => new()
    {
        AccountId = accountId,
        Name = name,
        NormalizedName = name.ToUpperInvariant(),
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

    private static CharacterSnapshot Snapshot(
        long id, int level, IReadOnlyList<InventoryEntry> inventory, params EquipmentEntry[] equipment) =>
        new(id, "vila-de-tharn", 3, 2, level, 0, 100, 20, Now, inventory, equipment);

    private static async Task<int> CountEquipmentAsync(IDbContextFactory<ValdrenDbContext> factory)
    {
        await using var context = await factory.CreateDbContextAsync();
        return await context.CharacterEquipment.CountAsync();
    }

    [Fact]
    public async Task SaveAndLoad_RoundTripsAndReplacesTheWholeEquipment()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var character = NewCharacter(await AddAccountAsync(factory), "Aldric");
        Assert.True(await repository.TryAddAsync(character, [], [], [], CancellationToken.None));

        EquipmentEntry[] full =
        [
            new(EquipmentSlot.MainHand, "espada-de-desbravador"),
            new(EquipmentSlot.OffHand, "escudo-de-tabuas"),
            new(EquipmentSlot.Chest, "gibao-de-tharn"),
            new(EquipmentSlot.Cloak, "capa-de-viagem"),
        ];
        Assert.True(await repository.SaveSnapshotAsync(Snapshot(character.Id, 1, [], full), CancellationToken.None));
        Assert.Equal(full, await repository.LoadEquipmentAsync(character.Id, CancellationToken.None));

        // Equipamento trocado: o que saiu da cópia some, o que entrou aparece.
        EquipmentEntry[] other = [new(EquipmentSlot.Legs, "calcas-de-lavrador")];
        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(character.Id, 1, [new InventoryEntry(0, "gibao-de-tharn", 1)], other), CancellationToken.None));
        Assert.Equal(other, await repository.LoadEquipmentAsync(character.Id, CancellationToken.None));
        Assert.Equal([new InventoryEntry(0, "gibao-de-tharn", 1)], await repository.LoadInventoryAsync(character.Id, CancellationToken.None));
        Assert.Equal(1, await CountEquipmentAsync(factory));

        Assert.True(await repository.SaveSnapshotAsync(Snapshot(character.Id, 1, []), CancellationToken.None));
        Assert.Empty(await repository.LoadEquipmentAsync(character.Id, CancellationToken.None));
    }

    [Fact]
    public async Task ErrorInTheMiddleOfTheSnapshot_LeavesNothingHalfSaved()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var character = NewCharacter(await AddAccountAsync(factory), "Aldric");
        Assert.True(await repository.TryAddAsync(character, [], [], [], CancellationToken.None));

        InventoryEntry[] goodInventory = [new(0, "pedra-com-marca", 5)];
        EquipmentEntry[] goodEquipment = [new(EquipmentSlot.Chest, "gibao-de-tharn")];
        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(character.Id, 2, goodInventory, goodEquipment), CancellationToken.None));

        // Nível, inventário e equipamento novos, mas duas entradas no mesmo
        // espaço de equipamento: viola a chave (CharacterId, Slot) depois de o
        // personagem e o inventário já terem sido trocados.
        var bad = Snapshot(
            character.Id,
            9,
            [new InventoryEntry(3, "capa-de-viagem", 1)],
            new EquipmentEntry(EquipmentSlot.Legs, "calcas-de-lavrador"),
            new EquipmentEntry(EquipmentSlot.Legs, "calcas-de-lavrador"));
        await Assert.ThrowsAnyAsync<Exception>(() => repository.SaveSnapshotAsync(bad, CancellationToken.None));

        await using var context = await factory.CreateDbContextAsync();
        var saved = await context.Characters.AsNoTracking().SingleAsync(c => c.Id == character.Id);
        Assert.Equal(2, saved.Level);
        Assert.Equal(goodInventory, await repository.LoadInventoryAsync(character.Id, CancellationToken.None));
        Assert.Equal(goodEquipment, await repository.LoadEquipmentAsync(character.Id, CancellationToken.None));
    }

    [Fact]
    public async Task TryAdd_ErrorInTheEquipment_DoesNotCreateTheCharacter()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);

        EquipmentEntry[] repeated =
        [
            new(EquipmentSlot.Chest, "gibao-de-tharn"),
            new(EquipmentSlot.Chest, "gibao-de-tharn"),
        ];
        await Assert.ThrowsAnyAsync<Exception>(
            () => repository.TryAddAsync(NewCharacter(accountId, "Aldric"), repeated, [], [], CancellationToken.None));

        Assert.Equal(0, await repository.CountByAccountAsync(accountId, CancellationToken.None));
        Assert.Equal(0, await CountEquipmentAsync(factory));
    }

    [Fact]
    public async Task TryAdd_RepeatedName_SavesNeitherCharacterNorEquipment()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);
        Assert.True(await repository.TryAddAsync(NewCharacter(accountId, "Aldric"), [], [], [], CancellationToken.None));

        Assert.False(await repository.TryAddAsync(
            NewCharacter(accountId, "ALDRIC"), [new(EquipmentSlot.Chest, "gibao-de-tharn")], [], [], CancellationToken.None));

        Assert.Equal(1, await repository.CountByAccountAsync(accountId, CancellationToken.None));
        Assert.Equal(0, await CountEquipmentAsync(factory));
    }

    [Fact]
    public async Task Create_SavesTheStartingEquipmentAndEnterLoadsIt()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);
        var service = new CharacterService(
            repository, new CharacterSaver(repository, TextWriter.Null), TestGameData.Real, "vila-de-tharn", 1, 1, new StringWriter());

        Assert.True((await service.CreateAsync(accountId, "Aldric", "arqueiro")).Success);

        var outcome = await service.EnterAsync(accountId, "Aldric");
        Assert.True(outcome.Success);
        Assert.Equal(
            new EquipmentEntry[]
            {
                new(EquipmentSlot.MainHand, "arco-de-freixo"),
                new(EquipmentSlot.Helmet, "capuz-do-batedor"),
                new(EquipmentSlot.Chest, "gibao-do-batedor"),
                new(EquipmentSlot.Legs, "calcas-do-batedor"),
                new(EquipmentSlot.Gloves, "luvas-do-batedor"),
                new(EquipmentSlot.Boots, "botas-do-batedor"),
                new(EquipmentSlot.Cloak, "capa-do-batedor"),
            },
            outcome.Character!.Equipment);
        Assert.Empty(outcome.Character.Inventory!);

        // Nasce cheio com o set do Batedor: vida 90 + 8.
        Assert.Equal((98, 40), (outcome.Character.CurrentHp, outcome.Character.CurrentMp));
    }

    [Fact]
    public async Task DeletingTheCharacter_DeletesTheEquipmentInCascade()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var character = NewCharacter(await AddAccountAsync(factory), "Aldric");
        Assert.True(await repository.TryAddAsync(
            character, [new(EquipmentSlot.Chest, "gibao-de-tharn")], [], [], CancellationToken.None));
        Assert.Equal(1, await CountEquipmentAsync(factory));

        await using (var context = await factory.CreateDbContextAsync())
        {
            await context.Characters.Where(c => c.Id == character.Id).ExecuteDeleteAsync();
        }

        Assert.Equal(0, await CountEquipmentAsync(factory));
    }
}
