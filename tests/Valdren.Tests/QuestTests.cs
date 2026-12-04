using Valdren.Server;
using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Missões na zona e no passo do ciclo, sem rede nem banco (ver
/// <c>docs/tecnico/missoes.md</c>), com as missões de teste de
/// <c>GameData/missoes-de-teste/</c>. Zona aberta de 80×20: o contratante em
/// (17, 10), o vigia em (14, 10), um rato em (20, 10), o chefe em (20, 13),
/// a carta de coleta em (17, 13) e o marco (raio 1) em (30, 10).
/// </summary>
public class QuestTests
{
    private const string ZoneId = "zona-de-missoes";
    private const string Stone = "pedra-com-marca";
    private const string Letter = "carta-do-comprador";
    private const string Sword = "espada-de-desbravador";
    private const string Shield = "escudo-de-tabuas";
    private const string Cloak = "capa-de-viagem";
    private const int Tick = 50;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly EntityIdAllocator _ids = new();

    private static ZonePoint[] Points { get; } =
    [
        new(1, 1, ZonePointType.Entry, null),
        new(17, 10, ZonePointType.Npc, "contratante-de-teste"),
        new(14, 10, ZonePointType.Npc, "vigia-de-teste"),
        new(20, 10, ZonePointType.Monster, "rato-de-teste"),
        new(20, 13, ZonePointType.Monster, "chefe-de-teste"),
        new(17, 13, ZonePointType.Gather, Letter, RespawnSeconds: 30),
        new(30, 10, ZonePointType.Local, "marco-de-teste", Radius: 1),
    ];

    /// <summary>Os pontos de <see cref="Points"/> com o quadro de avisos de teste em (20, 7).</summary>
    private static ZonePoint[] PointsWithBoard { get; } =
        [.. Points, new(20, 7, ZonePointType.Npc, "quadro-de-teste")];

    private Zone CreateZone(int dropRoll = 10, string id = ZoneId, ZonePoint[]? points = null, GameData? data = null) =>
        Zone.FromMap(
            id,
            MonsterTestWorld.Map(MonsterTestWorld.Open(80, 20), points ?? Points),
            _clock,
            _sessions,
            ids: _ids,
            random: new FixedCombatRandom(dropRoll),
            gameData: data ?? TestQuests.Data,
            behaviorRandom: new FixedCombatRandom(0));

    /// <summary>Um DK com missões e inventário próprios (as mesmas instâncias ficam com o teste).</summary>
    private static (PlayerCombatant Combat, QuestLog Log, Inventory Inventory) Player(int level = 1, QuestLog? log = null)
    {
        Assert.True(TestQuests.Data.TryGetClass("dk", out var cls));
        var stats = StatCalculator.Compute(cls, level);
        var quests = log ?? new QuestLog();
        var inventory = new Inventory(TestQuests.Data);
        return (
            new PlayerCombatant(level, stats, Vitals.FromStats(stats), cls.BasicAttack, cls.Id, Quests: quests, Inventory: inventory),
            quests,
            inventory);
    }

    private static int Npc(Zone zone, string npcId) =>
        zone.NpcEntityIds.Single(id => zone.TryGetNpcId(id, out var found) && found == npcId);

    private static int Giver(Zone zone) => Npc(zone, "contratante-de-teste");

    private static int Watcher(Zone zone) => Npc(zone, "vigia-de-teste");

    private static int MonsterOf(Zone zone, string monsterId) =>
        zone.MonsterIds.Single(id => zone.TryGetMonster(id, out var info) && info.MonsterId == monsterId);

    private T[] Sent<T>(long sessionId) => _sessions.SentTo(sessionId).OfType<T>().ToArray();

    private void Advance(Zone zone, int milliseconds = Tick)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        zone.Step();
    }

    /// <summary>
    /// Abate o monstro de ponto com o DK da sessão (adjacente). Espera antes o
    /// intervalo do ataque (1500 ms) e o reaparecimento (1000 ms), sem chegar à
    /// pausa de vagar (2000 ms desde o surgimento), para o monstro estar no ponto.
    /// </summary>
    private void Kill(Zone zone, long sessionId, string monsterId)
    {
        Advance(zone, 1500);
        var monster = MonsterOf(zone, monsterId);
        zone.SetTarget(sessionId, monster);
        Advance(zone);
        Assert.False(zone.TryGetMonster(monster, out _));
    }

    private static IReadOnlyList<int> Progress(QuestLog log, string questId)
    {
        Assert.True(log.TryGetProgress(questId, out var progress));
        return progress;
    }

    /// <summary>Abre o diálogo com o NPC e escolhe a escolha visível com o texto dado.</summary>
    private void Choose(Zone zone, long sessionId, int npc, string text)
    {
        zone.Interact(sessionId, npc);
        var shown = Sent<DialogShown>(sessionId)[^1];
        var index = Array.IndexOf(shown.Choices, text);
        Assert.True(index >= 0, $"A escolha '{text}' não está visível: {string.Join(" | ", shown.Choices)}");
        zone.ChooseDialogOption(sessionId, index);
    }

    // Aceitar

    [Fact]
    public void Accept_ByDialog_StartsTheQuestClosesTheDialogAndAsksForASave()
    {
        var zone = CreateZone();
        var (combat, log, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        var giver = Giver(zone);
        _sessions.Sends.Clear();

        zone.Interact(1, giver);
        var choices = Sent<DialogShown>(1).Single().Choices;
        Assert.Equal(
            ["Aceitar falar.", "Aceitar derrotar.", "Aceitar coletar.", "Aceitar ir até.", "Aceitar carta.", "Até logo."],
            choices);
        _sessions.Sends.Clear();

        zone.ChooseDialogOption(1, Array.IndexOf(choices, "Aceitar derrotar."));

        Assert.Equal(
            new IServerMessage[] { new QuestAccepted("teste-derrotar", [0]), new DialogClosed(giver) },
            _sessions.SentTo(1));
        Assert.Equal([0], Progress(log, "teste-derrotar"));
        Assert.False(zone.TryGetOpenDialog(1, out _));
        Assert.Empty(zone.QuestSaveSessions);

        Advance(zone);
        Assert.Equal([1L], zone.QuestSaveSessions);
        Advance(zone);
        Assert.Empty(zone.QuestSaveSessions);
    }

    [Fact]
    public void Accept_Refused_SendsTheReasonAndKeepsTheDialogOpen()
    {
        var zone = CreateZone();
        var (combat, log, _) = Player();
        zone.JoinAt(1, "Ana", 16, 10, combat);
        var giver = Giver(zone);
        zone.Interact(1, giver);
        _sessions.Sends.Clear();

        Assert.False(zone.AcceptQuest(1, giver, "teste-chefe"));
        Assert.False(zone.AcceptQuest(1, giver, "sumida"));
        Assert.False(zone.AcceptQuest(1, Watcher(zone), "teste-falar"));
        Assert.False(zone.AcceptQuest(1, 9999, "teste-falar"));

        Assert.Equal(
            new IServerMessage[]
            {
                new QuestRejected("teste-chefe", QuestRejectReason.LevelTooLow),
                new QuestRejected("sumida", QuestRejectReason.UnknownQuest),
                new QuestRejected("teste-falar", QuestRejectReason.WrongNpc),
                new QuestRejected("teste-falar", QuestRejectReason.OutOfRange),
            },
            _sessions.SentTo(1));
        Assert.True(zone.TryGetOpenDialog(1, out _));
        Assert.Equal(0, log.ActiveCount);
    }

    [Fact]
    public void Accept_FarFromTheNpc_IsOutOfRange()
    {
        var zone = CreateZone();
        var (combat, _, _) = Player();
        zone.JoinAt(1, "Ana", 25, 10, combat);

        Assert.False(zone.AcceptQuest(1, Giver(zone), "teste-derrotar"));

        Assert.Equal(new QuestRejected("teste-derrotar", QuestRejectReason.OutOfRange), Sent<QuestRejected>(1).Single());
    }

    [Fact]
    public void Accept_WithTwentyActive_IsTooManyActive()
    {
        var zone = CreateZone();
        var log = new QuestLog(Enumerable.Range(0, QuestRules.MaxActive).Select(i => new QuestProgressEntry($"outra-{i}", [0])));
        var (combat, _, _) = Player(log: log);
        zone.JoinAt(1, "Ana", 19, 10, combat);

        Assert.False(zone.AcceptQuest(1, Giver(zone), "teste-derrotar"));

        Assert.Equal(new QuestRejected("teste-derrotar", QuestRejectReason.TooManyActive), Sent<QuestRejected>(1).Single());
        Assert.Equal(20, log.ActiveCount);
    }

    [Fact]
    public void Accept_Prerequisite_IsRequiredAndTheChoiceAppearsOnlyAfterIt()
    {
        var zone = CreateZone();
        var (combat, log, _) = Player(level: 2);
        zone.JoinAt(1, "Ana", 19, 10, combat);
        var giver = Giver(zone);

        Assert.False(zone.AcceptQuest(1, giver, "teste-chefe"));
        Assert.Equal(QuestRejectReason.MissingPrerequisite, Sent<QuestRejected>(1).Single().Reason);
        zone.Interact(1, giver);
        Assert.DoesNotContain("Aceitar chefe.", Sent<DialogShown>(1)[^1].Choices);

        log.Start("teste-derrotar", [2]);
        log.Complete("teste-derrotar");
        zone.Interact(1, giver);
        Assert.Contains("Aceitar chefe.", Sent<DialogShown>(1)[^1].Choices);
        Assert.True(zone.AcceptQuest(1, giver, "teste-chefe"));
    }

    [Fact]
    public void Accept_DeadPlayerOrOutsideTheZone_IsIgnored()
    {
        var zone = CreateZone();
        var (combat, log, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        combat.Vitals.TakeDamage(10000);

        Assert.False(zone.AcceptQuest(1, Giver(zone), "teste-derrotar"));
        Assert.False(zone.AcceptQuest(2, Giver(zone), "teste-derrotar"));

        Assert.Empty(Sent<QuestRejected>(1));
        Assert.Empty(Sent<QuestAccepted>(1));
        Assert.Equal(0, log.ActiveCount);
    }

    // Tipos de objetivo

    [Fact]
    public void Talk_AdvancesWhenTheConversationOpens_AndDeliverAppearsAtOnce()
    {
        var zone = CreateZone();
        var (combat, log, _) = Player();
        zone.JoinAt(1, "Ana", 15, 10, combat);
        var giver = Giver(zone);
        Assert.True(zone.AcceptQuest(1, giver, "teste-falar"));
        _sessions.Sends.Clear();

        zone.Interact(1, Watcher(zone));

        var sent = _sessions.SentTo(1);
        Assert.Equal(new QuestProgress("teste-falar", 0, 1), sent[0]);
        Assert.Equal(["Até logo."], Assert.IsType<DialogShown>(sent[^1]).Choices);
        Assert.Equal([1], Progress(log, "teste-falar"));

        // Falar de novo não avança mais.
        _sessions.Sends.Clear();
        zone.Interact(1, Watcher(zone));
        Assert.Empty(Sent<QuestProgress>(1));

        Choose(zone, 1, giver, "Entregar falar.");
        Assert.Contains(new QuestCompleted("teste-falar"), _sessions.SentTo(1));
        Assert.True(log.IsCompleted("teste-falar"));
        Assert.False(log.IsActive("teste-falar"));
    }

    [Fact]
    public void Defeat_CountsKillsOfThatMonsterForTheKillRecipient()
    {
        var zone = CreateZone();
        var (combat, log, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        Assert.True(zone.AcceptQuest(1, Giver(zone), "teste-derrotar"));
        _sessions.Sends.Clear();

        Kill(zone, 1, "rato-de-teste");
        Assert.Equal([new QuestProgress("teste-derrotar", 0, 1)], Sent<QuestProgress>(1));

        Kill(zone, 1, "rato-de-teste");
        Assert.Equal(
            [new QuestProgress("teste-derrotar", 0, 1), new QuestProgress("teste-derrotar", 0, 2)],
            Sent<QuestProgress>(1));

        // Completo: não passa da quantidade.
        Kill(zone, 1, "rato-de-teste");
        Assert.Equal(2, Sent<QuestProgress>(1).Length);
        Assert.Equal([2], Progress(log, "teste-derrotar"));
    }

    [Fact]
    public void Defeat_OtherPlayerKill_DoesNotCount()
    {
        var zone = CreateZone();
        var (ana, anaLog, _) = Player();
        var (bia, _, _) = Player();
        zone.JoinAt(1, "Ana", 18, 10, ana);
        zone.JoinAt(2, "Bia", 19, 10, bia);
        Assert.True(zone.AcceptQuest(1, Giver(zone), "teste-derrotar"));

        Kill(zone, 2, "rato-de-teste");

        Assert.Empty(Sent<QuestProgress>(1));
        Assert.Equal([0], Progress(anaLog, "teste-derrotar"));
    }

    [Fact]
    public void Boss_CountsOneKillOfTheBoss()
    {
        var zone = CreateZone();
        var log = new QuestLog(completed: ["teste-derrotar"]);
        var (combat, _, _) = Player(level: 2, log: log);
        zone.JoinAt(1, "Ana", 19, 12, combat);
        Assert.True(zone.AcceptQuest(1, Giver(zone), "teste-chefe"));

        Kill(zone, 1, "chefe-de-teste");

        Assert.Equal([new QuestProgress("teste-chefe", 0, 1)], Sent<QuestProgress>(1));
        Assert.Equal([1], Progress(log, "teste-chefe"));
    }

    /// <summary>
    /// Crédito do <c>chefe</c> para todos da tabela de dano (tarefa 8.7): dois
    /// jogadores sem grupo batem no chefe de teste (com mais vida e
    /// defensivo, para não fugir); só quem mais bateu recebe o abate, mas os
    /// dois avançam o <c>chefe</c>, uma vez cada.
    /// </summary>
    [Fact]
    public void Boss_CreditsEveryoneInTheDamageTable_WithoutAGroup()
    {
        var data = new GameData(
            TestQuests.Data.Classes,
            TestQuests.Data.Monsters.Select(m => m.Id == "chefe-de-teste"
                ? m with { Behavior = MonsterBehavior.Defensive, Level1 = m.Level1! with { MaxHp = 60 } }
                : m),
            TestQuests.Data.Levels,
            TestQuests.Data.Skills,
            TestQuests.Data.Items,
            TestQuests.Data.Dialogs,
            TestQuests.Data.Npcs,
            TestQuests.Data.Quests);
        var zone = CreateZone(data: data);
        var (ana, anaLog, _) = Player(
            level: 2, log: new QuestLog([new QuestProgressEntry("teste-chefe", [0])], completed: ["teste-derrotar"]));
        var (bia, biaLog, _) = Player(
            level: 2, log: new QuestLog([new QuestProgressEntry("teste-chefe", [0])], completed: ["teste-derrotar"]));
        zone.JoinAt(1, "Ana", 19, 12, ana);
        zone.JoinAt(2, "Bia", 21, 12, bia);

        Advance(zone, 1500);
        var boss = MonsterOf(zone, "chefe-de-teste");
        zone.SetTarget(1, boss);
        zone.SetTarget(2, boss);
        var kills = new List<MonsterKill>();
        for (var t = 0; t < 30000 && zone.TryGetMonster(boss, out _); t += Tick)
        {
            Advance(zone);
            kills.AddRange(zone.Kills);
        }

        Assert.False(zone.TryGetMonster(boss, out _));
        Assert.Equal([1L], kills.Select(k => k.SessionId));
        Assert.Equal([new QuestProgress("teste-chefe", 0, 1)], Sent<QuestProgress>(1));
        Assert.Equal([new QuestProgress("teste-chefe", 0, 1)], Sent<QuestProgress>(2));
        Assert.Equal([1], Progress(anaLog, "teste-chefe"));
        Assert.Equal([1], Progress(biaLog, "teste-chefe"));
    }

    [Fact]
    public void GoTo_AdvancesWhenThePlayerWalksIntoTheRadius()
    {
        var zone = CreateZone();
        var log = new QuestLog([new QuestProgressEntry("teste-ir-ate", [0])]);
        var (combat, _, _) = Player(log: log);
        zone.JoinAt(1, "Ana", 27, 10, combat);
        zone.CheckLocals(1);
        Assert.Empty(Sent<QuestProgress>(1));

        zone.SetIntent(1, Direction.East);
        for (var i = 0; i < 40 && Sent<QuestProgress>(1).Length == 0; i++)
        {
            Advance(zone);
        }

        Assert.True(zone.TryGetEntity(1, out var info));
        Assert.Equal(29, info.X);
        Assert.Equal([new QuestProgress("teste-ir-ate", 0, 1)], Sent<QuestProgress>(1));

        zone.SetIntent(1, Direction.None);
        Advance(zone, 1000);
        Assert.Single(Sent<QuestProgress>(1));
    }

    [Fact]
    public void GoTo_OnEntryAndOnArrival_IsChecked()
    {
        var zone = CreateZone();
        var log = new QuestLog([new QuestProgressEntry("teste-ir-ate", [0])]);
        var (combat, _, _) = Player(log: log);
        zone.JoinAt(1, "Ana", 31, 11, combat);

        zone.CheckLocals(1);

        Assert.Equal([new QuestProgress("teste-ir-ate", 0, 1)], Sent<QuestProgress>(1));

        var other = CreateZone(id: "outra-zona");
        var log2 = new QuestLog([new QuestProgressEntry("teste-ir-ate", [0])]);
        var (combat2, _, _) = Player(log: log2);
        other.Arrive(2, 99, "Bia", 30, 9, inCombat: false, combat2);
        Assert.Equal([new QuestProgress("teste-ir-ate", 0, 1)], Sent<QuestProgress>(2));
    }

    // Item de missão que cai

    [Fact]
    public void Drop_FallsOnlyWithTheQuestActiveAndTheObjectiveIncomplete()
    {
        var zone = CreateZone(dropRoll: 10);
        var (combat, log, inventory) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);

        // Sem a missão: nada cai.
        Kill(zone, 1, "rato-de-teste");
        Assert.Equal(0, inventory.CountOf(Stone));

        Assert.True(zone.AcceptQuest(1, Giver(zone), "teste-coletar"));
        _sessions.Sends.Clear();
        Kill(zone, 1, "rato-de-teste");

        Assert.Equal(1, inventory.CountOf(Stone));
        Assert.Equal(
            new IServerMessage[] { new InventorySlotChanged(0, Stone, 1), new QuestProgress("teste-coletar", 0, 1) },
            _sessions.SentTo(1).Where(m => m is InventorySlotChanged or QuestProgress).ToArray());

        Kill(zone, 1, "rato-de-teste");
        Kill(zone, 1, "rato-de-teste");
        Assert.Equal(3, inventory.CountOf(Stone));
        Assert.Equal([3], Progress(log, "teste-coletar"));

        // Objetivo completo: nada mais cai.
        Kill(zone, 1, "rato-de-teste");
        Assert.Equal(3, inventory.CountOf(Stone));
    }

    [Fact]
    public void Drop_FailedRoll_GivesNothing()
    {
        var zone = CreateZone(dropRoll: 99);
        var (combat, _, inventory) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        Assert.True(zone.AcceptQuest(1, Giver(zone), "teste-coletar"));

        Kill(zone, 1, "rato-de-teste");

        Assert.Equal(0, inventory.CountOf(Stone));
        Assert.Empty(Sent<QuestProgress>(1));
    }

    [Fact]
    public void Drop_FullInventory_FallsToTheGroundWithNotice()
    {
        var zone = CreateZone();
        var (combat, _, inventory) = Player();
        for (var i = 0; i < Inventory.SlotCount; i++)
        {
            Assert.True(inventory.TryAdd(Letter, 1).Success);
        }

        zone.JoinAt(1, "Ana", 19, 10, combat);
        Assert.True(zone.AcceptQuest(1, Giver(zone), "teste-coletar"));
        _sessions.Sends.Clear();

        Kill(zone, 1, "rato-de-teste");

        // A unidade não se perde: cai no chão, no tile do rato, como item da Ana.
        Assert.Equal(0, inventory.CountOf(Stone));
        Assert.Empty(Sent<InventorySlotChanged>(1));
        Assert.Empty(Sent<QuestProgress>(1));
        Assert.Equal([new ItemLooted(Stone, 1, LootDestination.GroundInventoryFull)], Sent<ItemLooted>(1));
        var dropped = Assert.Single(zone.LootIds);
        Assert.True(zone.TryGetEntityById(dropped, out var info));
        Assert.Equal((20, 10, EntityKind.Gatherable), (info.X, info.Y, info.Kind));
    }

    // Coleta

    [Fact]
    public void Gather_PointIsAGatherableEntityNamedAfterTheItem()
    {
        var zone = CreateZone();
        var gatherable = Assert.Single(zone.GatherableIds);

        zone.JoinAt(1, "Ana", 19, 10);

        Assert.True(zone.TryGetEntityById(gatherable, out var info));
        Assert.Equal(("Carta do Comprador", 17, 13, EntityKind.Gatherable, 1), (info.Name, info.X, info.Y, info.Kind, info.Level));
        Assert.Null(info.CurrentHp);
        Assert.Contains(new EntitySpawned(gatherable, "Carta do Comprador", 17, 13, EntityKind.Gatherable, 1), _sessions.SentTo(1));
    }

    [Fact]
    public void Gather_RefusalsFollowTheDocumentedOrder()
    {
        var zone = CreateZone();
        var gatherable = Assert.Single(zone.GatherableIds);
        var (far, _, _) = Player();
        var (near, nearLog, nearInventory) = Player();
        zone.JoinAt(1, "Ana", 25, 13, far);
        zone.JoinAt(2, "Bia", 18, 12, near);

        zone.Interact(1, gatherable);
        zone.Interact(2, gatherable);
        nearLog.Start("teste-carta", [0]);
        for (var i = 0; i < Inventory.SlotCount; i++)
        {
            Assert.True(nearInventory.TryAdd("espada-de-desbravador", 1).Success);
        }

        zone.Interact(2, gatherable);

        Assert.Equal([new GatherRejected(gatherable, GatherRejectReason.OutOfRange)], Sent<GatherRejected>(1));
        Assert.Equal(
            [
                new GatherRejected(gatherable, GatherRejectReason.NotNeeded),
                new GatherRejected(gatherable, GatherRejectReason.InventoryFull),
            ],
            Sent<GatherRejected>(2));
        Assert.Equal([gatherable], zone.GatherableIds);
        Assert.Empty(Sent<DialogShown>(2));
    }

    [Fact]
    public void Gather_Accepted_GivesTheItemDisappearsForEveryoneAndRespawnsAfterTheTime()
    {
        var zone = CreateZone();
        var gatherable = Assert.Single(zone.GatherableIds);
        var (combat, log, inventory) = Player();
        var (other, _, _) = Player();
        zone.JoinAt(1, "Ana", 18, 12, combat);
        zone.JoinAt(2, "Bia", 20, 12, other);
        log.Start("teste-carta", [0]);
        _sessions.Sends.Clear();

        zone.Interact(1, gatherable);

        Assert.Equal(1, inventory.CountOf(Letter));
        Assert.Equal(
            new IServerMessage[]
            {
                new InventorySlotChanged(0, Letter, 1),
                new QuestProgress("teste-carta", 0, 1),
                new NpcQuestMarker(Giver(zone), QuestMarker.Deliverable),
                new EntityDespawned(gatherable),
            },
            _sessions.SentTo(1));
        Assert.Equal([new EntityDespawned(gatherable)], _sessions.SentTo(2));
        Assert.Empty(zone.GatherableIds);
        Assert.False(zone.TryGetOpenDialog(1, out _));

        Advance(zone, 29_000);
        Assert.Empty(zone.GatherableIds);

        _sessions.Sends.Clear();
        Advance(zone, 1_000);
        var again = Assert.Single(zone.GatherableIds);
        Assert.NotEqual(gatherable, again);
        Assert.Contains(new EntitySpawned(again, "Carta do Comprador", 17, 13, EntityKind.Gatherable, 1), _sessions.SentTo(2));
    }

    // Abandonar e entregar

    [Fact]
    public void Abandon_RemovesEveryUnitOfTheCollectItems_AndForgetsTheProgress()
    {
        var zone = CreateZone();
        var (combat, log, inventory) = Player();
        Assert.True(inventory.TryAdd(Stone, 2).Success);
        zone.JoinAt(1, "Ana", 19, 10, combat);
        Assert.True(zone.AcceptQuest(1, Giver(zone), "teste-coletar"));
        Assert.Equal(new QuestAccepted("teste-coletar", [2]), Sent<QuestAccepted>(1).Single());
        _sessions.Sends.Clear();

        zone.AbandonQuest(1, "teste-coletar");

        Assert.Equal(
            new IServerMessage[] { new InventorySlotChanged(0, string.Empty, 0), new QuestAbandoned("teste-coletar") },
            _sessions.SentTo(1));
        Assert.Equal(0, inventory.CountOf(Stone));
        Assert.False(log.IsActive("teste-coletar"));
        Assert.False(log.IsCompleted("teste-coletar"));

        Advance(zone);
        Assert.Equal([1L], zone.QuestSaveSessions);
    }

    [Fact]
    public void Abandon_NotActive_IsRefused_AndDeadPlayerIsIgnored()
    {
        var zone = CreateZone();
        var (combat, _, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);

        zone.AbandonQuest(1, "teste-coletar");
        zone.AbandonQuest(1, null);
        combat.Vitals.TakeDamage(10000);
        zone.AbandonQuest(1, "teste-derrotar");

        Assert.Equal(
            [
                new QuestRejected("teste-coletar", QuestRejectReason.NotActive),
                new QuestRejected(string.Empty, QuestRejectReason.NotActive),
            ],
            Sent<QuestRejected>(1));
    }

    [Fact]
    public void Deliver_TakesTheCountOfEachCollectItem_AndCompletesTheQuest()
    {
        var zone = CreateZone();
        var (combat, log, inventory) = Player();
        Assert.True(inventory.TryAdd(Stone, 4).Success);
        zone.JoinAt(1, "Ana", 19, 10, combat);
        var giver = Giver(zone);
        Assert.True(zone.AcceptQuest(1, giver, "teste-coletar"));
        zone.Interact(1, giver);
        _sessions.Sends.Clear();

        Assert.True(zone.DeliverQuest(1, giver, "teste-coletar"));

        // A recompensa da missão de teste (um escudo) entra no primeiro espaço vazio.
        Assert.Equal(
            new IServerMessage[]
            {
                new InventorySlotChanged(0, Stone, 1),
                new InventorySlotChanged(1, Shield, 1),
                new QuestCompleted("teste-coletar"),
                new DialogClosed(giver),
            },
            _sessions.SentTo(1).Where(m => m is not NpcQuestMarker).ToArray());
        Assert.Equal(1, inventory.CountOf(Stone));
        Assert.Equal(1, inventory.CountOf(Shield));
        var reward = Assert.Single(zone.TakeQuestRewards());
        Assert.Equal((1L, "teste-coletar", 0L), (reward.SessionId, reward.QuestId, reward.Experience));
        Assert.Equal([new QuestRewardItemData(Shield, 1)], reward.Items);
        Assert.Empty(zone.TakeQuestRewards());
        Assert.True(log.IsCompleted("teste-coletar"));
        Assert.False(zone.AcceptQuest(1, giver, "teste-coletar"));
        Assert.Equal(QuestRejectReason.AlreadyCompleted, Sent<QuestRejected>(1).Single().Reason);
    }

    [Fact]
    public void Deliver_Refused_SendsTheReason()
    {
        var zone = CreateZone();
        var (combat, _, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        var giver = Giver(zone);

        Assert.False(zone.DeliverQuest(1, giver, "teste-derrotar"));
        Assert.True(zone.AcceptQuest(1, giver, "teste-derrotar"));
        Assert.False(zone.DeliverQuest(1, giver, "teste-derrotar"));
        Assert.False(zone.DeliverQuest(1, Watcher(zone), "teste-derrotar"));

        Assert.Equal(
            [
                new QuestRejected("teste-derrotar", QuestRejectReason.NotActive),
                new QuestRejected("teste-derrotar", QuestRejectReason.ObjectivesIncomplete),
                new QuestRejected("teste-derrotar", QuestRejectReason.OutOfRange),
            ],
            Sent<QuestRejected>(1));
    }

    /// <summary>Todos os espaços com capas (não empilham), menos os dados.</summary>
    private static InventoryEntry[] FullOfCloaksExcept(params InventoryEntry[] others)
    {
        var used = others.Select(o => o.Slot).ToHashSet();
        return
        [
            .. others,
            .. Enumerable.Range(0, Inventory.SlotCount).Where(s => !used.Contains(s)).Select(s => new InventoryEntry(s, Cloak, 1)),
        ];
    }

    [Fact]
    public void Deliver_InventoryFull_IsRefusedAndNothingChanges()
    {
        var zone = CreateZone();
        Assert.True(Inventory.TryFromEntries(
            FullOfCloaksExcept(new InventoryEntry(0, Stone, 4)), TestQuests.Data, out var inventory, out _));
        Assert.True(TestQuests.Data.TryGetClass("dk", out var cls));
        var stats = StatCalculator.Compute(cls, 1);
        var log = new QuestLog();
        var combat = new PlayerCombatant(1, stats, Vitals.FromStats(stats), cls.BasicAttack, cls.Id, Quests: log, Inventory: inventory);
        zone.JoinAt(1, "Ana", 19, 10, combat);
        var giver = Giver(zone);
        Assert.True(zone.AcceptQuest(1, giver, "teste-coletar"));
        Advance(zone);
        var before = inventory.ToEntries();
        _sessions.Sends.Clear();

        // A escolha continua visível: o motivo chega ao escolher.
        Choose(zone, 1, giver, "Entregar coletar.");

        Assert.Equal(
            new IServerMessage[] { new QuestRejected("teste-coletar", QuestRejectReason.InventoryFull) },
            _sessions.SentTo(1).Where(m => m is not DialogShown).ToArray());
        Assert.Equal(before, inventory.ToEntries());
        Assert.True(log.IsActive("teste-coletar"));
        Assert.False(log.IsCompleted("teste-coletar"));
        Assert.Equal([3], Progress(log, "teste-coletar"));
        Assert.True(zone.TryGetOpenDialog(1, out _));
        Assert.Equal(QuestMarker.Deliverable, zone.MarkerSentTo(1, giver));
        Assert.Empty(zone.TakeQuestRewards());
        Advance(zone);
        Assert.Empty(zone.QuestSaveSessions);
    }

    [Fact]
    public void Deliver_FitsOnlyBecauseTheCollectItemsLeave()
    {
        var zone = CreateZone();
        Assert.True(Inventory.TryFromEntries(
            FullOfCloaksExcept(new InventoryEntry(7, Stone, 3)), TestQuests.Data, out var inventory, out _));
        Assert.True(TestQuests.Data.TryGetClass("dk", out var cls));
        var stats = StatCalculator.Compute(cls, 1);
        var log = new QuestLog();
        var combat = new PlayerCombatant(1, stats, Vitals.FromStats(stats), cls.BasicAttack, cls.Id, Quests: log, Inventory: inventory);
        zone.JoinAt(1, "Ana", 19, 10, combat);
        var giver = Giver(zone);
        Assert.True(zone.AcceptQuest(1, giver, "teste-coletar"));
        zone.Interact(1, giver);
        _sessions.Sends.Clear();

        Assert.True(zone.DeliverQuest(1, giver, "teste-coletar"));

        Assert.Equal(
            new IServerMessage[]
            {
                new InventorySlotChanged(7, Shield, 1),
                new QuestCompleted("teste-coletar"),
                new DialogClosed(giver),
            },
            _sessions.SentTo(1).Where(m => m is not NpcQuestMarker).ToArray());
        Assert.Equal(new InventorySlot(Shield, 1), inventory[7]);
        Assert.Equal(0, inventory.CountOf(Stone));
        Assert.True(log.IsCompleted("teste-coletar"));
    }

    // Recompensa por classe (tarefa 8.4a)

    private const string DkMail = "cota-da-palicada";
    private const string ArcherJerkin = "gibao-do-rastreador";

    /// <summary>
    /// Os dados de teste com a recompensa da <c>teste-coletar</c> por classe:
    /// o escudo para todos, a cota do DK e o gibão do arqueiro.
    /// </summary>
    private static readonly Lazy<GameData> ClassRewardData = new(() =>
    {
        var files = TestQuests.Files();
        var root = System.Text.Json.Nodes.JsonNode.Parse(files["quests.json"])!.AsObject();
        var quest = root["quests"]!.AsArray().Single(q => (string?)q!["id"] == "teste-coletar")!;
        quest["rewards"] = System.Text.Json.Nodes.JsonNode.Parse(
            $$"""
            { "items": [
              { "itemId": "{{Shield}}", "quantity": 1 },
              { "itemId": "{{DkMail}}", "quantity": 1, "classId": "dk" },
              { "itemId": "{{ArcherJerkin}}", "quantity": 1, "classId": "arqueiro" }
            ] }
            """);
        files["quests.json"] = root.ToJsonString();
        var result = GameDataLoader.Load(files);
        return result.Data ?? throw new InvalidOperationException(string.Join(Environment.NewLine, result.Errors));
    });

    private static PlayerCombatant ClassPlayer(string classId, QuestLog log, Inventory inventory)
    {
        Assert.True(ClassRewardData.Value.TryGetClass(classId, out var cls));
        var stats = StatCalculator.Compute(cls, 1);
        return new PlayerCombatant(1, stats, Vitals.FromStats(stats), cls.BasicAttack, cls.Id, Quests: log, Inventory: inventory);
    }

    [Theory]
    [InlineData("dk", DkMail, ArcherJerkin)]
    [InlineData("arqueiro", ArcherJerkin, DkMail)]
    public void Deliver_RewardByClass_GivesOnlyTheItemsWithoutClassAndOfTheClass(string classId, string own, string other)
    {
        var zone = CreateZone(data: ClassRewardData.Value);
        var log = new QuestLog();
        var inventory = new Inventory(ClassRewardData.Value);
        Assert.True(inventory.TryAdd(Stone, 3).Success);
        zone.JoinAt(1, "Ana", 19, 10, ClassPlayer(classId, log, inventory));
        var giver = Giver(zone);
        Assert.True(zone.AcceptQuest(1, giver, "teste-coletar"));
        zone.Interact(1, giver);
        _sessions.Sends.Clear();

        Assert.True(zone.DeliverQuest(1, giver, "teste-coletar"));

        Assert.Equal(
            new IServerMessage[]
            {
                new InventorySlotChanged(0, Shield, 1),
                new InventorySlotChanged(1, own, 1),
                new QuestCompleted("teste-coletar"),
                new DialogClosed(giver),
            },
            _sessions.SentTo(1).Where(m => m is not NpcQuestMarker).ToArray());
        Assert.Equal((0, 1, 1, 0), (inventory.CountOf(Stone), inventory.CountOf(Shield), inventory.CountOf(own), inventory.CountOf(other)));
        var reward = Assert.Single(zone.TakeQuestRewards());
        Assert.Equal([new QuestRewardItemData(Shield, 1), new QuestRewardItemData(own, 1, classId)], reward.Items);
        Assert.True(log.IsCompleted("teste-coletar"));
    }

    /// <summary>
    /// O inventário só precisa comportar o que de fato entra: o DK recebe 2
    /// dos 3 itens, então 2 espaços livres depois da saída das pedras bastam,
    /// e 1 espaço só recusa.
    /// </summary>
    [Fact]
    public void Deliver_RewardByClass_InventoryRoomCountsOnlyWhatEnters()
    {
        InventoryEntry[] TwoFree() =>
            FullOfCloaksExcept(new InventoryEntry(7, Stone, 3)).Where(e => e.Slot != 8).ToArray();

        var zone = CreateZone(data: ClassRewardData.Value);
        Assert.True(Inventory.TryFromEntries(TwoFree(), ClassRewardData.Value, out var roomy, out _));
        var log = new QuestLog();
        zone.JoinAt(1, "Ana", 19, 10, ClassPlayer("dk", log, roomy));
        var giver = Giver(zone);
        Assert.True(zone.AcceptQuest(1, giver, "teste-coletar"));
        zone.Interact(1, giver);

        Assert.True(zone.DeliverQuest(1, giver, "teste-coletar"));
        Assert.Equal((1, 1, 0), (roomy.CountOf(Shield), roomy.CountOf(DkMail), roomy.CountOf(ArcherJerkin)));
        Assert.True(log.IsCompleted("teste-coletar"));

        Assert.True(Inventory.TryFromEntries(
            FullOfCloaksExcept(new InventoryEntry(7, Stone, 3)), ClassRewardData.Value, out var tight, out _));
        var tightLog = new QuestLog();
        zone.JoinAt(2, "Bia", 19, 10, ClassPlayer("dk", tightLog, tight));
        Assert.True(zone.AcceptQuest(2, giver, "teste-coletar"));
        zone.Interact(2, giver);
        var before = tight.ToEntries();

        Assert.False(zone.DeliverQuest(2, giver, "teste-coletar"));
        Assert.Equal(QuestRejectReason.InventoryFull, Sent<QuestRejected>(2).Single().Reason);
        Assert.Equal(before, tight.ToEntries());
        Assert.True(tightLog.IsActive("teste-coletar"));
    }

    // Item de missão como recompensa (#131)

    /// <summary>
    /// Os dados de teste com a <c>teste-falar</c> dando 1 carta do comprador
    /// (item <c>missao</c>, coletado pela <c>teste-carta</c>).
    /// </summary>
    private static readonly Lazy<GameData> QuestItemRewardData = new(() =>
    {
        var files = TestQuests.Files();
        var root = System.Text.Json.Nodes.JsonNode.Parse(files["quests.json"])!.AsObject();
        var quest = root["quests"]!.AsArray().Single(q => (string?)q!["id"] == "teste-falar")!;
        quest["rewards"] = System.Text.Json.Nodes.JsonNode.Parse(
            $$"""{ "experience": 600, "items": [ { "itemId": "{{Letter}}", "quantity": 1 } ] }""");
        files["quests.json"] = root.ToJsonString();
        var result = GameDataLoader.Load(files);
        return result.Data ?? throw new InvalidOperationException(string.Join(Environment.NewLine, result.Errors));
    });

    private static PlayerCombatant QuestItemPlayer(QuestLog log, Inventory inventory)
    {
        Assert.True(QuestItemRewardData.Value.TryGetClass("dk", out var cls));
        var stats = StatCalculator.Compute(cls, 1);
        return new PlayerCombatant(1, stats, Vitals.FromStats(stats), cls.BasicAttack, cls.Id, Quests: log, Inventory: inventory);
    }

    [Fact]
    public void Deliver_QuestItemReward_EntersTheInventory()
    {
        var zone = CreateZone(data: QuestItemRewardData.Value);
        var log = new QuestLog([new QuestProgressEntry("teste-falar", [1])]);
        var inventory = new Inventory(QuestItemRewardData.Value);
        zone.JoinAt(1, "Ana", 19, 10, QuestItemPlayer(log, inventory));
        var giver = Giver(zone);
        zone.Interact(1, giver);
        _sessions.Sends.Clear();

        Assert.True(zone.DeliverQuest(1, giver, "teste-falar"));

        Assert.Equal(
            new IServerMessage[]
            {
                new InventorySlotChanged(0, Letter, 1),
                new QuestCompleted("teste-falar"),
                new DialogClosed(giver),
            },
            _sessions.SentTo(1).Where(m => m is not NpcQuestMarker).ToArray());
        Assert.Equal(1, inventory.CountOf(Letter));
        var reward = Assert.Single(zone.TakeQuestRewards());
        Assert.Equal(600L, reward.Experience);
        Assert.Equal([new QuestRewardItemData(Letter, 1)], reward.Items);
        Assert.True(log.IsCompleted("teste-falar"));
    }

    [Fact]
    public void Deliver_QuestItemReward_InventoryFull_IsRefusedAndNothingChanges()
    {
        var zone = CreateZone(data: QuestItemRewardData.Value);
        Assert.True(Inventory.TryFromEntries(FullOfCloaksExcept(), QuestItemRewardData.Value, out var inventory, out _));
        var log = new QuestLog([new QuestProgressEntry("teste-falar", [1])]);
        zone.JoinAt(1, "Ana", 19, 10, QuestItemPlayer(log, inventory));
        var giver = Giver(zone);
        Advance(zone);
        zone.Interact(1, giver);
        var before = inventory.ToEntries();
        var markerBefore = zone.MarkerSentTo(1, giver);
        _sessions.Sends.Clear();

        Assert.False(zone.DeliverQuest(1, giver, "teste-falar"));

        Assert.Equal(
            new IServerMessage[] { new QuestRejected("teste-falar", QuestRejectReason.InventoryFull) },
            _sessions.SentTo(1).ToArray());
        Assert.Equal(before, inventory.ToEntries());
        Assert.True(log.IsActive("teste-falar"));
        Assert.False(log.IsCompleted("teste-falar"));
        Assert.Equal([1], Progress(log, "teste-falar"));
        Assert.True(zone.TryGetOpenDialog(1, out _));
        Assert.Equal(markerBefore, zone.MarkerSentTo(1, giver));
        Assert.Empty(zone.TakeQuestRewards());
        Advance(zone);
        Assert.Empty(zone.QuestSaveSessions);
    }

    /// <summary>
    /// O item que entra como recompensa é recontado no <c>coletar</c> das
    /// outras missões ativas: a <c>teste-carta</c> recebe o progresso.
    /// </summary>
    [Fact]
    public void Deliver_QuestItemReward_RecountsTheCollectOfOtherActiveQuests()
    {
        var zone = CreateZone(data: QuestItemRewardData.Value);
        var log = new QuestLog(
            [new QuestProgressEntry("teste-falar", [1]), new QuestProgressEntry("teste-carta", [0])]);
        var inventory = new Inventory(QuestItemRewardData.Value);
        zone.JoinAt(1, "Ana", 19, 10, QuestItemPlayer(log, inventory));
        var giver = Giver(zone);
        zone.Interact(1, giver);
        _sessions.Sends.Clear();

        Assert.True(zone.DeliverQuest(1, giver, "teste-falar"));

        Assert.Equal(
            new IServerMessage[]
            {
                new InventorySlotChanged(0, Letter, 1),
                new QuestProgress("teste-carta", 0, 1),
                new QuestCompleted("teste-falar"),
                new DialogClosed(giver),
            },
            _sessions.SentTo(1).Where(m => m is not NpcQuestMarker).ToArray());
        Assert.Equal([1], Progress(log, "teste-carta"));
    }

    [Fact]
    public void Repeatable_CanBeAcceptedAgainAfterDelivery()
    {
        var zone = CreateZone();
        var (combat, log, inventory) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        var giver = Giver(zone);
        Assert.True(inventory.TryAdd(Letter, 1).Success);

        Assert.True(zone.AcceptQuest(1, giver, "teste-carta"));
        Assert.True(zone.DeliverQuest(1, giver, "teste-carta"));
        Assert.Equal(0, inventory.CountOf(Letter));
        Assert.True(zone.AcceptQuest(1, giver, "teste-carta"));

        Assert.True(log.IsCompleted("teste-carta"));
        Assert.Equal([0], Progress(log, "teste-carta"));
    }

    // Quadro de avisos (repetível sem limite; regra PROVISÓRIA)

    private static int Board(Zone zone) => Npc(zone, "quadro-de-teste");

    /// <summary>As escolhas mostradas ao abrir o diálogo com o NPC.</summary>
    private string[] ChoicesOf(Zone zone, long sessionId, int npc)
    {
        zone.Interact(sessionId, npc);
        return Sent<DialogShown>(sessionId)[^1].Choices;
    }

    [Fact]
    public void NoticeBoard_RepeatableCanBeAcceptedAndDeliveredAgainWithoutLimit()
    {
        var zone = CreateZone(points: PointsWithBoard);
        var (combat, log, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        var board = Board(zone);

        Assert.Equal(["Aceitar aviso.", "Afastar-se."], ChoicesOf(zone, 1, board));

        for (var round = 1; round <= 3; round++)
        {
            Choose(zone, 1, board, "Aceitar aviso.");
            Assert.True(log.IsActive("teste-aviso"));
            Assert.Equal([0], Progress(log, "teste-aviso"));
            Assert.Equal(round > 1, log.IsCompleted("teste-aviso"));
            Assert.Equal(["Afastar-se."], ChoicesOf(zone, 1, board));

            Kill(zone, 1, "rato-de-teste");
            Assert.Equal([1], Progress(log, "teste-aviso"));
            Assert.Equal(["Entregar aviso.", "Afastar-se."], ChoicesOf(zone, 1, board));
            zone.TakeQuestRewards();

            Choose(zone, 1, board, "Entregar aviso.");
            Assert.True(log.IsCompleted("teste-aviso"));
            Assert.False(log.IsActive("teste-aviso"));
            var reward = Assert.Single(zone.TakeQuestRewards());
            Assert.Equal((1L, "teste-aviso", 30L), (reward.SessionId, reward.QuestId, reward.Experience));

            // Entregue: a escolha de aceitar aparece de novo.
            Assert.Equal(["Aceitar aviso.", "Afastar-se."], ChoicesOf(zone, 1, board));
        }
    }

    [Fact]
    public void NoticeBoard_IsAnOrdinaryNpcEntity()
    {
        var zone = CreateZone(points: PointsWithBoard);
        zone.JoinAt(1, "Ana", 19, 10, Player().Combat);

        Assert.True(zone.TryGetEntityById(Board(zone), out var info));
        Assert.Equal(("Quadro de Teste", 20, 7, EntityKind.Npc), (info.Name, info.X, info.Y, info.Kind));
    }

    [Fact]
    public void NotRepeatable_AfterDelivery_TheAcceptChoiceIsGoneAndAcceptingIsAlreadyCompleted()
    {
        var zone = CreateZone();
        var (combat, log, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        var giver = Giver(zone);

        Choose(zone, 1, giver, "Aceitar derrotar.");
        Kill(zone, 1, "rato-de-teste");
        Kill(zone, 1, "rato-de-teste");
        Choose(zone, 1, giver, "Entregar derrotar.");
        Assert.True(log.IsCompleted("teste-derrotar"));

        Assert.DoesNotContain("Aceitar derrotar.", ChoicesOf(zone, 1, giver));
        _sessions.Sends.Clear();
        Assert.False(zone.AcceptQuest(1, giver, "teste-derrotar"));
        Assert.Equal(new QuestRejected("teste-derrotar", QuestRejectReason.AlreadyCompleted), Sent<QuestRejected>(1).Single());
        Assert.False(log.IsActive("teste-derrotar"));
    }

    [Fact]
    public void NoticeBoard_MarkerGoesBackToAvailableAfterDelivery()
    {
        var zone = CreateZone(points: PointsWithBoard);
        var (combat, _, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        var board = Board(zone);
        Assert.Equal(QuestMarker.Available, zone.MarkerSentTo(1, board));
        _sessions.Sends.Clear();

        Assert.True(zone.AcceptQuest(1, board, "teste-aviso"));
        Kill(zone, 1, "rato-de-teste");
        Assert.True(zone.DeliverQuest(1, board, "teste-aviso"));

        Assert.Equal(
            [
                new NpcQuestMarker(board, QuestMarker.None),
                new NpcQuestMarker(board, QuestMarker.Deliverable),
                new NpcQuestMarker(board, QuestMarker.Available),
            ],
            Sent<NpcQuestMarker>(1).Where(m => m.NpcEntityId == board).ToArray());
        Assert.Equal(QuestMarker.Available, zone.MarkerSentTo(1, board));
    }

    // Marcadores

    [Fact]
    public void Markers_FollowAcceptProgressDeliverAndLevelUp()
    {
        var zone = CreateZone();
        var log = new QuestLog(
            [new QuestProgressEntry("teste-carta", [0])],
            ["teste-falar", "teste-coletar", "teste-ir-ate", "teste-carta"]);
        var (combat, _, _) = Player(log: log);

        zone.JoinAt(1, "Ana", 19, 10, combat);
        var giver = Giver(zone);
        var sent = _sessions.SentTo(1);
        var spawn = Array.FindIndex(sent, m => m is EntitySpawned s && s.EntityId == giver);
        Assert.Equal(new NpcQuestMarker(giver, QuestMarker.Available), sent[spawn + 1]);
        Assert.DoesNotContain(Sent<NpcQuestMarker>(1), m => m.NpcEntityId == Watcher(zone));
        Assert.Equal(QuestMarker.Available, zone.MarkerSentTo(1, giver));
        _sessions.Sends.Clear();

        Assert.True(zone.AcceptQuest(1, giver, "teste-derrotar"));
        Kill(zone, 1, "rato-de-teste");
        Kill(zone, 1, "rato-de-teste");
        Assert.True(zone.DeliverQuest(1, giver, "teste-derrotar"));
        zone.SetPlayerProgress(1, 2, combat.Stats);

        Assert.Equal(
            [
                new NpcQuestMarker(giver, QuestMarker.None),
                new NpcQuestMarker(giver, QuestMarker.Deliverable),
                new NpcQuestMarker(giver, QuestMarker.None),
                new NpcQuestMarker(giver, QuestMarker.Available),
            ],
            Sent<NpcQuestMarker>(1));
    }

    [Fact]
    public void Markers_NpcOutOfSight_LeavesTheTable_AndComesBackOnSpawn()
    {
        var zone = CreateZone();
        var (combat, _, _) = Player();
        zone.JoinAt(1, "Ana", 33, 10, combat);
        var giver = Giver(zone);
        Assert.Equal(QuestMarker.Available, zone.MarkerSentTo(1, giver));

        zone.SetIntent(1, Direction.East);
        for (var i = 0; i < 400 && zone.MarkerSentTo(1, giver) != QuestMarker.None; i++)
        {
            Advance(zone);
        }

        Assert.Contains(new EntityDespawned(giver), _sessions.SentTo(1));
        Assert.Equal(QuestMarker.None, zone.MarkerSentTo(1, giver));
        _sessions.Sends.Clear();

        zone.SetIntent(1, Direction.West);
        for (var i = 0; i < 400 && zone.MarkerSentTo(1, giver) == QuestMarker.None; i++)
        {
            Advance(zone);
        }

        Assert.Equal([new NpcQuestMarker(giver, QuestMarker.Available)], Sent<NpcQuestMarker>(1));
    }

    [Fact]
    public void PlayerWithoutQuests_GetsNoMarkerAndNoQuestChoices()
    {
        var zone = CreateZone();
        zone.JoinAt(1, "Ana", 19, 10, MonsterTestWorld.Combatant("dk"));

        zone.Interact(1, Giver(zone));

        Assert.Empty(Sent<NpcQuestMarker>(1));
        Assert.Equal(["Até logo."], Sent<DialogShown>(1).Single().Choices);
    }

    // Troca de zona

    [Fact]
    public void TransferState_CarriesTheSameQuestLogAndInventory()
    {
        var zone = CreateZone();
        var (combat, log, inventory) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);

        Assert.True(zone.TryGetTransferState(1, out var carried, out _, out _));

        Assert.Same(log, carried!.Quests);
        Assert.Same(inventory, carried.Inventory);
        Assert.Equal(combat, carried);
    }

    // Passo do ciclo

    private sealed class StepHarness
    {
        public StepHarness(FakeClock clock, RecordingSessionControl sessions, Zone zone, GameData? data = null)
        {
            Accounts = new FakeAccountAuthenticator(Commands);
            Characters = new FakeCharacterRequests(Commands);
            var gate = new HandshakeGate(clock, sessions, Accounts, Characters);
            Step = new GameStep(
                Commands, gate, new GameWorld([zone], zone.ZoneId, TextWriter.Null), Saver, clock, data ?? TestQuests.Data, sessions);
        }

        public CommandQueue Commands { get; } = new();

        public FakeAccountAuthenticator Accounts { get; }

        public FakeCharacterRequests Characters { get; }

        public RecordingSnapshotSink Saver { get; } = new();

        public GameStep Step { get; }
    }

    private StepHarness Harness(Zone zone, GameData? data = null) => new(_clock, _sessions, zone, data);

    private void Run(StepHarness harness)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(Tick));
        harness.Step.Run();
    }

    private void Send(StepHarness harness, long id, IMessage message) =>
        Assert.True(harness.Commands.TryWrite(IncomingCommand.Received(id, message)));

    private void Enter(
        StepHarness harness,
        long id,
        string name,
        IReadOnlyList<InventoryEntry>? inventory = null,
        IReadOnlyList<QuestProgressEntry>? active = null,
        IReadOnlyList<string>? completed = null,
        int level = 1,
        int? currentHp = null,
        string classId = "dk")
    {
        harness.Characters.Seed(
            harness.Accounts.IdOf(name),
            name,
            ZoneId,
            19,
            10,
            currentHp: currentHp,
            classId: classId,
            level: level,
            inventory: inventory,
            activeQuests: active,
            completedQuests: completed);
        Assert.True(harness.Commands.TryWrite(IncomingCommand.Connected(id)));
        Send(harness, id, new ClientHello(Protocol.Version));
        Send(harness, id, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword));
        Run(harness);
        Send(harness, id, new EnterWorldRequest(name));
        Run(harness);
    }

    [Fact]
    public void EnterWorld_SendsActiveQuestsRightAfterTheInventoryAndTheActionBar()
    {
        var harness = Harness(CreateZone());

        Enter(harness, 1, "Ana", active: [new QuestProgressEntry("teste-falar", [0]), new QuestProgressEntry("teste-derrotar", [1])]);

        // Desde a #233, o ActionBarState fica entre o inventário e as missões.
        var sent = _sessions.SentTo(1);
        var inventory = Array.FindIndex(sent, m => m is InventoryState);
        Assert.True(inventory >= 0);
        Assert.IsType<ActionBarState>(sent[inventory + 1]);
        Assert.Equal(
            new ActiveQuests([new QuestProgressState("teste-derrotar", [1]), new QuestProgressState("teste-falar", [0])]),
            sent[inventory + 2]);
        Assert.Single(sent.OfType<ActiveQuests>());
    }

    [Fact]
    public void EnterWorld_WithoutQuests_SendsAnEmptyList()
    {
        var harness = Harness(CreateZone());

        Enter(harness, 1, "Ana");

        Assert.Equal(new ActiveQuests([]), _sessions.SentTo(1).OfType<ActiveQuests>().Single());
    }

    [Fact]
    public void AbandonQuest_Message_IsHandledAndSaved()
    {
        var harness = Harness(CreateZone());
        Enter(
            harness,
            1,
            "Ana",
            inventory: [new InventoryEntry(4, Stone, 2)],
            active: [new QuestProgressEntry("teste-coletar", [2])],
            completed: ["teste-falar"]);
        harness.Saver.Submitted.Clear();
        _sessions.Sends.Clear();

        Send(harness, 1, new AbandonQuest("teste-coletar"));
        Run(harness);

        Assert.Equal(
            new IServerMessage[] { new InventorySlotChanged(4, string.Empty, 0), new QuestAbandoned("teste-coletar") },
            _sessions.SentTo(1).Where(m => m is not PlayerStatus).ToArray());
        var saved = Assert.Single(harness.Saver.Submitted);
        Assert.Empty(saved.ActiveQuestsOrEmpty);
        Assert.Equal(["teste-falar"], saved.CompletedQuestsOrEmpty);
        Assert.Empty(saved.Inventory);
    }

    [Fact]
    public void AcceptAndDeliver_ByDialog_SaveTheCopyWithTheQuests()
    {
        var zone = CreateZone();
        var harness = Harness(zone);
        Enter(harness, 1, "Ana");
        harness.Saver.Submitted.Clear();
        var giver = Giver(zone);

        Send(harness, 1, new InteractWithEntity(giver));
        Run(harness);
        var choices = _sessions.SentTo(1).OfType<DialogShown>().Last().Choices;
        Send(harness, 1, new ChooseDialogOption(Array.IndexOf(choices, "Aceitar falar.")));
        Run(harness);

        var accepted = Assert.Single(harness.Saver.Submitted);
        Assert.Equal([new QuestProgressEntry("teste-falar", [0])], accepted.ActiveQuestsOrEmpty);
        Assert.Empty(accepted.CompletedQuestsOrEmpty);

        Assert.True(harness.Step.Online.TryGet(1, out var character));
        Assert.True(character.Quests.IsActive("teste-falar"));
        character.Quests.SetProgress("teste-falar", 0, 1);
        Send(harness, 1, new InteractWithEntity(giver));
        Run(harness);
        choices = _sessions.SentTo(1).OfType<DialogShown>().Last().Choices;
        Send(harness, 1, new ChooseDialogOption(Array.IndexOf(choices, "Entregar falar.")));
        Run(harness);

        var delivered = harness.Saver.Submitted[^1];
        Assert.Empty(delivered.ActiveQuestsOrEmpty);
        Assert.Equal(["teste-falar"], delivered.CompletedQuestsOrEmpty);
    }

    [Fact]
    public void Snapshot_CopiesTheQuests()
    {
        var harness = Harness(CreateZone());
        Enter(harness, 1, "Ana", active: [new QuestProgressEntry("teste-derrotar", [1])], completed: ["teste-carta"]);
        Assert.True(harness.Step.Online.TryGet(1, out var character));

        harness.Step.SnapshotAll();
        var snapshot = harness.Saver.Submitted[^1];
        character.Quests.SetProgress("teste-derrotar", 0, 2);

        Assert.Equal([new QuestProgressEntry("teste-derrotar", [1])], snapshot.ActiveQuestsOrEmpty);
        Assert.Equal(["teste-carta"], snapshot.CompletedQuestsOrEmpty);
    }

    [Fact]
    public void Snapshot_EqualityIncludesTheQuests()
    {
        var at = new DateTimeOffset(2026, 12, 2, 19, 0, 0, TimeSpan.Zero);
        CharacterSnapshot Make(int value, string completed) => new(
            1, ZoneId, 1, 1, 1, 0, 10, 10, at, [], [], null, [new QuestProgressEntry("a", [value])], [completed]);

        Assert.Equal(Make(1, "b"), Make(1, "b"));
        Assert.Equal(Make(1, "b").GetHashCode(), Make(1, "b").GetHashCode());
        Assert.NotEqual(Make(1, "b"), Make(2, "b"));
        Assert.NotEqual(Make(1, "b"), Make(1, "c"));
        Assert.Contains("ActiveQuests = [QuestProgressEntry { QuestId = a, Progress = [1] }]", Make(1, "b").ToString());
        Assert.Equal(
            new CharacterSnapshot(1, ZoneId, 1, 1, 1, 0, 10, 10, at, [], []),
            new CharacterSnapshot(1, ZoneId, 1, 1, 1, 0, 10, 10, at, [], [], [], [], []));
    }

    // Recompensas (passo do ciclo)

    /// <summary>
    /// Abre o diálogo com o contratante num passo e devolve o índice da escolha
    /// visível com o texto; limpa as mensagens e as cópias antes de escolher.
    /// </summary>
    private int OpenAndFind(StepHarness harness, int giver, string text)
    {
        Send(harness, 1, new InteractWithEntity(giver));
        Run(harness);
        var choices = _sessions.SentTo(1).OfType<DialogShown>().Last().Choices;
        var index = Array.IndexOf(choices, text);
        Assert.True(index >= 0, $"A escolha '{text}' não está visível: {string.Join(" | ", choices)}");
        harness.Saver.Submitted.Clear();
        _sessions.Sends.Clear();
        return index;
    }

    private static bool IsRewardFlow(IServerMessage m) =>
        m is InventorySlotChanged or QuestProgress or QuestCompleted or QuestRejected or DialogClosed or NpcQuestMarker
            or QuestRewarded or EntityLevelUp or ExperienceGained or PlayerStatus;

    [Fact]
    public void Deliver_WithExperienceAndItem_GivesBoth_AndSendsQuestRewarded()
    {
        var zone = CreateZone();
        var harness = Harness(zone);
        Enter(harness, 1, "Ana", active: [new QuestProgressEntry("teste-derrotar", [2])]);
        var giver = Giver(zone);
        var choice = OpenAndFind(harness, giver, "Entregar derrotar.");

        Send(harness, 1, new ChooseDialogOption(choice));
        Run(harness);

        Assert.True(harness.Step.Online.TryGet(1, out var character));
        Assert.Equal(
            new IServerMessage[]
            {
                new InventorySlotChanged(0, Sword, 1),
                new QuestCompleted("teste-derrotar"),
                new DialogClosed(giver),
                new NpcQuestMarker(giver, QuestMarker.Available),
                new QuestRewarded("teste-derrotar", 50, [new QuestRewardItemState(Sword, 1)]),
                character.ToStatus(),
            },
            _sessions.SentTo(1).Where(IsRewardFlow).ToArray());
        Assert.Equal((1, 50L), (character.Level, character.Experience));
        Assert.Equal(1, character.Inventory.CountOf(Sword));

        // Uma só cópia, com nível, experiência, inventário e missão concluída juntos.
        var saved = Assert.Single(harness.Saver.Submitted);
        Assert.Equal((1, 50L), (saved.Level, saved.Experience));
        Assert.Equal([new InventoryEntry(0, Sword, 1)], saved.Inventory);
        Assert.Empty(saved.ActiveQuestsOrEmpty);
        Assert.Equal(["teste-derrotar"], saved.CompletedQuestsOrEmpty);
    }

    /// <summary>O <see cref="QuestRewarded"/> lista só os itens que entraram: os sem classe e os da classe.</summary>
    [Fact]
    public void Deliver_RewardByClass_QuestRewardedListsOnlyTheItemsThatEntered()
    {
        var zone = CreateZone(data: ClassRewardData.Value);
        var harness = Harness(zone, ClassRewardData.Value);
        Enter(
            harness,
            1,
            "Ana",
            inventory: [new InventoryEntry(0, Stone, 3)],
            active: [new QuestProgressEntry("teste-coletar", [3])],
            classId: "arqueiro");
        var giver = Giver(zone);
        var choice = OpenAndFind(harness, giver, "Entregar coletar.");

        Send(harness, 1, new ChooseDialogOption(choice));
        Run(harness);

        Assert.Equal(
            new QuestRewarded("teste-coletar", 0, [new QuestRewardItemState(Shield, 1), new QuestRewardItemState(ArcherJerkin, 1)]),
            Assert.Single(_sessions.SentTo(1).OfType<QuestRewarded>()));
        Assert.True(harness.Step.Online.TryGet(1, out var character));
        Assert.Equal((1, 1, 0), (character.Inventory.CountOf(Shield), character.Inventory.CountOf(ArcherJerkin), character.Inventory.CountOf(DkMail)));
    }

    /// <summary>Item de missão na recompensa (#131): entra e vem no <see cref="QuestRewarded"/>.</summary>
    [Fact]
    public void Deliver_QuestItemReward_QuestRewardedListsTheItem()
    {
        var zone = CreateZone(data: QuestItemRewardData.Value);
        var harness = Harness(zone, QuestItemRewardData.Value);
        Enter(harness, 1, "Ana", active: [new QuestProgressEntry("teste-falar", [1])]);
        var giver = Giver(zone);
        var choice = OpenAndFind(harness, giver, "Entregar falar.");

        Send(harness, 1, new ChooseDialogOption(choice));
        Run(harness);

        Assert.Equal(
            new QuestRewarded("teste-falar", 600, [new QuestRewardItemState(Letter, 1)]),
            Assert.Single(_sessions.SentTo(1).OfType<QuestRewarded>()));
        Assert.Contains(new InventorySlotChanged(0, Letter, 1), _sessions.SentTo(1));
        Assert.True(harness.Step.Online.TryGet(1, out var character));
        Assert.Equal(1, character.Inventory.CountOf(Letter));
        Assert.Equal([new InventoryEntry(0, Letter, 1)], harness.Saver.Submitted[^1].Inventory);
    }

    [Fact]
    public void Deliver_RewardThatClimbsSeveralLevels_LevelsUpWithFullLife()
    {
        var zone = CreateZone();
        var harness = Harness(zone);
        Enter(harness, 1, "Ana", active: [new QuestProgressEntry("teste-falar", [1])], currentHp: 10);
        var giver = Giver(zone);
        Assert.True(zone.TryGetEntity(1, out var info));
        var choice = OpenAndFind(harness, giver, "Entregar falar.");

        Send(harness, 1, new ChooseDialogOption(choice));
        Run(harness);

        // 600 de experiência no nível 1: 150 até o 2, 400 até o 3 e sobram 50.
        Assert.True(harness.Step.Online.TryGet(1, out var character));
        Assert.Equal((3, 50L), (character.Level, character.Experience));
        Assert.True(TestQuests.Data.TryGetClass("dk", out var cls));
        var expected = StatCalculator.Compute(cls, 3);
        Assert.Equal(expected.MaxHp, character.Stats.MaxHp);
        Assert.Equal(expected.MaxHp, character.Vitals.CurrentHp);
        Assert.Equal(expected.MaxMp, character.Vitals.CurrentMp);
        Assert.Equal(
            new IServerMessage[]
            {
                new QuestCompleted("teste-falar"),
                new DialogClosed(giver),
                new QuestRewarded("teste-falar", 600, []),
                new EntityLevelUp(info.EntityId, 3),
                character.ToStatus(),
            },
            _sessions.SentTo(1).Where(m => IsRewardFlow(m) && m is not NpcQuestMarker).ToArray());
        Assert.Empty(_sessions.SentTo(1).OfType<ExperienceGained>());
        Assert.Equal(3, zone.TryGetEntity(1, out var after) ? after.Level : 0);

        var saved = Assert.Single(harness.Saver.Submitted);
        Assert.Equal((3, 50L, expected.MaxHp), (saved.Level, saved.Experience, saved.CurrentHp));
        Assert.Equal(["teste-falar"], saved.CompletedQuestsOrEmpty);
    }

    [Fact]
    public void Deliver_AtLevelThirty_GivesTheItemsAndZeroExperience()
    {
        var zone = CreateZone();
        var harness = Harness(zone);
        Enter(harness, 1, "Ana", active: [new QuestProgressEntry("teste-derrotar", [2])], level: 30);
        var choice = OpenAndFind(harness, Giver(zone), "Entregar derrotar.");

        Send(harness, 1, new ChooseDialogOption(choice));
        Run(harness);

        Assert.Equal(
            new QuestRewarded("teste-derrotar", 0, [new QuestRewardItemState(Sword, 1)]),
            Assert.Single(_sessions.SentTo(1).OfType<QuestRewarded>()));
        Assert.Empty(_sessions.SentTo(1).OfType<EntityLevelUp>());
        Assert.True(harness.Step.Online.TryGet(1, out var character));
        Assert.Equal((30, 0L), (character.Level, character.Experience));
        Assert.Equal(1, character.Inventory.CountOf(Sword));
        var saved = Assert.Single(harness.Saver.Submitted);
        Assert.Equal((30, 0L), (saved.Level, saved.Experience));
        Assert.Equal([new InventoryEntry(0, Sword, 1)], saved.Inventory);
    }

    [Fact]
    public void Deliver_InventoryFull_ByTheStep_ChangesNothingAndSavesNothing()
    {
        var zone = CreateZone();
        var harness = Harness(zone);
        var inventory = FullOfCloaksExcept(new InventoryEntry(0, Stone, 4));
        Enter(harness, 1, "Ana", inventory: inventory, active: [new QuestProgressEntry("teste-coletar", [3])]);
        var choice = OpenAndFind(harness, Giver(zone), "Entregar coletar.");

        Send(harness, 1, new ChooseDialogOption(choice));
        Run(harness);

        Assert.Equal(
            new IServerMessage[] { new QuestRejected("teste-coletar", QuestRejectReason.InventoryFull) },
            _sessions.SentTo(1).Where(IsRewardFlow).ToArray());
        Assert.True(zone.TryGetOpenDialog(1, out _));
        Assert.True(harness.Step.Online.TryGet(1, out var character));
        Assert.Equal((1, 0L), (character.Level, character.Experience));
        Assert.Equal(inventory.OrderBy(e => e.Slot), character.Inventory.ToEntries());
        Assert.True(character.Quests.IsActive("teste-coletar"));
        Assert.Empty(character.Quests.CompletedIds);
        Assert.Empty(harness.Saver.Submitted);
    }

    [Fact]
    public void Deliver_FitsBecauseTheCollectItemsLeave_ByTheStep()
    {
        var zone = CreateZone();
        var harness = Harness(zone);
        Enter(
            harness,
            1,
            "Ana",
            inventory: FullOfCloaksExcept(new InventoryEntry(0, Stone, 3)),
            active: [new QuestProgressEntry("teste-coletar", [3])]);
        var giver = Giver(zone);
        var choice = OpenAndFind(harness, giver, "Entregar coletar.");

        Send(harness, 1, new ChooseDialogOption(choice));
        Run(harness);

        var sent = _sessions.SentTo(1).Where(m => IsRewardFlow(m) && m is not NpcQuestMarker).ToArray();
        Assert.Equal(
            new IServerMessage[]
            {
                new InventorySlotChanged(0, Shield, 1),
                new QuestCompleted("teste-coletar"),
                new DialogClosed(giver),
                new QuestRewarded("teste-coletar", 0, [new QuestRewardItemState(Shield, 1)]),
            },
            sent);
        var saved = Assert.Single(harness.Saver.Submitted);
        Assert.Contains(new InventoryEntry(0, Shield, 1), saved.Inventory);
        Assert.DoesNotContain(saved.Inventory, e => e.ItemId == Stone);
        Assert.Equal(["teste-coletar"], saved.CompletedQuestsOrEmpty);
    }

    [Fact]
    public void Deliver_ThenDisconnectInTheSameStep_SavesTheCopyWithTheExperience()
    {
        var zone = CreateZone();
        var harness = Harness(zone);
        Enter(harness, 1, "Ana", active: [new QuestProgressEntry("teste-falar", [1])]);
        var choice = OpenAndFind(harness, Giver(zone), "Entregar falar.");

        Send(harness, 1, new ChooseDialogOption(choice));
        Assert.True(harness.Commands.TryWrite(IncomingCommand.Disconnected(1, "saiu")));
        Run(harness);

        var saved = Assert.Single(harness.Saver.Submitted);
        Assert.Equal((3, 50L), (saved.Level, saved.Experience));
        Assert.Empty(saved.ActiveQuestsOrEmpty);
        Assert.Equal(["teste-falar"], saved.CompletedQuestsOrEmpty);
        Assert.False(harness.Step.Online.TryGet(1, out _));
    }
}
