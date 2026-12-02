using Npgsql;
using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Server.Persistence;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Stats;

namespace Valdren.Tests;

/// <summary>Regras dos personagens com o repositório em memória, sem banco.</summary>
public class CharacterServiceTests
{
    private const string BirthZone = "vila-de-tharn";
    private const int BirthX = 12;
    private const int BirthY = 34;

    private static readonly DateTimeOffset Now = new(2026, 12, 2, 15, 30, 0, TimeSpan.Zero);

    private readonly FakeCharacterRepository _repository = new();
    private readonly StringWriter _log = new();
    private readonly CharacterSaver _saver;
    private readonly CharacterService _service;

    public CharacterServiceTests()
    {
        _saver = new CharacterSaver(_repository, TextWriter.Synchronized(new StringWriter()));
        _service = new CharacterService(_repository, _saver, TestGameData.Real, BirthZone, BirthX, BirthY, _log, () => Now);
    }

    [Fact]
    public async Task Create_NewCharacterStartsAtLevelOneWithZeroExperienceAtBirthPoint()
    {
        Assert.Equal(CharacterOutcome.Created(), await _service.CreateAsync(7, "Aldric", "arqueiro"));

        var character = Assert.Single(_repository.Characters);
        Assert.Equal(7, character.AccountId);
        Assert.Equal("Aldric", character.Name);
        Assert.Equal("ALDRIC", character.NormalizedName);
        Assert.Equal("arqueiro", character.ClassId);
        Assert.Equal(1, character.Level);
        Assert.Equal(0, character.Experience);
        Assert.Equal((BirthZone, BirthX, BirthY), (character.ZoneId, character.X, character.Y));
        Assert.Equal(Now, character.CreatedAt);
        Assert.Equal(Now, character.LastSeenAt);
        Assert.Equal(TimeSpan.Zero, character.CreatedAt.Offset);

        // Nasce cheio: vida e mana máximas do nível 1 do Arqueiro com o
        // equipamento inicial (set do Batedor, +8 de vida), gravadas explicitamente.
        Assert.Equal((98, 40), (character.CurrentHp, character.CurrentMp));
    }

    [Theory]
    [InlineData("dk", 130, 30)]
    [InlineData("arqueiro", 98, 40)]
    [InlineData("mago", 70, 90)]
    [InlineData("healer", 90, 80)]
    public async Task Create_NewCharacterIsBornWithFullHpAndMpOfItsClassAndStartingEquipment(string classId, int hp, int mp)
    {
        Assert.True((await _service.CreateAsync(7, "Aldric", classId)).Success);

        var character = Assert.Single(_repository.Characters);
        Assert.Equal((hp, mp), (character.CurrentHp, character.CurrentMp));
    }

    [Theory]
    [InlineData("dk", "espada-de-desbravador", "escudo-de-tabuas", "elmo", "gibao", "recruta")]
    [InlineData("arqueiro", "arco-de-freixo", null, "capuz", "gibao", "batedor")]
    [InlineData("mago", "cajado-de-aprendiz", null, "capuz", "tunica", "aprendiz")]
    [InlineData("healer", "cetro-do-templo", "escudo-de-tabuas", "capuz", "tunica", "novico")]
    public async Task Create_NewCharacterIsBornWearingTheStartingEquipmentWithEmptyInventory(
        string classId, string weapon, string? offHand, string helmet, string chest, string set)
    {
        Assert.True((await _service.CreateAsync(7, "Aldric", classId)).Success);

        var id = Assert.Single(_repository.Characters).Id;
        var expected = new List<EquipmentEntry> { new(EquipmentSlot.MainHand, weapon) };
        if (offHand is not null)
        {
            expected.Add(new EquipmentEntry(EquipmentSlot.OffHand, offHand));
        }

        // Set do nível 1 da classe (tarefa 8.6), na ordem dos espaços.
        expected.Add(new EquipmentEntry(EquipmentSlot.Helmet, $"{helmet}-do-{set}"));
        expected.Add(new EquipmentEntry(EquipmentSlot.Chest, $"{chest}-do-{set}"));
        expected.Add(new EquipmentEntry(EquipmentSlot.Legs, $"calcas-do-{set}"));
        expected.Add(new EquipmentEntry(EquipmentSlot.Gloves, $"luvas-do-{set}"));
        expected.Add(new EquipmentEntry(EquipmentSlot.Boots, $"botas-do-{set}"));
        expected.Add(new EquipmentEntry(EquipmentSlot.Cloak, $"capa-do-{set}"));
        Assert.Equal(expected, _repository.EquipmentOf(id));
        Assert.Empty(_repository.InventoryOf(id));
    }

