using Microsoft.EntityFrameworkCore;
using Valdren.Server.Accounts;
using Valdren.Server.Characters;
using Valdren.Server.Persistence;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Items;

namespace Valdren.Tests.Persistence;

/// <summary>
/// Barra de ação num PostgreSQL real (Testcontainers, #233): a cópia grava a
/// barra na mesma transação do personagem; trocar a barra apaga o que saiu;
/// um personagem não mexe no outro; erro no meio não deixa nada gravado pela
/// metade; apagar o personagem apaga a barra; a entrada a carrega.
/// </summary>
[Collection("Postgres")]
public sealed class ActionBarPersistenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgresFixture _postgres;

    public ActionBarPersistenceTests(PostgresFixture postgres)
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

    private static Character NewCharacter(long accountId, string name, string classId = "dk") => new()
    {
        AccountId = accountId,
        Name = name,
        NormalizedName = name.ToUpperInvariant(),
        ClassId = classId,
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
        long id, int level, IReadOnlyList<InventoryEntry> inventory, params ActionBarEntry[] bar) =>
        new(id, "vila-de-tharn", 3, 2, level, 0, 100, 20, Now, inventory, [], ["talho-firme"], ActionBar: bar);

    private static async Task<int> CountRowsAsync(IDbContextFactory<ValdrenDbContext> factory)
    {
        await using var context = await factory.CreateDbContextAsync();
        return await context.CharacterActionBar.CountAsync();
    }

    private static ActionBarEntry Skill(int slot, string id, bool auto = false) => new(slot, ActionBarSlotKind.Skill, id, auto);

    private static ActionBarEntry Item(int slot, string id, bool auto = false) => new(slot, ActionBarSlotKind.Item, id, auto);

    [Fact]
    public async Task SaveAndLoad_RoundTripsInSlotOrder_AndReplacesTheWholeBar()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var character = NewCharacter(await AddAccountAsync(factory), "Aldric");
        Assert.True(await repository.TryAddAsync(character, [], [], [], CancellationToken.None));
        Assert.Empty(await repository.LoadActionBarAsync(character.Id, CancellationToken.None));

        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(character.Id, 1, [], Item(23, "tonico-de-cicatriz", true), Skill(0, "talho-firme")),
            CancellationToken.None));
        Assert.Equal(
            [Skill(0, "talho-firme"), Item(23, "tonico-de-cicatriz", true)],
            await repository.LoadActionBarAsync(character.Id, CancellationToken.None));

        // Barra trocada: o que saiu da cópia some, o que entrou aparece.
        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(character.Id, 1, [], Skill(5, "talho-firme", true), Item(6, "infusao-de-vigilia")),
            CancellationToken.None));
        Assert.Equal(
            [Skill(5, "talho-firme", true), Item(6, "infusao-de-vigilia")],
            await repository.LoadActionBarAsync(character.Id, CancellationToken.None));
        Assert.Equal(2, await CountRowsAsync(factory));

        // Cópia sem barra (nulo) apaga todas as linhas.
        Assert.True(await repository.SaveSnapshotAsync(
            new CharacterSnapshot(character.Id, "vila-de-tharn", 3, 2, 1, 0, 100, 20, Now, [], []),
            CancellationToken.None));
        Assert.Empty(await repository.LoadActionBarAsync(character.Id, CancellationToken.None));
    }

    [Fact]
    public async Task BarOfOneCharacter_DoesNotTouchTheOther()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);
        var aldric = NewCharacter(accountId, "Aldric");
        var brena = NewCharacter(accountId, "Brena", "mago");
        Assert.True(await repository.TryAddAsync(aldric, [], [], [], CancellationToken.None));
        Assert.True(await repository.TryAddAsync(brena, [], [], [], CancellationToken.None));

        Assert.True(await repository.SaveSnapshotAsync(Snapshot(aldric.Id, 1, [], Skill(0, "talho-firme")), CancellationToken.None));
        Assert.True(await repository.SaveSnapshotAsync(Snapshot(brena.Id, 1, [], Skill(0, "seta-de-brasa")), CancellationToken.None));
        Assert.True(await repository.SaveSnapshotAsync(Snapshot(aldric.Id, 1, []), CancellationToken.None));

        Assert.Empty(await repository.LoadActionBarAsync(aldric.Id, CancellationToken.None));
        Assert.Equal([Skill(0, "seta-de-brasa")], await repository.LoadActionBarAsync(brena.Id, CancellationToken.None));
    }

    [Fact]
    public async Task ErrorInTheMiddleOfTheSnapshot_LeavesNothingHalfSaved()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var character = NewCharacter(await AddAccountAsync(factory), "Aldric");
        Assert.True(await repository.TryAddAsync(character, [], [], [], CancellationToken.None));

        InventoryEntry[] goodInventory = [new(0, "tonico-de-cicatriz", 5)];
        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(character.Id, 2, goodInventory, Skill(0, "talho-firme")), CancellationToken.None));

        // Nível, inventário e barra novos, mas um id maior que a coluna (64):
        // falha na gravação da barra, depois de o personagem e o resto já terem sido trocados.
        var bad = Snapshot(
            character.Id,
            9,
            [new InventoryEntry(3, "infusao-de-vigilia", 1)],
            Item(1, "infusao-de-vigilia"),
            Item(2, new string('x', ValdrenDbContext.ActionBarRefIdMaxLength + 1)));
        await Assert.ThrowsAnyAsync<Exception>(() => repository.SaveSnapshotAsync(bad, CancellationToken.None));

        await using var context = await factory.CreateDbContextAsync();
        var saved = await context.Characters.AsNoTracking().SingleAsync(c => c.Id == character.Id);
        Assert.Equal(2, saved.Level);
        Assert.Equal(goodInventory, await repository.LoadInventoryAsync(character.Id, CancellationToken.None));
        Assert.Equal([Skill(0, "talho-firme")], await repository.LoadActionBarAsync(character.Id, CancellationToken.None));
    }

    [Fact]
    public async Task DeletingTheCharacter_DeletesTheBarInCascade()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var character = NewCharacter(await AddAccountAsync(factory), "Aldric");
        Assert.True(await repository.TryAddAsync(character, [], [], [], CancellationToken.None));
        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(character.Id, 1, [], Skill(0, "talho-firme"), Item(1, "tonico-de-cicatriz")), CancellationToken.None));
        Assert.Equal(2, await CountRowsAsync(factory));

        Assert.True(await repository.DeleteAsync(character.Id, CancellationToken.None));

        Assert.Equal(0, await CountRowsAsync(factory));
    }

    [Fact]
    public async Task Enter_LoadsTheSavedBar_AndANewCharacterGetsTheDefaultOne()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);
        var service = new CharacterService(
            repository, new CharacterSaver(repository, TextWriter.Null), TestGameData.Real, "vila-de-tharn", 1, 1, new StringWriter());
        Assert.True((await service.CreateAsync(accountId, "Aldric", "dk")).Success);
        var created = (await repository.ListByAccountAsync(accountId, CancellationToken.None)).Single();

        // Sem nenhuma linha: a barra padrão, com a skill inicial no espaço 0.
        var first = await service.EnterAsync(accountId, "Aldric");
        Assert.True(first.Success);
        Assert.False(first.Character!.HasSavedActionBar);
        Assert.Equal([Skill(0, "talho-firme")], first.Character.ActionBar);

        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(created.Id, 1, [], Skill(7, "talho-firme", true), Item(12, "tonico-de-cicatriz")), CancellationToken.None));

        var second = await service.EnterAsync(accountId, "Aldric");
        Assert.True(second.Success);
        Assert.True(second.Character!.HasSavedActionBar);
        Assert.Equal([Skill(7, "talho-firme", true), Item(12, "tonico-de-cicatriz")], second.Character.ActionBar);
    }
}
