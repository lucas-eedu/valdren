using Microsoft.EntityFrameworkCore;
using Valdren.Server;
using Valdren.Server.Accounts;
using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Server.Persistence;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Appearance;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Tests.Persistence;

/// <summary>
/// Personagens num PostgreSQL real (Testcontainers): repositório, serviço,
/// gravador e o passo do ciclo com os pedidos indo e voltando pela fila.
/// </summary>
[Collection("Postgres")]
public sealed class CharacterPersistenceTests
{
    private const int StepMs = ZoneOptions.DefaultStepDurationMs;

    private readonly PostgresFixture _postgres;

    public CharacterPersistenceTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    private async Task<IDbContextFactory<ValdrenDbContext>> MigratedFactoryAsync()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();
        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, new StringWriter(), CancellationToken.None));
        return DatabaseSetup.CreateFactory(connectionString);
    }

    private static async Task<long> AddAccountAsync(IDbContextFactory<ValdrenDbContext> factory, string username)
    {
        var account = new Account
        {
            Username = username,
            NormalizedUsername = username.ToUpperInvariant(),
            PasswordHash = "$argon2id$v=19$m=1024,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA",
            CreatedAt = DateTimeOffset.UtcNow,
        };
        Assert.True(await new EfAccountRepository(factory).TryAddAsync(account, CancellationToken.None));
        return account.Id;
    }

    private static async Task<Character> ReadAsync(IDbContextFactory<ValdrenDbContext> factory, string name)
    {
        await using var context = await factory.CreateDbContextAsync();
        return await context.Characters.AsNoTracking().SingleAsync(c => c.NormalizedName == name.ToUpperInvariant());
    }

    [Fact]
    public async Task Repository_NameIsUniqueAcrossAccountsWithoutCaseByIndex()
    {
        var factory = await MigratedFactoryAsync();
        var ana = await AddAccountAsync(factory, "conta_ana");
        var outra = await AddAccountAsync(factory, "conta_outra");
        var repository = new EfCharacterRepository(factory);

        Character New(long accountId, string name) => new()
        {
            AccountId = accountId,
            Name = name,
            NormalizedName = CharacterNameRules.Normalize(name),
            ClassId = "dk",
            Level = 1,
            ZoneId = "vila-de-tharn",
            CreatedAt = DateTimeOffset.UtcNow,
            LastSeenAt = DateTimeOffset.UtcNow,
        };

        Assert.True(await repository.TryAddAsync(New(ana, "Ana"), [], [], [], CancellationToken.None));
        Assert.False(await repository.TryAddAsync(New(outra, "ANA"), [], [], [], CancellationToken.None));
        Assert.True(await repository.TryAddAsync(New(outra, "Brann"), [], [], [], CancellationToken.None));
        Assert.Equal(1, await repository.CountByAccountAsync(ana, CancellationToken.None));
        Assert.Equal(["Brann"], (await repository.ListByAccountAsync(outra, CancellationToken.None)).Select(c => c.Name));
        Assert.Null(await repository.FindByAccountAndNormalizedNameAsync(outra, "ANA", CancellationToken.None));
    }

    [Fact]
    public async Task Service_CreatesWithDefaultsAndRespectsLimitAndUniqueness()
    {
        var factory = await MigratedFactoryAsync();
        var ana = await AddAccountAsync(factory, "conta_ana");
        var outra = await AddAccountAsync(factory, "conta_outra");
        var repository = new EfCharacterRepository(factory);
        var service = new CharacterService(
            repository, new CharacterSaver(repository, TextWriter.Null), TestGameData.Real, "vila-de-tharn", 12, 34, new StringWriter());

        Assert.True((await service.CreateAsync(ana, "Ana", "healer")).Success);
        Assert.Equal(
            CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.NameInUse),
            await service.CreateAsync(outra, "aNA", "dk"));

        foreach (var name in new[] { "Dois", "Tres", "Quatro" })
        {
            Assert.True((await service.CreateAsync(ana, name, "mago")).Success);
        }

        Assert.Equal(
            CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.CharacterLimitReached),
            await service.CreateAsync(ana, "Cinco", "mago"));

        var created = await ReadAsync(factory, "Ana");
        Assert.Equal((1, 0L, "vila-de-tharn", 12, 34), (created.Level, created.Experience, created.ZoneId, created.X, created.Y));
        Assert.Equal("healer", created.ClassId);
        // Vida e mana do Healer no nível 1 com o set do Noviço (vida 85 + 5; mana 70 + 5 da túnica + 5 do cetro).
        Assert.Equal((90, 80), (created.CurrentHp, created.CurrentMp));
        Assert.Equal(TimeSpan.Zero, created.CreatedAt.Offset);
        Assert.Equal(TimeSpan.Zero, created.LastSeenAt.Offset);
    }

    [Fact]
    public async Task Delete_RemovesCharacterAndChildRowsByCascadeAndKeepsTheOthers()
    {
        var factory = await MigratedFactoryAsync();
        var ana = await AddAccountAsync(factory, "conta_ana");
        var repository = new EfCharacterRepository(factory);
        var service = new CharacterService(
            repository, new CharacterSaver(repository, TextWriter.Null), TestGameData.Real, "vila-de-tharn", 12, 34, new StringWriter());
        Assert.True((await service.CreateAsync(ana, "Aldric", "dk")).Success);
        Assert.True((await service.CreateAsync(ana, "Brann", "mago")).Success);
        var aldric = (await ReadAsync(factory, "Aldric")).Id;
        var brann = (await ReadAsync(factory, "Brann")).Id;

        // Linhas filhas nos dois: inventário, equipamento, skills e missões.
        foreach (var id in new[] { aldric, brann })
        {
            Assert.True(await repository.SaveSnapshotAsync(
                new CharacterSnapshot(
                    id,
                    "vila-de-tharn",
                    12,
                    34,
                    1,
                    0,
                    50,
                    20,
                    DateTimeOffset.UtcNow,
                    [new Valdren.Shared.Items.InventoryEntry(0, "pedra-com-marca", 2)],
                    await repository.LoadEquipmentAsync(id, CancellationToken.None),
                    ["talho-firme"],
                    [new Valdren.Shared.Quests.QuestProgressEntry("coelhos-dos-pastos", [1])],
                    ["primeira-missao"]),
                CancellationToken.None));
        }

        var outcome = await service.DeleteAsync(ana, "ALDRIC", "aldric");

        Assert.True(outcome.Success);
        Assert.Equal("Brann", Assert.Single(outcome.Characters!).Name);

        await using (var context = await factory.CreateDbContextAsync())
        {
            Assert.False(await context.Characters.AnyAsync(c => c.Id == aldric));
            Assert.False(await context.CharacterItems.AnyAsync(r => r.CharacterId == aldric));
            Assert.False(await context.CharacterEquipment.AnyAsync(r => r.CharacterId == aldric));
            Assert.False(await context.CharacterSkills.AnyAsync(r => r.CharacterId == aldric));
            Assert.False(await context.CharacterQuests.AnyAsync(r => r.CharacterId == aldric));
            Assert.False(await context.CharacterCompletedQuests.AnyAsync(r => r.CharacterId == aldric));

            Assert.True(await context.Characters.AnyAsync(c => c.Id == brann));
            Assert.Equal(1, await context.CharacterItems.CountAsync(r => r.CharacterId == brann));
            // O mago nasce com 7 peças (sem mão secundária).
            Assert.Equal(7, await context.CharacterEquipment.CountAsync(r => r.CharacterId == brann));
            Assert.Equal(1, await context.CharacterSkills.CountAsync(r => r.CharacterId == brann));
            Assert.Equal(1, await context.CharacterQuests.CountAsync(r => r.CharacterId == brann));
            Assert.Equal(1, await context.CharacterCompletedQuests.CountAsync(r => r.CharacterId == brann));
        }

        // Apagar de novo: não existe mais.
        Assert.False(await repository.DeleteAsync(aldric, CancellationToken.None));
        Assert.Equal(
            CharacterOutcome.Failed(CharacterRequestKind.Delete, RejectReason.CharacterNotFound),
            await service.DeleteAsync(ana, "Aldric", "Aldric"));
    }

    [Fact]
    public async Task Delete_OtherAccountOrWrongConfirmation_DeletesNothing()
    {
        var factory = await MigratedFactoryAsync();
        var ana = await AddAccountAsync(factory, "conta_ana");
        var outra = await AddAccountAsync(factory, "conta_outra");
        var repository = new EfCharacterRepository(factory);
        var service = new CharacterService(
            repository, new CharacterSaver(repository, TextWriter.Null), TestGameData.Real, "vila-de-tharn", 12, 34, new StringWriter());
        Assert.True((await service.CreateAsync(ana, "Aldric", "dk")).Success);

        Assert.Equal(
            CharacterOutcome.Failed(CharacterRequestKind.Delete, RejectReason.CharacterNotFound),
            await service.DeleteAsync(outra, "Aldric", "Aldric"));
        Assert.Equal(
            CharacterOutcome.Failed(CharacterRequestKind.Delete, RejectReason.DeleteConfirmationMismatch),
            await service.DeleteAsync(ana, "Aldric", "Brann"));

        Assert.Equal("Aldric", (await ReadAsync(factory, "Aldric")).Name);
    }

    [Fact]
    public async Task List_BringsTheVisibleEquipmentOfEachCharacterOfTheAccount()
    {
        var factory = await MigratedFactoryAsync();
        var ana = await AddAccountAsync(factory, "conta_ana");
        var outra = await AddAccountAsync(factory, "conta_outra");
        var repository = new EfCharacterRepository(factory);
        var service = new CharacterService(
            repository, new CharacterSaver(repository, TextWriter.Null), TestGameData.Real, "vila-de-tharn", 12, 34, new StringWriter());
        Assert.True((await service.CreateAsync(ana, "Aldric", "arqueiro")).Success);
        Assert.True((await service.CreateAsync(ana, "Brann", "mago")).Success);
        Assert.True((await service.CreateAsync(outra, "Cora", "dk")).Success);
        var brann = (await ReadAsync(factory, "Brann")).Id;

        // Brann tira tudo menos o cajado e grava um item inexistente no torso.
        Assert.True(await repository.SaveSnapshotAsync(
            new CharacterSnapshot(
                brann,
                "vila-de-tharn",
                12,
                34,
                1,
                0,
                50,
                20,
                DateTimeOffset.UtcNow,
                [],
                [
                    new Valdren.Shared.Items.EquipmentEntry(Valdren.Shared.Data.EquipmentSlot.MainHand, "cajado-de-aprendiz"),
                    new Valdren.Shared.Items.EquipmentEntry(Valdren.Shared.Data.EquipmentSlot.Chest, "item-sumido"),
                ]),
            CancellationToken.None));

        var byAccount = await repository.LoadEquipmentByAccountAsync(ana, CancellationToken.None);
        Assert.Equal(2, byAccount.Count);
        Assert.DoesNotContain((await ReadAsync(factory, "Cora")).Id, byAccount.Keys);

        var outcome = await service.ListAsync(ana);

        Assert.True(outcome.Success);
        Assert.Equal(
            new[]
            {
                new CharacterSummary(
                    "Aldric",
                    "arqueiro",
                    1,
                    "vila-de-tharn",
                    [
                        "arco-de-freixo",
                        "",
                        "capuz-do-batedor",
                        "gibao-do-batedor",
                        "calcas-do-batedor",
                        "luvas-do-batedor",
                        "botas-do-batedor",
                        "capa-do-batedor",
                    ],
                    CharacterLookDefaults.Look),
                new CharacterSummary(
                    "Brann", "mago", 1, "vila-de-tharn", ["cajado-de-aprendiz", "", "", "", "", "", "", ""], CharacterLookDefaults.Look),
            },
            outcome.Characters);
    }

    [Fact]
    public async Task Appearance_IsSavedOnCreateReadOnListAndEnterAndNotTouchedBySnapshots()
    {
        var factory = await MigratedFactoryAsync();
        var ana = await AddAccountAsync(factory, "conta_ana");
        var repository = new EfCharacterRepository(factory);
        var service = new CharacterService(
            repository, new CharacterSaver(repository, TextWriter.Null), TestGameData.Real, "vila-de-tharn", 12, 34, new StringWriter());
        var look = new CharacterLook("feminino", "pele-morena", "penteado-longo", "cabelo-preto");

        Assert.True((await service.CreateAsync(ana, "Aldric", "dk", look)).Success);
        Assert.Equal(
            CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.InvalidAppearance),
            await service.CreateAsync(ana, "Brann", "dk", look with { HairColorId = "Cabelo-Preto" }));

        var saved = await ReadAsync(factory, "Aldric");
        Assert.Equal(
            ("feminino", "pele-morena", "penteado-longo", "cabelo-preto"),
            (saved.GenderId, saved.SkinToneId, saved.HairstyleId, saved.HairColorId));
        Assert.Equal(1, await repository.CountByAccountAsync(ana, CancellationToken.None));

        // A gravação periódica não mexe na aparência.
        Assert.True(await repository.SaveSnapshotAsync(
            new CharacterSnapshot(saved.Id, "vila-de-tharn", 13, 34, 1, 0, 50, 20, DateTimeOffset.UtcNow, [], []),
            CancellationToken.None));

        Assert.Equal(look, Assert.Single((await service.ListAsync(ana)).Characters!).Look);
        Assert.Equal(look, (await service.EnterAsync(ana, "Aldric")).Character!.Look);
        var after = await ReadAsync(factory, "Aldric");
        Assert.Equal(
            ("feminino", "pele-morena", "penteado-longo", "cabelo-preto"),
            (after.GenderId, after.SkinToneId, after.HairstyleId, after.HairColorId));
    }

    [Fact]
    public async Task SavedHpAndMp_AreReadBackOnEnter()
    {
        var factory = await MigratedFactoryAsync();
        var ana = await AddAccountAsync(factory, "conta_ana");
        var repository = new EfCharacterRepository(factory);
        var service = new CharacterService(
            repository, new CharacterSaver(repository, TextWriter.Null), TestGameData.Real, "vila-de-tharn", 12, 34, new StringWriter());
        Assert.True((await service.CreateAsync(ana, "Aldric", "dk")).Success);
        var id = (await ReadAsync(factory, "Aldric")).Id;

        Assert.True(await repository.SaveSnapshotAsync(
            new CharacterSnapshot(id, "vila-de-tharn", 12, 34, 1, 0, 47, 9, DateTimeOffset.UtcNow, [], []), CancellationToken.None));

        var saved = await ReadAsync(factory, "Aldric");
        Assert.Equal((47, 9), (saved.CurrentHp, saved.CurrentMp));
        var outcome = await service.EnterAsync(ana, "Aldric");
        Assert.Equal((47, 9), (outcome.Character!.CurrentHp, outcome.Character.CurrentMp));
    }

    [Fact]
    public async Task Karma_IsSavedAndReadBackOnEnter_AndNewCharacterStartsWithZero()
    {
        var factory = await MigratedFactoryAsync();
        var ana = await AddAccountAsync(factory, "conta_ana");
        var repository = new EfCharacterRepository(factory);
        var service = new CharacterService(
            repository, new CharacterSaver(repository, TextWriter.Null), TestGameData.Real, "vila-de-tharn", 12, 34, new StringWriter());
        Assert.True((await service.CreateAsync(ana, "Aldric", "dk")).Success);
        var created = await ReadAsync(factory, "Aldric");
        Assert.Equal(0, created.Karma);
        Assert.Equal(0, (await service.EnterAsync(ana, "Aldric")).Character!.Karma);

        Assert.True(await repository.SaveSnapshotAsync(
            new CharacterSnapshot(created.Id, "vila-de-tharn", 12, 34, 1, 0, 47, 9, DateTimeOffset.UtcNow, [], [], Karma: 300),
            CancellationToken.None));

        Assert.Equal(300, (await ReadAsync(factory, "Aldric")).Karma);
        Assert.Equal(300, (await service.EnterAsync(ana, "Aldric")).Character!.Karma);

        // Gravação conjunta (troca e loja): o karma de cada cópia vai junto.
        Assert.True((await service.CreateAsync(ana, "Brann", "dk")).Success);
        var brann = (await ReadAsync(factory, "Brann")).Id;
        Assert.True(await repository.SaveSnapshotsAsync(
            [
                new CharacterSnapshot(created.Id, "vila-de-tharn", 12, 34, 1, 0, 47, 9, DateTimeOffset.UtcNow, [], [], Karma: 295),
                new CharacterSnapshot(brann, "vila-de-tharn", 12, 34, 1, 0, 47, 9, DateTimeOffset.UtcNow, [], [], Karma: 100),
            ],
            CancellationToken.None));
        Assert.Equal(295, (await ReadAsync(factory, "Aldric")).Karma);
        Assert.Equal(100, (await ReadAsync(factory, "Brann")).Karma);
    }

    [Fact]
    public async Task CharacterWithoutSavedHpAndMp_LoadsNull()
    {
        var factory = await MigratedFactoryAsync();
        var ana = await AddAccountAsync(factory, "conta_ana");
        var repository = new EfCharacterRepository(factory);
        Assert.True(await repository.TryAddAsync(
            new Character
            {
                AccountId = ana,
                Name = "Velho",
                NormalizedName = "VELHO",
                ClassId = "mago",
                Level = 2,
                ZoneId = "vila-de-tharn",
                CreatedAt = DateTimeOffset.UtcNow,
                LastSeenAt = DateTimeOffset.UtcNow,
            },
            [],
            [],
            [],
            CancellationToken.None));

        var found = await repository.FindByAccountAndNormalizedNameAsync(ana, "VELHO", CancellationToken.None);

        Assert.NotNull(found);
        Assert.Null(found.CurrentHp);
        Assert.Null(found.CurrentMp);
    }

    [Fact]
    public async Task CreateEnterWalkLeaveAndEnterAgain_ReturnsToSameTile()
    {
        var harness = await Harness.CreateAsync(this, [TestZoneOf("zona-de-teste")], "zona-de-teste");
        harness.Accounts["Ana"] = await AddAccountAsync(harness.Factory, "Ana");

        harness.Login(1, "Ana");
        await harness.RunUntilAsync(() => harness.State(1) == HandshakeState.SelectingCharacter);
        harness.Send(1, new CreateCharacterRequest("Aldric", "dk", TestAppearance.Other));
        await harness.RunUntilAsync(() => harness.Sessions.SentTo(1).OfType<CharacterResult>().Any());
        Assert.Equal(
            new CharacterResult(CharacterOperation.Create, true, RejectReason.Unknown),
            harness.Sessions.SentTo(1).OfType<CharacterResult>().Single());

        harness.Send(1, new EnterWorldRequest("aldric"));
        await harness.RunUntilAsync(() => harness.Zone("zona-de-teste").HasSession(1));
        Assert.Contains(new EntitySpawned(1, "Aldric", TestZone.EntryX, TestZone.EntryY), harness.Sessions.SentTo(1));

        // Anda três tiles para leste e sai.
        harness.Send(1, new MoveIntent(Direction.East));
        await harness.RunUntilAsync(() => harness.Zone("zona-de-teste").TryGetEntity(1, out var e) && e.X == TestZone.EntryX + 3);
        harness.Send(1, new MoveIntent(Direction.None));
        harness.Step();
        harness.Drop(1);
        harness.Step();

        // Entra de novo logo em seguida, em outra conexão.
        harness.Login(2, "Ana");
        await harness.RunUntilAsync(() => harness.State(2) == HandshakeState.SelectingCharacter);
        harness.Send(2, new ListCharactersRequest());
        await harness.RunUntilAsync(() => harness.Sessions.SentTo(2).OfType<CharacterList>().Any());
        var listed = Assert.Single(harness.Sessions.SentTo(2).OfType<CharacterList>().Single().Characters);
        Assert.Equal(
            new CharacterSummary(
                "Aldric",
                "dk",
                1,
                "zona-de-teste",
                [
                    "espada-de-desbravador",
                    "escudo-de-tabuas",
                    "elmo-do-recruta",
                    "gibao-do-recruta",
                    "calcas-do-recruta",
                    "luvas-do-recruta",
                    "botas-do-recruta",
                    "capa-do-recruta",
                ],
                TestAppearance.Other),
            listed);

        harness.Send(2, new EnterWorldRequest("Aldric"));
        await harness.RunUntilAsync(() => harness.Zone("zona-de-teste").HasSession(2));

        Assert.True(harness.Zone("zona-de-teste").TryGetEntity(2, out var again));
        Assert.Equal((TestZone.EntryX + 3, TestZone.EntryY), (again.X, again.Y));
        var saved = await ReadAsync(harness.Factory, "Aldric");
        Assert.Equal((TestZone.EntryX + 3, TestZone.EntryY), (saved.X, saved.Y));
        Assert.True(saved.LastSeenAt > saved.CreatedAt);
    }

    [Fact]
    public async Task ChangingZone_SavesNewZoneAndTile()
    {
        var a = OpenZone("a", 7, 2, new ZoneExit(9, 0, 1, 5, "b", 1, 2));
        var b = OpenZone("b", 5, 2);
        var harness = await Harness.CreateAsync(this, [a, b], "a");
        harness.Accounts["Ana"] = await AddAccountAsync(harness.Factory, "Ana");

        harness.Login(1, "Ana");
        await harness.RunUntilAsync(() => harness.State(1) == HandshakeState.SelectingCharacter);
        harness.Send(1, new CreateCharacterRequest("Aldric", "mago", CharacterLookDefaults.Look));
        await harness.RunUntilAsync(() => harness.Sessions.SentTo(1).OfType<CharacterResult>().Any());
        harness.Send(1, new EnterWorldRequest("Aldric"));
        await harness.RunUntilAsync(() => harness.Zone("a").HasSession(1));

        harness.Send(1, new MoveIntent(Direction.East));
        await harness.RunUntilAsync(() => harness.Zone("b").HasSession(1));
        await harness.Saver.FlushAsync(TimeSpan.FromSeconds(10));

        var saved = await ReadAsync(harness.Factory, "Aldric");
        Assert.Equal(("b", 1, 2), (saved.ZoneId, saved.X, saved.Y));
    }

    [Fact]
    public async Task ShutdownSave_SavesEveryCharacterInGame()
    {
        var harness = await Harness.CreateAsync(this, [TestZoneOf("zona-de-teste")], "zona-de-teste");
        foreach (var (session, user, name) in new[] { (1L, "Ana", "Aldric"), (2L, "Bia", "Brann") })
        {
            harness.Accounts[user] = await AddAccountAsync(harness.Factory, user);
            harness.Login(session, user);
            await harness.RunUntilAsync(() => harness.State(session) == HandshakeState.SelectingCharacter);
            harness.Send(session, new CreateCharacterRequest(name, "arqueiro", CharacterLookDefaults.Look));
            await harness.RunUntilAsync(() => harness.Sessions.SentTo(session).OfType<CharacterResult>().Any());
            harness.Send(session, new EnterWorldRequest(name));
            await harness.RunUntilAsync(() => harness.Zone("zona-de-teste").HasSession(session));
        }

        harness.Send(1, new MoveIntent(Direction.South));
        harness.Send(2, new MoveIntent(Direction.East));
        harness.Step();

        // O ciclo parou: só a parada limpa salva.
        var result = await ShutdownSave.RunAsync(harness.GameStep, harness.Saver, TimeSpan.FromSeconds(10));

        Assert.Equal(new ShutdownSaveResult(2, 0, TimeSpan.FromSeconds(10)), result);
        var aldric = await ReadAsync(harness.Factory, "Aldric");
        var brann = await ReadAsync(harness.Factory, "Brann");
        Assert.Equal((TestZone.EntryX, TestZone.EntryY + 1), (aldric.X, aldric.Y));
        Assert.Equal((TestZone.EntryX + 1, TestZone.EntryY), (brann.X, brann.Y));
    }

    private Zone TestZoneOf(string id) => new(id, TestZone.Grid, TestZone.EntryX, TestZone.EntryY, Clock, Sessions, ids: Ids);

    private Zone OpenZone(string id, int entryX, int entryY, params ZoneExit[] exits) =>
        new(id, ZoneGrid.FromRows(Enumerable.Repeat(new string('.', 10), 5).ToArray()), entryX, entryY, Clock, Sessions,
            ids: Ids, exits: exits);

    private FakeClock Clock { get; } = new();

    private RecordingSessionControl Sessions { get; } = new();

    private EntityIdAllocator Ids { get; } = new();

    /// <summary>
    /// Servidor sem rede: fila, handshake, mundo e passo reais, com o serviço
    /// de personagens no banco do teste. As contas são conferidas por um
    /// autenticador que só olha o usuário (o hash já é testado em outro lugar).
    /// </summary>
    private sealed class Harness
    {
        private Harness(
            CharacterPersistenceTests owner,
            IDbContextFactory<ValdrenDbContext> factory,
            CommandQueue commands,
            HandshakeGate gate,
            GameWorld world,
            CharacterSaver saver,
            GameStep step,
            Dictionary<string, long> accounts)
        {
            Owner = owner;
            Factory = factory;
            Commands = commands;
            Gate = gate;
            World = world;
            Saver = saver;
            GameStep = step;
            Accounts = accounts;
        }

        public CharacterPersistenceTests Owner { get; }

        public IDbContextFactory<ValdrenDbContext> Factory { get; }

        public CommandQueue Commands { get; }

        public HandshakeGate Gate { get; }

        public GameWorld World { get; }

        public CharacterSaver Saver { get; }

        public GameStep GameStep { get; }

        public Dictionary<string, long> Accounts { get; }

        public RecordingSessionControl Sessions => Owner.Sessions;

        public static async Task<Harness> CreateAsync(CharacterPersistenceTests owner, Zone[] zones, string startZoneId)
        {
            var factory = await owner.MigratedFactoryAsync();
            var commands = new CommandQueue();
            var accounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var world = new GameWorld(zones, startZoneId, TextWriter.Null);
            world.StartZone.TryGetEntry(out var x, out var y);
            var repository = new EfCharacterRepository(factory);
            var log = TextWriter.Synchronized(new StringWriter());
            var saver = new CharacterSaver(repository, log);
            var service = new CharacterService(repository, saver, TestGameData.Real, startZoneId, x, y, log);
            var gate = new HandshakeGate(
                owner.Clock,
                owner.Sessions,
                new UsernameAuthenticator(commands, accounts),
                new QueuedCharacterRequests(service, commands, log));
            var step = new GameStep(commands, gate, world, saver, owner.Clock, TestGameData.Real, owner.Sessions);
            return new Harness(owner, factory, commands, gate, world, saver, step, accounts);
        }

        public Zone Zone(string id) => World.Zones[id];

        public HandshakeState State(long session) =>
            Gate.TryGetState(session, out var state) ? state : HandshakeState.Closing;

        public void Send(long session, IMessage message) =>
            Assert.True(Commands.TryWrite(IncomingCommand.Received(session, message)));

        public void Login(long session, string username)
        {
            Assert.True(Commands.TryWrite(IncomingCommand.Connected(session)));
            Send(session, new ClientHello(Protocol.Version));
            Send(session, new LoginRequest(username, FakeAccountAuthenticator.GoodPassword));
        }

        public void Drop(long session) =>
            Assert.True(Commands.TryWrite(IncomingCommand.Disconnected(session, "teste")));

        public void Step()
        {
            Owner.Clock.Advance(TimeSpan.FromMilliseconds(StepMs / 5));
            GameStep.Run();
        }

        /// <summary>Roda passos até a condição valer; os pedidos ao banco terminam fora do ciclo.</summary>
        public async Task RunUntilAsync(Func<bool> condition)
        {
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            while (true)
            {
                Step();
                if (condition())
                {
                    return;
                }

                Assert.True(DateTime.UtcNow < deadline, "A condição não foi atingida no prazo.");
                await Task.Delay(5);
            }
        }
    }

    /// <summary>Aceita o login de qualquer usuário cadastrado no dicionário, com o id real da conta.</summary>
    private sealed class UsernameAuthenticator(CommandQueue commands, Dictionary<string, long> accounts) : IAccountAuthenticator
    {
        public void Begin(long sessionId, AccountOperation operation, string username, string password)
        {
            var outcome = accounts.TryGetValue(username, out var id)
                ? AccountOutcome.LoggedIn(id, username)
                : AccountOutcome.Failed(operation, RejectReason.InvalidCredentials);
            commands.TryWrite(IncomingCommand.AccountCompleted(sessionId, outcome));
        }
    }
}