    [Fact]
    public async Task Create_ClassWithoutStartingEquipment_IsBornWithNothingEquipped()
    {
        var stats = new CharacterStats(50, 20, 1, 1, 1, 1, 1000, 1, 10, 10);
        var data = new GameData([new ClassData("guerreiro", "Guerreiro", "Papel", "Arma", stats, CharacterStats.Zero)], []);
        var service = new CharacterService(_repository, _saver, data, BirthZone, BirthX, BirthY, _log, () => Now);

        Assert.True((await service.CreateAsync(7, "Aldric", "guerreiro")).Success);

        var character = Assert.Single(_repository.Characters);
        Assert.Empty(_repository.EquipmentOf(character.Id));
        Assert.Equal((50, 20), (character.CurrentHp, character.CurrentMp));
    }

    [Fact]
    public async Task Enter_LoadsTheSavedEquipment()
    {
        await _service.CreateAsync(7, "Aldric", "dk");

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal(
            new EquipmentEntry[]
            {
                new(EquipmentSlot.MainHand, "espada-de-desbravador"),
                new(EquipmentSlot.OffHand, "escudo-de-tabuas"),
                new(EquipmentSlot.Helmet, "elmo-do-recruta"),
                new(EquipmentSlot.Chest, "gibao-do-recruta"),
                new(EquipmentSlot.Legs, "calcas-do-recruta"),
                new(EquipmentSlot.Gloves, "luvas-do-recruta"),
                new(EquipmentSlot.Boots, "botas-do-recruta"),
                new(EquipmentSlot.Cloak, "capa-do-recruta"),
            },
            outcome.Character!.Equipment);
    }

