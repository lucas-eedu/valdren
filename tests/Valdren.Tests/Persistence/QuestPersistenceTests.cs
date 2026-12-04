using Microsoft.EntityFrameworkCore;
using Valdren.Server.Accounts;
using Valdren.Server.Characters;
using Valdren.Server.Persistence;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Quests;

namespace Valdren.Tests.Persistence;

/// <summary>
/// Missões num PostgreSQL real (Testcontainers): a cópia grava as ativas (com
/// o progresso em <c>integer[]</c>) e as concluídas na mesma transação do
/// personagem; trocar o conjunto apaga o que saiu; um personagem não mexe no
/// outro; erro no meio não deixa nada gravado pela metade; apagar o
/// personagem apaga as missões; a entrada descarta missão inexistente com log.
/// </summary>
[Collection("Postgres")]
public sealed class QuestPersistenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 19, 0, 0, TimeSpan.Zero);

    private readonly PostgresFixture _postgres;

    public QuestPersistenceTests(PostgresFixture postgres)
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
        long id,
        int level,
        IReadOnlyList<QuestProgressEntry> active,
        IReadOnlyList<string> completed,
        IReadOnlyList<InventoryEntry>? inventory = null) =>
        new(id, "vila-de-tharn", 3, 2, level, 0, 100, 20, Now, inventory ?? [], [], null, active, completed);

    private static async Task<(int Active, int Completed)> CountAsync(IDbContextFactory<ValdrenDbContext> factory)
    {
        await using var context = await factory.CreateDbContextAsync();
        return (await context.CharacterQuests.CountAsync(), await context.CharacterCompletedQuests.CountAsync());
    }

    private static async Task<long> AddCharacterAsync(EfCharacterRepository repository, long accountId, string name)
    {
        var character = NewCharacter(accountId, name);
        Assert.True(await repository.TryAddAsync(character, [], [], [], CancellationToken.None));
        return character.Id;
    }

    [Fact]
    public async Task SaveAndLoad_RoundTripsInOrdinalOrderAndReplacesTheWholeSet()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var id = await AddCharacterAsync(repository, await AddAccountAsync(factory), "Aldric");
        Assert.Equal(SavedQuests.None, await repository.LoadQuestsAsync(id, CancellationToken.None), new SavedQuestsComparer());

        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(
                id,
                2,
                [new QuestProgressEntry("teste-falar", [1]), new QuestProgressEntry("teste-coletar", [2, 0, 7])],
                ["teste-derrotar", "teste-carta"]),
            CancellationToken.None));

        var loaded = await repository.LoadQuestsAsync(id, CancellationToken.None);
        Assert.Equal(
            [new QuestProgressEntry("teste-coletar", [2, 0, 7]), new QuestProgressEntry("teste-falar", [1])],
            loaded.Active);
        Assert.Equal(["teste-carta", "teste-derrotar"], loaded.Completed);

        // Conjunto trocado: o que saiu da cópia some, o progresso novo vale.
        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(id, 2, [new QuestProgressEntry("teste-coletar", [3, 1, 7])], ["teste-falar"]),
            CancellationToken.None));
        loaded = await repository.LoadQuestsAsync(id, CancellationToken.None);
        Assert.Equal([new QuestProgressEntry("teste-coletar", [3, 1, 7])], loaded.Active);
        Assert.Equal(["teste-falar"], loaded.Completed);
        Assert.Equal((1, 1), await CountAsync(factory));

        // Cópia sem missões (nulo) apaga todas.
        Assert.True(await repository.SaveSnapshotAsync(
            new CharacterSnapshot(id, "vila-de-tharn", 3, 2, 2, 0, 100, 20, Now, [], []),
            CancellationToken.None));
        Assert.Equal((0, 0), await CountAsync(factory));
    }

    /// <summary>Linhas de <c>CharacterQuests</c> e de <c>CharacterCompletedQuests</c> de uma missão de um personagem.</summary>
    private static async Task<(int Active, int Completed)> CountAsync(
        IDbContextFactory<ValdrenDbContext> factory, long characterId, string questId)
    {
        await using var context = await factory.CreateDbContextAsync();
        return (
            await context.CharacterQuests.CountAsync(q => q.CharacterId == characterId && q.QuestId == questId),
            await context.CharacterCompletedQuests.CountAsync(q => q.CharacterId == characterId && q.QuestId == questId));
    }

    [Fact]
    public async Task Repeatable_ActiveAndCompletedAtTheSameTime_RoundTrips()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var id = await AddCharacterAsync(repository, await AddAccountAsync(factory), "Aldric");

        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(id, 1, [new QuestProgressEntry("teste-aviso", [0])], ["teste-aviso"]), CancellationToken.None));

        var loaded = await repository.LoadQuestsAsync(id, CancellationToken.None);
        Assert.Equal([new QuestProgressEntry("teste-aviso", [0])], loaded.Active);
        Assert.Equal(["teste-aviso"], loaded.Completed);
        Assert.Equal((1, 1), await CountAsync(factory, id, "teste-aviso"));
    }

    /// <summary>
    /// Repetível aceita, entregue e aceita de novo várias vezes, com a cópia
    /// salva a cada passo: a vez atual fica em <c>CharacterQuests</c> (progresso
    /// zerado no novo aceite) e as anteriores numa só linha de
    /// <c>CharacterCompletedQuests</c>, sem crescer com as repetições.
    /// </summary>
    [Fact]
    public async Task Repeatable_AcceptDeliverCycle_KeepsAtMostOneRowPerTable()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var id = await AddCharacterAsync(repository, await AddAccountAsync(factory), "Aldric");
        var log = new QuestLog();

        async Task SaveAndCheckAsync(int expectedActive, int expectedCompleted)
        {
            Assert.True(await repository.SaveSnapshotAsync(
                Snapshot(id, 1, log.ActiveEntries(), log.CompletedIds), CancellationToken.None));
            var loaded = await repository.LoadQuestsAsync(id, CancellationToken.None);
            Assert.Equal(log.ActiveEntries(), loaded.Active);
            Assert.Equal(log.CompletedIds, loaded.Completed);
            Assert.Equal((expectedActive, expectedCompleted), await CountAsync(factory, id, "teste-aviso"));
        }

        // aceitar → (completar) → entregar → aceitar → entregar → aceitar
        log.Start("teste-aviso", [0]);
        await SaveAndCheckAsync(1, 0);
        for (var round = 0; round < 2; round++)
        {
            Assert.True(log.SetProgress("teste-aviso", 0, 1));
            await SaveAndCheckAsync(1, round == 0 ? 0 : 1);
            Assert.True(log.Complete("teste-aviso"));
            await SaveAndCheckAsync(0, 1);
            log.Start("teste-aviso", [0]);
            await SaveAndCheckAsync(1, 1);
        }

        // A vez atual é a carregada: progresso zerado depois do novo aceite.
        var final = await repository.LoadQuestsAsync(id, CancellationToken.None);
        Assert.Equal([new QuestProgressEntry("teste-aviso", [0])], final.Active);
        Assert.Equal(["teste-aviso"], final.Completed);
        Assert.Equal((1, 1), await CountAsync(factory));
    }

    [Fact]
    public async Task QuestsOfOneCharacter_DoNotTouchTheOther()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);
        var aldric = await AddCharacterAsync(repository, accountId, "Aldric");
        var brena = await AddCharacterAsync(repository, accountId, "Brena");

        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(aldric, 1, [new QuestProgressEntry("teste-falar", [0])], ["teste-carta"]), CancellationToken.None));
        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(brena, 1, [new QuestProgressEntry("teste-falar", [1])], ["teste-derrotar"]), CancellationToken.None));
        Assert.True(await repository.SaveSnapshotAsync(Snapshot(aldric, 1, [], []), CancellationToken.None));

        var aldricQuests = await repository.LoadQuestsAsync(aldric, CancellationToken.None);
        Assert.Empty(aldricQuests.Active);
        Assert.Empty(aldricQuests.Completed);
        var brenaQuests = await repository.LoadQuestsAsync(brena, CancellationToken.None);
        Assert.Equal([new QuestProgressEntry("teste-falar", [1])], brenaQuests.Active);
        Assert.Equal(["teste-derrotar"], brenaQuests.Completed);
    }

    [Fact]
    public async Task ErrorInTheMiddleOfTheSnapshot_LeavesNothingHalfSaved()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var id = await AddCharacterAsync(repository, await AddAccountAsync(factory), "Aldric");

        InventoryEntry[] goodInventory = [new(0, "pedra-com-marca", 5)];
        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(id, 2, [new QuestProgressEntry("teste-coletar", [2])], ["teste-falar"], goodInventory),
            CancellationToken.None));

        // Nível, inventário e missões novos, mas uma concluída com id maior que
        // a coluna (64): falha na última tabela, depois de tudo o mais trocado.
        var bad = Snapshot(
            id,
            9,
            [new QuestProgressEntry("teste-derrotar", [1])],
            ["teste-carta", new string('x', ValdrenDbContext.QuestIdMaxLength + 1)],
            [new InventoryEntry(3, "capa-de-viagem", 1)]);
        await Assert.ThrowsAnyAsync<Exception>(() => repository.SaveSnapshotAsync(bad, CancellationToken.None));

        await using var context = await factory.CreateDbContextAsync();
        var saved = await context.Characters.AsNoTracking().SingleAsync(c => c.Id == id);
        Assert.Equal(2, saved.Level);
        Assert.Equal(goodInventory, await repository.LoadInventoryAsync(id, CancellationToken.None));
        var quests = await repository.LoadQuestsAsync(id, CancellationToken.None);
        Assert.Equal([new QuestProgressEntry("teste-coletar", [2])], quests.Active);
        Assert.Equal(["teste-falar"], quests.Completed);
    }

    [Fact]
    public async Task ErrorInTheMiddleOfTheDeliveryTransaction_LeavesNothingHalfSaved()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var id = await AddCharacterAsync(repository, await AddAccountAsync(factory), "Aldric");

        // Antes da entrega: nível 1, missão ativa com as 3 pedras no inventário.
        InventoryEntry[] before = [new(0, "pedra-com-marca", 3)];
        Assert.True(await repository.SaveSnapshotAsync(
            new CharacterSnapshot(
                id, "vila-de-tharn", 3, 2, 1, 40, 100, 20, Now, before, [], null, [new QuestProgressEntry("teste-coletar", [3])], []),
            CancellationToken.None));

        // Cópia da entrega (nível e experiência novos, pedras fora, escudo dentro,
        // missão concluída) com uma concluída a mais com id maior que a coluna:
        // falha na última tabela.
        InventoryEntry[] after = [new(0, "escudo-de-tabuas", 1)];
        CharacterSnapshot Delivery(params string[] completed) => new(
            id, "vila-de-tharn", 3, 2, 3, 50, 100, 20, Now, after, [], null, [], completed);
        var bad = Delivery("teste-coletar", new string('x', ValdrenDbContext.QuestIdMaxLength + 1));
        await Assert.ThrowsAnyAsync<Exception>(() => repository.SaveSnapshotAsync(bad, CancellationToken.None));

        await using (var context = await factory.CreateDbContextAsync())
        {
            var saved = await context.Characters.AsNoTracking().SingleAsync(c => c.Id == id);
            Assert.Equal((1, 40L), (saved.Level, saved.Experience));
        }

        Assert.Equal(before, await repository.LoadInventoryAsync(id, CancellationToken.None));
        var quests = await repository.LoadQuestsAsync(id, CancellationToken.None);
        Assert.Equal([new QuestProgressEntry("teste-coletar", [3])], quests.Active);
        Assert.Empty(quests.Completed);

        // A cópia correta grava tudo junto.
        Assert.True(await repository.SaveSnapshotAsync(Delivery("teste-coletar"), CancellationToken.None));

        await using (var context = await factory.CreateDbContextAsync())
        {
            var saved = await context.Characters.AsNoTracking().SingleAsync(c => c.Id == id);
            Assert.Equal((3, 50L), (saved.Level, saved.Experience));
        }

        Assert.Equal(after, await repository.LoadInventoryAsync(id, CancellationToken.None));
        quests = await repository.LoadQuestsAsync(id, CancellationToken.None);
        Assert.Empty(quests.Active);
        Assert.Equal(["teste-coletar"], quests.Completed);
    }

    [Fact]
    public async Task DeletingTheCharacter_DeletesTheQuestsInCascade()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var id = await AddCharacterAsync(repository, await AddAccountAsync(factory), "Aldric");
        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(id, 1, [new QuestProgressEntry("teste-falar", [0])], ["teste-carta"]), CancellationToken.None));
        Assert.Equal((1, 1), await CountAsync(factory));

        await using (var context = await factory.CreateDbContextAsync())
        {
            await context.Characters.Where(c => c.Id == id).ExecuteDeleteAsync();
        }

        Assert.Equal((0, 0), await CountAsync(factory));
    }

    [Fact]
    public async Task Enter_LoadsTheQuests_DropsUnknownIdsAndNormalizesTheProgressWithLogLines()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);
        var log = new StringWriter();
        var service = new CharacterService(
            repository, new CharacterSaver(repository, TextWriter.Null), TestQuests.Data, "vila-de-tharn", 1, 1, log);
        Assert.True((await service.CreateAsync(accountId, "Aldric", "dk")).Success);
        var created = (await repository.ListByAccountAsync(accountId, CancellationToken.None)).Single();

        Assert.True(await repository.SaveSnapshotAsync(
            Snapshot(
                created.Id,
                1,
                [
                    new QuestProgressEntry("teste-derrotar", [9]),
                    new QuestProgressEntry("teste-falar", [1, 1]),
                    new QuestProgressEntry("teste-coletar", [0]),
                    new QuestProgressEntry("missao-sumida", [1]),
                ],
                ["teste-carta", "concluida-sumida"],
                [new InventoryEntry(0, "pedra-com-marca", 2)]),
            CancellationToken.None));

        var outcome = await service.EnterAsync(accountId, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal(
            [
                new QuestProgressEntry("teste-coletar", [2]),
                new QuestProgressEntry("teste-derrotar", [2]),
                new QuestProgressEntry("teste-falar", [0]),
            ],
            outcome.Character!.ActiveQuests!);
        Assert.Equal(["teste-carta"], outcome.Character.CompletedQuests!);
        var lines = log.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);
        Assert.Contains(lines, l => l.Contains("'missao-sumida'", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("'concluida-sumida'", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("'teste-falar'", StringComparison.Ordinal) && l.Contains("zero", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NewCharacter_EntersWithoutAnyQuest()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);
        var service = new CharacterService(
            repository, new CharacterSaver(repository, TextWriter.Null), TestGameData.Real, "vila-de-tharn", 1, 1, new StringWriter());

        Assert.True((await service.CreateAsync(accountId, "Aldric", "mago")).Success);
        var outcome = await service.EnterAsync(accountId, "Aldric");

        Assert.True(outcome.Success);
        Assert.Empty(outcome.Character!.ActiveQuests!);
        Assert.Empty(outcome.Character.CompletedQuests!);
        Assert.Equal((0, 0), await CountAsync(factory));
    }

    // Missão inicial na criação (#223)

    private static async Task<int> CountEquipmentAsync(IDbContextFactory<ValdrenDbContext> factory)
    {
        await using var context = await factory.CreateDbContextAsync();
        return await context.CharacterEquipment.CountAsync();
    }

    [Fact]
    public async Task TryAdd_WithStartingQuest_SavesCharacterEquipmentAndQuestTogether()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);
        var character = NewCharacter(accountId, "Aldric");

        Assert.True(await repository.TryAddAsync(
            character,
            [new EquipmentEntry(EquipmentSlot.MainHand, "espada-de-desbravador")],
            [new QuestProgressEntry("chegada-a-tharn", [0, 0])],
            [],
            CancellationToken.None));

        var loaded = await repository.LoadQuestsAsync(character.Id, CancellationToken.None);
        Assert.Equal([new QuestProgressEntry("chegada-a-tharn", [0, 0])], loaded.Active);
        Assert.Empty(loaded.Completed);
        Assert.Equal(1, await CountEquipmentAsync(factory));
        Assert.Equal((1, 0), await CountAsync(factory));
    }

    [Fact]
    public async Task TryAdd_RepeatedName_SavesNoQuestRow()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);
        await AddCharacterAsync(repository, accountId, "Aldric");

        Assert.False(await repository.TryAddAsync(
            NewCharacter(accountId, "ALDRIC"),
            [new EquipmentEntry(EquipmentSlot.MainHand, "espada-de-desbravador")],
            [new QuestProgressEntry("chegada-a-tharn", [0, 0])],
            [],
            CancellationToken.None));

        Assert.Equal(1, await repository.CountByAccountAsync(accountId, CancellationToken.None));
        Assert.Equal(0, await CountEquipmentAsync(factory));
        Assert.Equal((0, 0), await CountAsync(factory));
    }

    [Fact]
    public async Task TryAdd_ErrorInTheStartingQuest_LeavesNoCharacterNorEquipment()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);

        // Id maior que a coluna (64): falha na gravação das missões, depois do personagem.
        await Assert.ThrowsAnyAsync<Exception>(() => repository.TryAddAsync(
            NewCharacter(accountId, "Aldric"),
            [new EquipmentEntry(EquipmentSlot.MainHand, "espada-de-desbravador")],
            [new QuestProgressEntry(new string('x', ValdrenDbContext.QuestIdMaxLength + 1), [0])],
            [],
            CancellationToken.None));

        Assert.Equal(0, await repository.CountByAccountAsync(accountId, CancellationToken.None));
        Assert.Equal(0, await CountEquipmentAsync(factory));
        Assert.Equal((0, 0), await CountAsync(factory));
    }

    [Fact]
    public async Task NewCharacter_WithStartingQuest_EntersWithItActive()
    {
        var factory = await MigratedFactoryAsync();
        var repository = new EfCharacterRepository(factory);
        var accountId = await AddAccountAsync(factory);
        var service = new CharacterService(
            repository,
            new CharacterSaver(repository, TextWriter.Null),
            TestGameData.Real,
            "vila-de-tharn",
            56,
            22,
            new StringWriter(),
            startingQuestId: "chegada-a-tharn");

        Assert.True((await service.CreateAsync(accountId, "Aldric", "mago")).Success);
        var outcome = await service.EnterAsync(accountId, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal(("vila-de-tharn", 56, 22), (outcome.Character!.ZoneId, outcome.Character.X, outcome.Character.Y));
        Assert.Equal([new QuestProgressEntry("chegada-a-tharn", [0, 0])], outcome.Character.ActiveQuests!);
        Assert.Empty(outcome.Character.CompletedQuests!);
        Assert.Equal((1, 0), await CountAsync(factory));
    }

    private sealed class SavedQuestsComparer : IEqualityComparer<SavedQuests>
    {
        public bool Equals(SavedQuests? x, SavedQuests? y) =>
            x is not null && y is not null
            && x.Active.SequenceEqual(y.Active)
            && x.Completed.SequenceEqual(y.Completed, StringComparer.Ordinal);

        public int GetHashCode(SavedQuests obj) => obj.Active.Count;
    }
}
