using Npgsql;
using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Server.Persistence;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Appearance;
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
        var service = new CharacterService(_repository, _saver, WarriorOnlyData(), BirthZone, BirthX, BirthY, _log, () => Now);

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
        { [new EquipmentEntry(EquipmentSlot.Chest, "pedra-com-marca")], "item 'pedra-com-marca' no espaço torso não é equipamento" },
        { [new EquipmentEntry(EquipmentSlot.Helmet, "gibao-de-tharn")], "item 'gibao-de-tharn' no espaço elmo é do espaço torso" },
        { [new EquipmentEntry((EquipmentSlot)8, "gibao-de-tharn")], "espaço 8 fora do intervalo 0 a 7" },
    };

    [Fact]
    public async Task Enter_EquipmentItemMissingFromData_IsDroppedWithOneLogLine_WithoutDeletingAnything()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        EquipmentEntry[] saved =
        [
            new(EquipmentSlot.MainHand, "espada-de-desbravador"),
            new(EquipmentSlot.Chest, "item-sumido"),
        ];
        _repository.SetEquipment(id, saved);

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal(
            new EquipmentEntry[] { new(EquipmentSlot.MainHand, "espada-de-desbravador") },
            outcome.Character!.Equipment);
        var log = _log.ToString();
        Assert.Contains(
            $"Item 'item-sumido' do espaço torso do equipamento do personagem {id} descartado: não existe em data/items.json.",
            log);
        Assert.Single(log.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));

        // Nada é apagado na entrada: a próxima gravação troca as linhas.
        Assert.Equal(saved, _repository.EquipmentOf(id));
    }

    [Fact]
    public async Task Enter_EquipmentItemMissingFromData_AndAnotherProblem_IsStillUnknown()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        EquipmentEntry[] saved =
        [
            new(EquipmentSlot.Chest, "item-sumido"),
            new(EquipmentSlot.Helmet, "gibao-de-tharn"),
        ];
        _repository.SetEquipment(id, saved);

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Enter, RejectReason.Unknown), outcome);
        var log = _log.ToString();
        Assert.Contains($"Item 'item-sumido' do espaço torso do equipamento do personagem {id} descartado", log);
        Assert.Contains(
            $"Entrada recusada do personagem {id}: equipamento inválido: item 'gibao-de-tharn' no espaço elmo é do espaço torso",
            log);
        Assert.Equal(saved, _repository.EquipmentOf(id));
    }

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
        var service = new CharacterService(_repository, _saver, WarriorOnlyData(), BirthZone, BirthX, BirthY, _log, () => Now);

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
                new CharacterSummary("Brann", "healer", 1, BirthZone, StartingVisible("cetro-do-templo", "escudo-de-tabuas", "capuz", "tunica", "novico"), DefaultLook),
                new CharacterSummary("Aldric", "dk", 1, BirthZone, StartingVisible("espada-de-desbravador", "escudo-de-tabuas", "elmo", "gibao", "recruta"), DefaultLook),
            },
            outcome.Characters);
        Assert.Empty((await _service.ListAsync(99)).Characters!);
    }

    [Fact]
    public async Task List_NewArcherShowsStartingEquipmentWithEmptyOffHand()
    {
        await _service.CreateAsync(7, "Aldric", "arqueiro");

        var summary = Assert.Single((await _service.ListAsync(7)).Characters!);

        Assert.Equal(StartingVisible("arco-de-freixo", null, "capuz", "gibao", "batedor"), summary.VisibleEquipment);
    }

    [Fact]
    public async Task List_UsesASingleEquipmentQueryForTheWholeAccount()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        await _service.CreateAsync(7, "Brann", "mago");
        await _service.CreateAsync(7, "Cora", "healer");

        await _service.ListAsync(7);

        Assert.Equal(1, _repository.EquipmentByAccountQueries);
        Assert.Equal(0, _repository.EquipmentQueries);
    }

    [Fact]
    public async Task List_InvalidSavedEquipment_ShowsEmptySlotsWithoutFailing()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        _repository.SetEquipment(
            id,
            new EquipmentEntry(EquipmentSlot.MainHand, "item-sumido"),
            new EquipmentEntry(EquipmentSlot.OffHand, "pedra-com-marca"),
            new EquipmentEntry((EquipmentSlot)8, "gibao-de-tharn"),
            new EquipmentEntry(EquipmentSlot.Chest, "gibao-de-tharn"));

        var outcome = await _service.ListAsync(7);

        Assert.True(outcome.Success);
        Assert.Equal(["", "", "", "gibao-de-tharn", "", "", "", ""], Assert.Single(outcome.Characters!).VisibleEquipment);
        Assert.Empty(_log.ToString());
    }

    [Theory]
    [InlineData("Aldric", "Aldric")]
    [InlineData("aldric", "ALDRIC")]
    [InlineData("ALDRIC", "aLdRiC")]
    public async Task Delete_OwnCharacterWithMatchingConfirmation_RemovesItAndReturnsUpdatedList(string name, string confirm)
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        await _service.CreateAsync(7, "Brann", "mago");
        var id = _repository.Characters.Single(c => c.Name == "Aldric").Id;
        _repository.SetInventory(id, new InventoryEntry(0, "pedra-com-marca", 3));
        _repository.SetSkills(id, "talho-firme");

        var outcome = await _service.DeleteAsync(7, name, confirm);

        Assert.True(outcome.Success);
        Assert.Equal(CharacterRequestKind.Delete, outcome.Kind);
        Assert.Equal(RejectReason.Unknown, outcome.Reason);
        Assert.Equal("Brann", Assert.Single(outcome.Characters!).Name);
        Assert.Equal([id], _repository.Deleted);
        Assert.Equal("Brann", Assert.Single(_repository.Characters).Name);
        Assert.Empty(_repository.InventoryOf(id));
        Assert.Empty(_repository.EquipmentOf(id));
        Assert.Empty(_repository.SkillsOf(id));
    }

    [Theory]
    [InlineData(8L, "Aldric")]
    [InlineData(7L, "Ninguem")]
    public async Task Delete_OtherAccountOrMissing_IsCharacterNotFoundAndDeletesNothing(long accountId, string name)
    {
        await _service.CreateAsync(7, "Aldric", "dk");

        var outcome = await _service.DeleteAsync(accountId, name, name);

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Delete, RejectReason.CharacterNotFound), outcome);
        Assert.Empty(_repository.Deleted);
        Assert.Single(_repository.Characters);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("nome com espaco")]
    public async Task Delete_InvalidName_IsCharacterNotFoundWithoutDatabase(string? name)
    {
        _repository.FailWith = new NpgsqlException("não devia consultar");

        var outcome = await _service.DeleteAsync(7, name, name);

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Delete, RejectReason.CharacterNotFound), outcome);
        Assert.Empty(_log.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Aldri")]
    [InlineData("Aldric ")]
    [InlineData("Brann")]
    public async Task Delete_WrongConfirmation_IsMismatchWithoutDatabase(string? confirm)
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        await _service.CreateAsync(7, "Brann", "dk");
        _repository.FailWith = new NpgsqlException("não devia consultar");

        var outcome = await _service.DeleteAsync(7, "Aldric", confirm);

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Delete, RejectReason.DeleteConfirmationMismatch), outcome);
        Assert.Empty(_repository.Deleted);
        Assert.Empty(_log.ToString());
    }

    [Fact]
    public async Task Delete_ConfirmationMismatchComesBeforeNotFound()
    {
        var outcome = await _service.DeleteAsync(7, "Ninguem", "Outro");

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Delete, RejectReason.DeleteConfirmationMismatch), outcome);
    }

    [Fact]
    public async Task Delete_CharacterInTheWorld_IsCharacterInUseAndDeletesNothing()
    {
        var reservations = new CharacterReservations();
        var service = new CharacterService(
            _repository, _saver, TestGameData.Real, BirthZone, BirthX, BirthY, _log, () => Now, reservations);
        await service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        Assert.True(reservations.TryReserve(id));

        var outcome = await service.DeleteAsync(7, "Aldric", "Aldric");

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Delete, RejectReason.CharacterInUse), outcome);
        Assert.Empty(_repository.Deleted);

        // Saiu do mundo: agora apaga.
        reservations.Release(id);
        Assert.True((await service.DeleteAsync(7, "Aldric", "Aldric")).Success);
        Assert.Empty(_repository.Characters);
    }

    [Fact]
    public async Task Delete_WaitsPendingSaveOfThatCharacterBeforeDeleting()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.BeforeSave = _ => release.Task;

        _saver.Submit(new CharacterSnapshot(id, "pastos-do-moinho", 40, 41, 1, 0, 55, 12, Now, [], []));
        var deleting = _service.DeleteAsync(7, "Aldric", "Aldric");
        await Task.Delay(50);
        Assert.False(deleting.IsCompleted);
        Assert.Empty(_repository.Deleted);

        release.SetResult();
        var outcome = await deleting.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.True(outcome.Success);
        Assert.Single(_repository.Saved);
        Assert.Equal([id], _repository.Deleted);
        Assert.Empty(_repository.Characters);
    }

    [Fact]
    public async Task Delete_DatabaseFailure_RespondsUnknownAndLogsWithoutConnectionString()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        _repository.FailWith = new NpgsqlException("banco fora do ar");

        var outcome = await _service.DeleteAsync(7, "Aldric", "Aldric");

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Delete, RejectReason.Unknown), outcome);
        var log = _log.ToString();
        Assert.Contains("Falha no banco ao apagar personagem: NpgsqlException", log);
        Assert.DoesNotContain("Password", log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Host=", log, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task QueuedRequests_BeginDelete_WritesTheOutcomeToTheQueue()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var commands = new CommandQueue();
        var requests = new QueuedCharacterRequests(_service, commands, new StringWriter());

        requests.BeginDelete(3, 7, "Aldric", "aldric");
        var done = await commands.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(3, done.SessionId);
        Assert.True(done.Character!.Success);
        Assert.Equal(CharacterRequestKind.Delete, done.Character.Kind);
        Assert.Empty(done.Character.Characters!);
    }

    /// <summary>
    /// Equipamento visível do set inicial do nível 1, na ordem de
    /// <see cref="EquipmentSlot"/> (todos os itens iniciais têm <c>visual</c>).
    /// </summary>
    private static string[] StartingVisible(string weapon, string? offHand, string helmet, string chest, string set) =>
    [
        weapon,
        offHand ?? "",
        $"{helmet}-do-{set}",
        $"{chest}-do-{set}",
        $"calcas-do-{set}",
        $"luvas-do-{set}",
        $"botas-do-{set}",
        $"capa-do-{set}",
    ];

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
    public async Task Enter_NewCharacter_HasTheStartingSkill()
    {
        await _service.CreateAsync(7, "Aldric", "dk");

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal(["talho-firme"], outcome.Character!.LearnedSkills!);
    }

    [Fact]
    public async Task Enter_WithoutSavedBar_GetsTheDefaultBar_WithTheStartingSkillInSlot0()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        _repository.SetSkills(id, "postura-de-muralha");

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.False(outcome.Character!.HasSavedActionBar);
        Assert.Equal(
            [
                new ActionBarEntry(0, ActionBarSlotKind.Skill, "talho-firme", false),
                new ActionBarEntry(1, ActionBarSlotKind.Skill, "postura-de-muralha", false),
            ],
            outcome.Character.ActionBar);
        Assert.Empty(_log.ToString());
    }

    [Fact]
    public async Task Enter_WithSavedBar_KeepsIt()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        ActionBarEntry[] saved =
        [
            new(5, ActionBarSlotKind.Skill, "talho-firme", true),
            new(12, ActionBarSlotKind.Item, "tonico-de-cicatriz", false),
        ];
        _repository.SetActionBar(id, saved);

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.True(outcome.Character!.HasSavedActionBar);
        Assert.Equal(saved, outcome.Character.ActionBar);
        Assert.Empty(_log.ToString());
    }

    [Fact]
    public async Task Enter_WithSavedBar_DropsEachInvalidEntryWithOneLogLine_WithoutDeletingIt()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        _repository.SetActionBar(
            id,
            new ActionBarEntry(0, ActionBarSlotKind.Skill, "talho-firme", false),
            new ActionBarEntry(30, ActionBarSlotKind.Item, "tonico-de-cicatriz", false),
            new ActionBarEntry(1, ActionBarSlotKind.Skill, "seta-de-brasa", false),
            new ActionBarEntry(2, ActionBarSlotKind.Skill, "postura-de-muralha", false),
            new ActionBarEntry(3, ActionBarSlotKind.Item, "espada-de-desbravador", false),
            new ActionBarEntry(4, ActionBarSlotKind.Skill, "talho-firme", false),
            new ActionBarEntry(5, (ActionBarSlotKind)9, "x", false));

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.True(outcome.Character!.HasSavedActionBar);
        Assert.Equal([new ActionBarEntry(0, ActionBarSlotKind.Skill, "talho-firme", false)], outcome.Character.ActionBar);
        var lines = _log.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(6, lines.Length);
        Assert.All(lines, l => Assert.Contains($"da barra de ação do personagem {id}", l));
        Assert.Contains(lines, l => l.Contains("espaço fora de 0 a 23", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("skill de outra classe", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("skill não aprendida", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("item não é consumível", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("skill ou item repetido na barra", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("tipo inválido", StringComparison.Ordinal));

        // Nada é apagado na entrada: a próxima gravação troca as linhas.
        Assert.Equal(7, _repository.ActionBarOf(id).Count);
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
        { [new InventoryEntry(30, "pedra-com-marca", 1)], "espaço 30 fora do intervalo 0 a 29" },
        { [new InventoryEntry(2, "pedra-com-marca", 1), new InventoryEntry(2, "capa-de-viagem", 1)], "espaço 2 repetido" },
        { [new InventoryEntry(2, "pedra-com-marca", 0)], "quantidade 0 do item 'pedra-com-marca' no espaço 2 fora de 1 a 20" },
        { [new InventoryEntry(2, "pedra-com-marca", 21)], "quantidade 21 do item 'pedra-com-marca' no espaço 2 fora de 1 a 20" },
    };

    [Fact]
    public async Task Enter_InventoryItemMissingFromData_IsDroppedWithOneLogLine_WithoutDeletingAnything()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        InventoryEntry[] saved = [new(0, "item-sumido", 1), new(1, "pedra-com-marca", 1)];
        _repository.SetInventory(id, saved);

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal([new InventoryEntry(1, "pedra-com-marca", 1)], outcome.Character!.Inventory);
        var log = _log.ToString();
        Assert.Contains(
            $"Item 'item-sumido' do espaço 0 do inventário do personagem {id} descartado: não existe em data/items.json.",
            log);
        Assert.Single(log.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));

        // Nada é apagado na entrada: a próxima gravação troca as linhas.
        Assert.Equal(saved, _repository.InventoryOf(id));
    }

    [Fact]
    public async Task Enter_InventoryItemMissingFromData_AndAnotherProblem_IsStillUnknown()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        InventoryEntry[] saved = [new(0, "item-sumido", 1), new(2, "pedra-com-marca", 0)];
        _repository.SetInventory(id, saved);

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Enter, RejectReason.Unknown), outcome);
        var log = _log.ToString();
        Assert.Contains($"Item 'item-sumido' do espaço 0 do inventário do personagem {id} descartado", log);
        Assert.Contains(
            $"Entrada recusada do personagem {id}: inventário inválido: quantidade 0 do item 'pedra-com-marca' no espaço 2 fora de 1 a 20",
            log);
        Assert.Equal(saved, _repository.InventoryOf(id));
    }

    [Fact]
    public async Task Enter_CollectProgress_IsRecalculatedFromTheFilteredInventory()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        _repository.SetInventory(id, [new(0, "item-sumido", 3), new(1, "erva-de-cicatriz", 2)]);
        _repository.SetQuests(
            id,
            [new Valdren.Shared.Quests.QuestProgressEntry("erva-para-o-templo", [4])],
            "chegada-a-tharn",
            "coelhos-dos-pastos");

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal([new InventoryEntry(1, "erva-de-cicatriz", 2)], outcome.Character!.Inventory);
        Assert.Equal(
            [new Valdren.Shared.Quests.QuestProgressEntry("erva-para-o-templo", [2])],
            outcome.Character.ActiveQuests!);
    }

    // Missão inicial e primeiro acesso (#223)

    private CharacterService ServiceWithStartingQuest(string? questId) =>
        new(_repository, _saver, TestGameData.Real, BirthZone, BirthX, BirthY, _log, () => Now, startingQuestId: questId);

    [Fact]
    public async Task Create_WithStartingQuest_SavesItActiveWithZeroProgressAndNothingCompleted()
    {
        var service = ServiceWithStartingQuest("chegada-a-tharn");

        Assert.Equal(CharacterOutcome.Created(), await service.CreateAsync(7, "Aldric", "dk"));

        var character = Assert.Single(_repository.Characters);
        Assert.Equal((BirthZone, BirthX, BirthY), (character.ZoneId, character.X, character.Y));
        var quests = _repository.QuestsOf(character.Id);
        Assert.Equal([new Valdren.Shared.Quests.QuestProgressEntry("chegada-a-tharn", [0, 0])], quests.Active);
        Assert.Empty(quests.Completed);
        Assert.Equal(string.Empty, _log.ToString());
    }

    [Fact]
    public async Task Create_WithoutStartingQuest_HasNoQuest()
    {
        Assert.True((await _service.CreateAsync(7, "Aldric", "dk")).Success);

        var quests = _repository.QuestsOf(Assert.Single(_repository.Characters).Id);
        Assert.Empty(quests.Active);
        Assert.Empty(quests.Completed);
    }

    [Fact]
    public async Task Create_WithUnknownStartingQuest_CreatesWithoutQuestAndLogs()
    {
        var service = ServiceWithStartingQuest("missao-que-nao-existe");

        Assert.Equal(CharacterOutcome.Created(), await service.CreateAsync(7, "Aldric", "dk"));

        var quests = _repository.QuestsOf(Assert.Single(_repository.Characters).Id);
        Assert.Empty(quests.Active);
        var line = Assert.Single(_log.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("'missao-que-nao-existe'", line);
    }

    [Fact]
    public async Task Create_NameInUse_WithStartingQuest_SavesNothing()
    {
        var service = ServiceWithStartingQuest("chegada-a-tharn");
        Assert.True((await service.CreateAsync(7, "Aldric", "dk")).Success);
        var first = Assert.Single(_repository.Characters).Id;

        Assert.Equal(
            CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.NameInUse),
            await service.CreateAsync(8, "ALDRIC", "mago"));

        Assert.Equal(first, Assert.Single(_repository.Characters).Id);
    }

    [Fact]
    public async Task Enter_FirstAccess_LoadsTheStartingQuestAndTheBirthPosition()
    {
        var service = ServiceWithStartingQuest("chegada-a-tharn");
        await service.CreateAsync(7, "Aldric", "dk");

        var outcome = await service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal((BirthZone, BirthX, BirthY), (outcome.Character!.ZoneId, outcome.Character.X, outcome.Character.Y));
        Assert.Equal(
            [new Valdren.Shared.Quests.QuestProgressEntry("chegada-a-tharn", [0, 0])],
            outcome.Character.ActiveQuests!);
        Assert.Empty(outcome.Character.CompletedQuests!);
    }

    [Fact]
    public async Task Enter_SecondAccess_UsesTheSavedPositionNotTheBirthPoint()
    {
        var service = ServiceWithStartingQuest("chegada-a-tharn");
        await service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        Assert.True(await _repository.SaveSnapshotAsync(
            new CharacterSnapshot(
                id, "pastos-do-moinho", 5, 6, 1, 0, 100, 20, Now, [], [], null,
                [new Valdren.Shared.Quests.QuestProgressEntry("chegada-a-tharn", [1, 0])], []),
            CancellationToken.None));

        var outcome = await service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal(("pastos-do-moinho", 5, 6), (outcome.Character!.ZoneId, outcome.Character.X, outcome.Character.Y));
        Assert.Equal(
            [new Valdren.Shared.Quests.QuestProgressEntry("chegada-a-tharn", [1, 0])],
            outcome.Character.ActiveQuests!);
    }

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

    private static readonly CharacterLook DefaultLook = CharacterLookDefaults.Look;

    /// <summary>Só a classe guerreiro, sem equipamento inicial, com a aparência real.</summary>
    private static GameData WarriorOnlyData()
    {
        var stats = new CharacterStats(50, 20, 1, 1, 1, 1, 1000, 1, 10, 10);
        return new GameData(
            [new ClassData("guerreiro", "Guerreiro", "Papel", "Arma", stats, CharacterStats.Zero)],
            [],
            appearance: TestGameData.Real.Appearance);
    }

    [Fact]
    public async Task Create_ValidAppearance_SavesTheFourIds()
    {
        var look = new CharacterLook("feminino", "pele-escura", "penteado-cacheado", "cabelo-ruivo");

        Assert.Equal(CharacterOutcome.Created(), await _service.CreateAsync(7, "Aldric", "dk", look));

        var character = Assert.Single(_repository.Characters);
        Assert.Equal(
            ("feminino", "pele-escura", "penteado-cacheado", "cabelo-ruivo"),
            (character.GenderId, character.SkinToneId, character.HairstyleId, character.HairColorId));
    }

    [Theory]
    [MemberData(nameof(InvalidLooks))]
    public async Task Create_InvalidAppearance_IsRefusedWithoutDatabase(CharacterLook? look)
    {
        _repository.FailWith = new NpgsqlException("não devia consultar");

        var outcome = await _service.CreateAsync(7, "Aldric", "dk", look);

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.InvalidAppearance), outcome);
        _repository.FailWith = null;
        Assert.Empty(_repository.Characters);
        Assert.Empty(_log.ToString());
    }

    public static TheoryData<CharacterLook?> InvalidLooks => new()
    {
        null,
        new CharacterLook(null!, "pele-clara", "penteado-liso", "cabelo-castanho"),
        new CharacterLook("masculino", "pele-clara", "penteado-liso", null!),
        new CharacterLook("masculino", "pele-sumida", "penteado-liso", "cabelo-castanho"),
        new CharacterLook("masculino", "pele-clara", "", "cabelo-castanho"),
        new CharacterLook("pele-clara", "masculino", "penteado-liso", "cabelo-castanho"),
        new CharacterLook("masculino", "pele-clara", "cabelo-castanho", "penteado-liso"),
        new CharacterLook("Masculino", "pele-clara", "penteado-liso", "cabelo-castanho"),
        new CharacterLook("masculino", "PELE-CLARA", "penteado-liso", "cabelo-castanho"),
        new CharacterLook("masculino", "pele-clara", "penteado-liso", "male"),
    };

    [Fact]
    public async Task Create_AppearanceIsCheckedAfterClassAndBeforeTheLimit()
    {
        Assert.Equal(
            CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.InvalidClass),
            await _service.CreateAsync(7, "Aldric", "DK", null));

        foreach (var name in new[] { "Um1", "Dois", "Tres", "Quatro" })
        {
            Assert.True((await _service.CreateAsync(7, name, "mago")).Success);
        }

        Assert.Equal(
            CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.InvalidAppearance),
            await _service.CreateAsync(7, "Cinco", "mago", null));
    }

    [Fact]
    public async Task Create_GameDataWithoutAppearance_RefusesEveryLook()
    {
        var stats = new CharacterStats(50, 20, 1, 1, 1, 1, 1000, 1, 10, 10);
        var data = new GameData([new ClassData("guerreiro", "Guerreiro", "Papel", "Arma", stats, CharacterStats.Zero)], []);
        var service = new CharacterService(_repository, _saver, data, BirthZone, BirthX, BirthY, _log, () => Now);

        Assert.Equal(
            CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.InvalidAppearance),
            await service.CreateAsync(7, "Aldric", "guerreiro"));
    }

    [Fact]
    public async Task List_EachSummaryCarriesTheLookOfItsCharacter()
    {
        var other = new CharacterLook("feminino", "pele-oliva", "penteado-chanel", "cabelo-loiro");
        await _service.CreateAsync(7, "Aldric", "dk");
        await _service.CreateAsync(7, "Brann", "mago", other);

        var summaries = (await _service.ListAsync(7)).Characters!;

        Assert.Equal([DefaultLook, other], summaries.Select(s => s.Look));
        Assert.Empty(_log.ToString());
    }

    [Fact]
    public async Task Enter_LoadsTheSavedLook()
    {
        var look = new CharacterLook("feminino", "pele-morena", "penteado-pajem", "cabelo-grisalho");
        await _service.CreateAsync(7, "Aldric", "dk", look);

        var outcome = await _service.EnterAsync(7, "Aldric");

        Assert.True(outcome.Success);
        Assert.Equal(look, outcome.Character!.Look);
    }

    [Fact]
    public async Task ListAndEnter_IdMissingFromData_BecomesTheDefaultWithOneLogLineEach_WithoutRewritingTheDatabase()
    {
        await _service.CreateAsync(7, "Aldric", "dk");
        var id = Assert.Single(_repository.Characters).Id;
        _repository.SetLook(id, "feminino", "pele-sumida", "penteado-chanel", "cabelo-azul");
        var expected = new CharacterLook("feminino", "pele-clara", "penteado-chanel", "cabelo-castanho");

        var listed = await _service.ListAsync(7);

        Assert.True(listed.Success);
        Assert.Equal(expected, Assert.Single(listed.Characters!).Look);
        var log = _log.ToString();
        Assert.Contains($"Aparência 'pele-sumida' do personagem {id} trocada pelo padrão: ", log);
        Assert.Contains($"Aparência 'cabelo-azul' do personagem {id} trocada pelo padrão: ", log);
        Assert.Equal(2, log.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length);

        var entered = await _service.EnterAsync(7, "Aldric");

        Assert.True(entered.Success);
        Assert.Equal(expected, entered.Character!.Look);
        Assert.Equal(4, _log.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length);

        // O banco não é reescrito: os ids salvos continuam lá.
        var saved = Assert.Single(_repository.Characters);
        Assert.Equal(("pele-sumida", "cabelo-azul"), (saved.SkinToneId, saved.HairColorId));
    }

    [Fact]
    public async Task QueuedRequests_BeginCreate_PassesTheLook()
    {
        var commands = new CommandQueue();
        var requests = new QueuedCharacterRequests(_service, commands, new StringWriter());

        requests.BeginCreate(3, 7, "Aldric", "dk", TestAppearance.Other);
        var created = await commands.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));

        Assert.True(created.Character!.Success);
        Assert.Equal("feminino", Assert.Single(_repository.Characters).GenderId);

        requests.BeginCreate(3, 7, "Brann", "dk", null);
        var refused = await commands.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.InvalidAppearance), refused.Character);
    }

    [Fact]
    public async Task QueuedRequests_WriteOutcomeToQueueAndTurnUnexpectedFailureIntoUnknown()
    {
        var commands = new CommandQueue();
        var log = new StringWriter();
        var requests = new QueuedCharacterRequests(_service, commands, log);

        requests.BeginCreate(3, 7, "Aldric", "dk", DefaultLook);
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
