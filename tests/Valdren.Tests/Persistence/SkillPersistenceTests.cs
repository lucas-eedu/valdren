using Microsoft.EntityFrameworkCore;
using Valdren.Server.Accounts;
using Valdren.Server.Characters;
using Valdren.Server.Persistence;
using Valdren.Shared.Items;

namespace Valdren.Tests.Persistence;

/// <summary>
/// Skills aprendidas num PostgreSQL real (Testcontainers): a cópia grava o
/// personagem, o inventário, o equipamento e as skills numa única transação;
/// trocar o conjunto apaga o que saiu; erro no meio não deixa nada gravado
/// pela metade; apagar o personagem apaga as skills; a entrada as carrega.
/// </summary>
[Collection("Postgres")]
public sealed class SkillPersistenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 18, 0, 0, TimeSpan.Zero);

    private readonly PostgresFixture _postgres;

    public SkillPersistenceTests(PostgresFixture postgres)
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
        long id,
        int level,
        IReadOnlyList<InventoryEntry> inventory,
        params string[] skills) =>
        new(id, "vila-de-tharn", 3, 2, level, 0, 100, 20, Now, inventory, [], skills);

    private static async Task<int> CountSkillsAsync(IDbContextFactory<ValdrenDbContext> factory)
    {
        await using var context = await factory.CreateDbContextAsync();
        return await context.CharacterSkills.CountAsync();
    }

    [Fact]
    public async Task SaveAndLoad_RoundTripsInOrdinalOrderAndReplacesTheWholeSet()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var character = NewCharacter(await AddAccountAsync(factory), "Aldric");
        Assert.True(await repository.TryAddAsync(character, [], [], [], CancellationToken.None));
        Assert.Empty(await repository.LoadSkillsAsync(character.Id, CancellationToken.None));

        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(character.Id, 5, [], "talho-firme", "postura-de-muralha"), CancellationToken.None));
        Assert.Equal(
            ["postura-de-muralha", "talho-firme"],
            await repository.LoadSkillsAsync(character.Id, CancellationToken.None));

        // Conjunto trocado: o que saiu da cópia some, o que entrou aparece.
        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(character.Id, 10, [], "talho-firme", "pancada-de-escudo"), CancellationToken.None));
        Assert.Equal(
            ["pancada-de-escudo", "talho-firme"],
            await repository.LoadSkillsAsync(character.Id, CancellationToken.None));
        Assert.Equal(2, await CountSkillsAsync(factory));

        // Cópia sem skills (nulo) apaga todas.
        Assert.True(await repository.SaveSnapshotAsync(
            new CharacterSnapshot(character.Id, "vila-de-tharn", 3, 2, 10, 0, 100, 20, Now, [], []),
            CancellationToken.None));
        Assert.Empty(await repository.LoadSkillsAsync(character.Id, CancellationToken.None));
    }

    [Fact]
    public async Task SkillsOfOneCharacter_DoNotTouchTheOther()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);
        var aldric = NewCharacter(accountId, "Aldric");
        var brena = NewCharacter(accountId, "Brena", "mago");
        Assert.True(await repository.TryAddAsync(aldric, [], [], [], CancellationToken.None));
        Assert.True(await repository.TryAddAsync(brena, [], [], [], CancellationToken.None));

        Assert.True(await repository.SaveSnapshotAsync(Snapshot(aldric.Id, 1, [], "talho-firme"), CancellationToken.None));
        Assert.True(await repository.SaveSnapshotAsync(Snapshot(brena.Id, 1, [], "seta-de-brasa"), CancellationToken.None));
        Assert.True(await repository.SaveSnapshotAsync(Snapshot(aldric.Id, 1, []), CancellationToken.None));

        Assert.Empty(await repository.LoadSkillsAsync(aldric.Id, CancellationToken.None));
        Assert.Equal(["seta-de-brasa"], await repository.LoadSkillsAsync(brena.Id, CancellationToken.None));
    }

    [Fact]
    public async Task ErrorInTheMiddleOfTheSnapshot_LeavesNothingHalfSaved()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var character = NewCharacter(await AddAccountAsync(factory), "Aldric");
        Assert.True(await repository.TryAddAsync(character, [], [], [], CancellationToken.None));

        InventoryEntry[] goodInventory = [new(0, "pedra-com-marca", 5)];
        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(character.Id, 2, goodInventory, "talho-firme"), CancellationToken.None));

        // Nível, inventário e skills novos, mas um id de skill maior que a
        // coluna (64): falha na gravação das skills, depois de o personagem, o
        // inventário e o equipamento já terem sido trocados.
        var bad = Snapshot(
            character.Id,
            9,
            [new InventoryEntry(3, "capa-de-viagem", 1)],
            "postura-de-muralha",
            new string('x', ValdrenDbContext.SkillIdMaxLength + 1));
        await Assert.ThrowsAnyAsync<Exception>(() => repository.SaveSnapshotAsync(bad, CancellationToken.None));

        await using var context = await factory.CreateDbContextAsync();
        var saved = await context.Characters.AsNoTracking().SingleAsync(c => c.Id == character.Id);
        Assert.Equal(2, saved.Level);
        Assert.Equal(goodInventory, await repository.LoadInventoryAsync(character.Id, CancellationToken.None));
        Assert.Equal(["talho-firme"], await repository.LoadSkillsAsync(character.Id, CancellationToken.None));
    }

    [Fact]
    public async Task DeletingTheCharacter_DeletesTheSkillsInCascade()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var character = NewCharacter(await AddAccountAsync(factory), "Aldric");
        Assert.True(await repository.TryAddAsync(character, [], [], [], CancellationToken.None));
        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(character.Id, 1, [], "talho-firme", "postura-de-muralha"), CancellationToken.None));
        Assert.Equal(2, await CountSkillsAsync(factory));

        await using (var context = await factory.CreateDbContextAsync())
        {
            await context.Characters.Where(c => c.Id == character.Id).ExecuteDeleteAsync();
        }

        Assert.Equal(0, await CountSkillsAsync(factory));
    }

    [Fact]
    public async Task Enter_LoadsTheSavedSkillsAndDropsInvalidOnesWithALogLine()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);
        var log = new StringWriter();
        var service = new CharacterService(
            repository, new CharacterSaver(repository, TextWriter.Null), TestGameData.Real, "vila-de-tharn", 1, 1, log);
        Assert.True((await service.CreateAsync(accountId, "Aldric", "dk")).Success);
        var created = (await repository.ListByAccountAsync(accountId, CancellationToken.None)).Single();

        // Uma skill do DK, uma do Mago (outra classe) e uma que sumiu de data/.
        Assert.True(await repository.SaveSnapshotAsync(
            new CharacterSnapshot(
                created.Id, "vila-de-tharn", 1, 1, 1, 0, 120, 30, Now, [], [],
                ["talho-firme", "seta-de-brasa", "golpe-sumido"]),
            CancellationToken.None));

        var outcome = await service.EnterAsync(accountId, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal(["talho-firme"], outcome.Character!.LearnedSkills);
        var lines = log.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.Contains(lines, l => l.Contains("'seta-de-brasa'", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("'golpe-sumido'", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NewCharacter_IsCreatedAndEntersWithTheStartingSkill()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);
        var service = new CharacterService(
            repository, new CharacterSaver(repository, TextWriter.Null), TestGameData.Real, "vila-de-tharn", 1, 1, new StringWriter());

        Assert.True((await service.CreateAsync(accountId, "Aldric", "mago")).Success);
        var created = (await repository.ListByAccountAsync(accountId, CancellationToken.None)).Single();
        Assert.Equal(["seta-de-brasa"], await repository.LoadSkillsAsync(created.Id, CancellationToken.None));

        var outcome = await service.EnterAsync(accountId, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal(["seta-de-brasa"], outcome.Character!.LearnedSkills!);
        Assert.Equal(1, await CountSkillsAsync(factory));
    }

    [Fact]
    public async Task TryAdd_WithSkillsAndRepeatedName_SavesNothing()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);
        Assert.True(await repository.TryAddAsync(NewCharacter(accountId, "Aldric"), [], [], [], CancellationToken.None));

        Assert.False(await repository.TryAddAsync(
            NewCharacter(accountId, "ALDRIC"), [], [], ["talho-firme"], CancellationToken.None));

        Assert.Equal(1, await repository.CountByAccountAsync(accountId, CancellationToken.None));
        Assert.Equal(0, await CountSkillsAsync(factory));
    }
}