    [Theory]
    [MemberData(nameof(InvalidEquipment))]
    public async Task Enter_InvalidSavedEquipment_IsUnknownAndLoggedWithoutDeletingAnything(EquipmentEntry[] equipment, string problem)
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        _repository.SetEquipment(id, equipment);

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Enter, RejectReason.Unknown), outcome);
        Assert.Contains($"Entrada recusada do personagem {id}: equipamento inválido: {problem}", _log.ToString());
        Assert.Equal(equipment, _repository.EquipmentOf(id));
    }

    public static TheoryData<EquipmentEntry[], string> InvalidEquipment => new()
    {
        { [new EquipmentEntry(EquipmentSlot.Chest, "item-sumido")], "item 'item-sumido' no espaço torso não existe em items.json" },
        { [new EquipmentEntry(EquipmentSlot.Chest, "pedra-com-marca")], "item 'pedra-com-marca' no espaço torso não é equipamento" },
        { [new EquipmentEntry(EquipmentSlot.Helmet, "gibao-de-tharn")], "item 'gibao-de-tharn' no espaço elmo é do espaço torso" },
        { [new EquipmentEntry((EquipmentSlot)8, "gibao-de-tharn")], "espaço 8 fora do intervalo 0 a 7" },
    };

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("nome com espaco")]
    [InlineData("Ana_1")]
    [InlineData("Joao-Silva")]
    [InlineData("Ânia")]
    [InlineData("NomeComMaisDe16Le")]
    public async Task Create_InvalidName_IsRefusedWithoutDatabase(string? name)
    {
        var outcome = await _service.CreateAsync(7, name, "dk");

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.InvalidName), outcome);
        Assert.Empty(_repository.Characters);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("DK")]
    [InlineData("Mago")]
    [InlineData(" dk")]
    [InlineData("guerreiro")]
    public async Task Create_InvalidClass_IsRefused(string? classId)
    {
        var outcome = await _service.CreateAsync(7, "Aldric", classId);

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.InvalidClass), outcome);
        Assert.Empty(_repository.Characters);
    }

    [Theory]
    [InlineData("dk")]
    [InlineData("arqueiro")]
    [InlineData("mago")]
    [InlineData("healer")]
    public async Task Create_EveryClassOfDataFile_IsAccepted(string classId)
    {
        Assert.Equal(CharacterOutcome.Created(), await _service.CreateAsync(7, "Aldric", classId));
        Assert.Equal(classId, Assert.Single(_repository.Characters).ClassId);
    }

    [Fact]
    public async Task Create_ClassesComeFromGameData()
    {
        var stats = new CharacterStats(50, 20, 1, 1, 1, 1, 1000, 1, 10, 10);
        var data = new GameData([new ClassData("guerreiro", "Guerreiro", "Papel", "Arma", stats, CharacterStats.Zero)], []);
        var service = new CharacterService(_repository, _saver, data, BirthZone, BirthX, BirthY, _log, () => Now);

        Assert.Equal(CharacterOutcome.Created(), await service.CreateAsync(7, "Aldric", "guerreiro"));
        Assert.Equal(
            CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.InvalidClass),
            await service.CreateAsync(7, "Brann", "dk"));
    }

    [Fact]
    public async Task Create_FifthCharacterOfAccount_IsRefusedWithLimitReached()
    {
        string[] names = ["Um1", "Dois", "Tres", "Quatro"];
        foreach (var name in names)
        {
            Assert.True((await _service.CreateAsync(7, name, "mago")).Success);
        }

        var fifth = await _service.CreateAsync(7, "Cinco", "mago");

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.CharacterLimitReached), fifth);
        Assert.Equal(4, _repository.Characters.Count);

        // O limite é por conta: outra conta ainda cria.
        Assert.True((await _service.CreateAsync(8, "Cinco", "mago")).Success);
    }

    [Fact]
    public async Task Create_SameNameInOtherCaseOnOtherAccount_IsRefusedWithNameInUse()
    {
        Assert.True((await _service.CreateAsync(7, "Ana", "healer")).Success);

        var second = await _service.CreateAsync(8, "ANA", "dk");

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.NameInUse), second);
        Assert.Single(_repository.Characters);
    }

    [Fact]
    public async Task Create_DatabaseFailure_RespondsUnknownAndLogsWithoutThrowing()
    {
        _repository.FailWith = new NpgsqlException("banco fora do ar");

        var outcome = await _service.CreateAsync(7, "Aldric", "dk");

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.Unknown), outcome);
        Assert.Contains("NpgsqlException", _log.ToString());
    }

    [Fact]
    public async Task List_ReturnsOnlyTheAccountCharactersInCreationOrder()
    {
        await _service.CreateAsync(7, "Brann", "healer");
        await _service.CreateAsync(8, "Outro", "dk");
        await _service.CreateAsync(7, "Aldric", "dk");

        var outcome = await _service.ListAsync(7);

        Assert.True(outcome.Success);
        Assert.Equal(
            new[]
            {
                new CharacterSummary("Brann", "healer", 1, BirthZone),
                new CharacterSummary("Aldric", "dk", 1, BirthZone),
            },
            outcome.Characters);
        Assert.Empty((await _service.ListAsync(99)).Characters!);
    }

    [Fact]
    public async Task Enter_OwnCharacterInAnyCase_LoadsSavedStateAndMarksLastSeen()
    {
        await _service.CreateAsync(7, "Aldric", "dk");

        var outcome = await _service.EnterAsync(7, "aLDRIC");

        Assert.True(outcome.Success);
        var loaded = outcome.Character!;
        Assert.Equal("Aldric", loaded.Name);
        Assert.Equal((BirthZone, BirthX, BirthY, 1, 0L), (loaded.ZoneId, loaded.X, loaded.Y, loaded.Level, loaded.Experience));
        Assert.Equal(Now, Assert.Single(_repository.Characters).LastSeenAt);
    }

    [Theory]
    [InlineData(8L, "Aldric")]
    [InlineData(7L, "Ninguem")]
    [InlineData(7L, null)]
    [InlineData(7L, "x")]
    public async Task Enter_OtherAccountOrMissing_IsCharacterNotFound(long accountId, string? name)
    {
        await _service.CreateAsync(7, "Aldric", "dk");

        var outcome = await _service.EnterAsync(accountId, name);

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Enter, RejectReason.CharacterNotFound), outcome);
    }

    [Fact]
    public async Task Enter_WaitsPendingSaveOfThatCharacterBeforeReading()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.BeforeSave = _ => release.Task;

        _saver.Submit(new CharacterSnapshot(id, "pastos-do-moinho", 40, 41, 1, 0, 55, 12, Now, [], []));
        var entering = _service.EnterAsync(7, "Aldric");
        await Task.Delay(50);
        Assert.False(entering.IsCompleted);

        release.SetResult();
        var outcome = await entering.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(("pastos-do-moinho", 40, 41), (outcome.Character!.ZoneId, outcome.Character.X, outcome.Character.Y));
        Assert.Equal((55, 12), (outcome.Character.CurrentHp, outcome.Character.CurrentMp));
    }

    [Fact]
    public async Task Enter_CharacterBeforeVitalsColumns_LoadsNullHpAndMp()
    {
        await AddRaw("Velho", "dk", level: 3, hp: null, mp: null);

        var outcome = await _service.EnterAsync(7, "Velho");

        Assert.True(outcome.Success);
        Assert.Null(outcome.Character!.CurrentHp);
        Assert.Null(outcome.Character.CurrentMp);
    }

    [Theory]
    [InlineData("guerreiro", 1)]
    [InlineData("dk", 0)]
    [InlineData("dk", 31)]
    public async Task Enter_ClassMissingFromDataOrLevelOutOfRange_IsUnknownAndLogged(string classId, int level)
    {
        await AddRaw("Velho", classId, level, hp: 10, mp: 10);

        var outcome = await _service.EnterAsync(7, "Velho");

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Enter, RejectReason.Unknown), outcome);
        Assert.Contains("Entrada recusada", _log.ToString());
    }

    [Fact]
    public async Task Enter_LoadsTheSavedInventoryAfterPendingSaves()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        InventoryEntry[] inventory = [new(1, "pedra-com-marca", 7), new(4, "espada-de-desbravador", 1)];
        _saver.Submit(new CharacterSnapshot(id, BirthZone, BirthX, BirthY, 1, 0, 120, 30, Now, inventory, []));

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal(inventory, outcome.Character!.Inventory);
    }

    [Fact]
    public async Task Enter_NewCharacter_HasNoLearnedSkill()
    {
        await _service.CreateAsync(7, "Aldric", "dk");

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.Empty(outcome.Character!.LearnedSkills!);
    }

    [Fact]
    public async Task Enter_LoadsLearnedSkillsInOrdinalOrder_AndDropsInvalidOnesWithOneLogLineEach()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        _repository.SetSkills(id, "talho-firme", "golpe-sumido", "seta-de-brasa", "postura-de-muralha");

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal(["postura-de-muralha", "talho-firme"], outcome.Character!.LearnedSkills);
        var log = _log.ToString();
        Assert.Contains($"Skill 'golpe-sumido' do personagem {id} descartada", log);
        Assert.Contains($"Skill 'seta-de-brasa' do personagem {id} descartada", log);
        Assert.Equal(2, log.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length);

        // Nada é apagado na entrada: a próxima gravação troca as linhas.
        Assert.Equal(4, _repository.SkillsOf(id).Count);
    }

    [Fact]
    public async Task Enter_LoadsQuests_DropsUnknownWithLog_AndNormalizesTheProgress()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        _repository.SetQuests(
            id,
            [new Valdren.Shared.Quests.QuestProgressEntry("coelhos-dos-pastos", [7]), new("sumida", [0])],
            "coelhos-dos-pastos",
            "concluida-sumida");

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal(
            [new Valdren.Shared.Quests.QuestProgressEntry("coelhos-dos-pastos", [5])],
            outcome.Character!.ActiveQuests!);
        Assert.Equal(["coelhos-dos-pastos"], outcome.Character.CompletedQuests!);
        var log = _log.ToString();
        Assert.Contains($"Missão ativa 'sumida' do personagem {id} descartada", log);
        Assert.Contains($"Missão concluída 'concluida-sumida' do personagem {id} descartada", log);
        Assert.Equal(2, log.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length);

        // Nada é apagado na entrada: a próxima gravação troca as linhas.
        Assert.Equal(2, _repository.QuestsOf(id).Active.Count);
    }

    [Theory]
    [MemberData(nameof(InvalidInventories))]
    public async Task Enter_InvalidSavedInventory_IsUnknownAndLoggedWithoutDeletingAnything(InventoryEntry[] inventory, string problem)
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        _repository.SetInventory(id, inventory);

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Enter, RejectReason.Unknown), outcome);
        Assert.Contains($"Entrada recusada do personagem {id}: inventário inválido: {problem}", _log.ToString());
        Assert.Equal(inventory, _repository.InventoryOf(id));
    }

    public static TheoryData<InventoryEntry[], string> InvalidInventories => new()
    {
        { [new InventoryEntry(0, "item-sumido", 1)], "item 'item-sumido' no espaço 0 não existe em items.json" },
        { [new InventoryEntry(30, "pedra-com-marca", 1)], "espaço 30 fora do intervalo 0 a 29" },
        { [new InventoryEntry(2, "pedra-com-marca", 1), new InventoryEntry(2, "capa-de-viagem", 1)], "espaço 2 repetido" },
        { [new InventoryEntry(2, "pedra-com-marca", 0)], "quantidade 0 do item 'pedra-com-marca' no espaço 2 fora de 1 a 20" },
        { [new InventoryEntry(2, "pedra-com-marca", 21)], "quantidade 21 do item 'pedra-com-marca' no espaço 2 fora de 1 a 20" },
    };

    /// <summary>Grava um personagem direto no repositório, sem as regras da criação.</summary>
    private async Task AddRaw(string name, string classId, int level, int? hp, int? mp)
    {
        Assert.True(await _repository.TryAddAsync(
            new Character
            {
                AccountId = 7,
                Name = name,
                NormalizedName = name.ToUpperInvariant(),
                ClassId = classId,
                Level = level,
                ZoneId = BirthZone,
                CurrentHp = hp,
                CurrentMp = mp,
                CreatedAt = Now,
                LastSeenAt = Now,
            },
            CancellationToken.None));
    }

    [Fact]
    public async Task QueuedRequests_WriteOutcomeToQueueAndTurnUnexpectedFailureIntoUnknown()
    {
        var commands = new CommandQueue();
        var log = new StringWriter();
        var requests = new QueuedCharacterRequests(_service, commands, log);

        requests.BeginCreate(3, 7, "Aldric", "dk");
        var created = await commands.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(IncomingCommand.CharacterCompleted(3, CharacterOutcome.Created()), created);

        await requests.RunAsync(4, CharacterRequestKind.Enter, () => throw new ArgumentException("segredo"));
        Assert.True(commands.TryRead(out var failed));
        Assert.Equal(4, failed.SessionId);
        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Enter, RejectReason.Unknown), failed.Character);
        Assert.Contains("ArgumentException", log.ToString());
        Assert.DoesNotContain("segredo", log.ToString());
    }
}
