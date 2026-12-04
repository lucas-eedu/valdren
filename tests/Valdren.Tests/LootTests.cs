using Valdren.Server;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Recolhimento automático do loot (auto-loot) na zona e no passo do ciclo,
/// sem rede nem banco (ver <c>docs/tecnico/2026-12-04-auto-loot.md</c>), com
/// as missões de teste: o rato em (20, 10) deixa cair a pedra de
/// <c>teste-coletar</c> (sorteio 10 &lt; 50). Zona aberta de 80×20, com o
/// contratante em (17, 10).
/// </summary>
public class LootTests
{
    private const string ZoneId = "zona-de-missoes";
    private const string Stone = "pedra-com-marca";
    private const string Letter = "carta-do-comprador";
    private const int Tick = 50;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly EntityIdAllocator _ids = new();

    private static ZonePoint[] Points { get; } =
    [
        new(1, 1, ZonePointType.Entry, null),
        new(17, 10, ZonePointType.Npc, "contratante-de-teste"),
        new(20, 10, ZonePointType.Monster, "rato-de-teste"),
    ];

    private Zone CreateZone(string id = ZoneId) =>
        Zone.FromMap(
            id,
            MonsterTestWorld.Map(MonsterTestWorld.Open(80, 20), Points),
            _clock,
            _sessions,
            ids: _ids,
            random: new FixedCombatRandom(10),
            gameData: TestQuests.Data,
            behaviorRandom: new FixedCombatRandom(0));

    /// <summary>Um DK com <c>teste-coletar</c> ativa, inventário e preferências de loot próprios.</summary>
    private static (PlayerCombatant Combat, QuestLog Log, Inventory Inventory, LootPreferences Loot) Player()
    {
        Assert.True(TestQuests.Data.TryGetClass("dk", out var cls));
        var stats = StatCalculator.Compute(cls, 1);
        var log = new QuestLog([new QuestProgressEntry("teste-coletar", [0])]);
        var inventory = new Inventory(TestQuests.Data);
        var loot = new LootPreferences();
        return (
            new PlayerCombatant(
                1, stats, Vitals.FromStats(stats), cls.BasicAttack, cls.Id, Quests: log, Inventory: inventory, Loot: loot),
            log,
            inventory,
            loot);
    }

    private static void Fill(Inventory inventory)
    {
        for (var i = 0; i < Inventory.SlotCount; i++)
        {
            Assert.True(inventory.TryAdd(Letter, 1).Success);
        }
    }

    private T[] Sent<T>(long sessionId) => _sessions.SentTo(sessionId).OfType<T>().ToArray();

    private void Advance(Zone zone, int milliseconds = Tick)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        zone.Step();
    }

    /// <summary>Abate o rato com o DK da sessão, adjacente (ver <c>QuestTests.Kill</c>).</summary>
    private void Kill(Zone zone, long sessionId)
    {
        Advance(zone, 1500);
        var monster = Assert.Single(zone.MonsterIds);
        zone.SetTarget(sessionId, monster);
        Advance(zone);
        Assert.Empty(zone.MonsterIds);
    }

    // Auto-loot ligado

    [Fact]
    public void AutoLootOn_TheDropGoesToTheInventory_WithANotice()
    {
        var zone = CreateZone();
        var (combat, log, inventory, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        _sessions.Sends.Clear();

        Kill(zone, 1);

        Assert.Equal(1, inventory.CountOf(Stone));
        Assert.True(log.TryGetProgress("teste-coletar", out var progress));
        Assert.Equal([1], progress);
        Assert.Equal(
            new IServerMessage[]
            {
                new InventorySlotChanged(0, Stone, 1),
                new QuestProgress("teste-coletar", 0, 1),
                new ItemLooted(Stone, 1, LootDestination.Inventory),
            },
            _sessions.SentTo(1).Where(m => m is InventorySlotChanged or QuestProgress or ItemLooted).ToArray());
        Assert.Empty(zone.LootIds);
        Assert.True(zone.AutoLootOf(1));
    }

    [Fact]
    public void PlayerWithoutPreferences_HasAutoLootOn()
    {
        var zone = CreateZone();
        var (combat, _, inventory, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat with { Loot = null });

        Kill(zone, 1);

        Assert.True(zone.AutoLootOf(1));
        Assert.Equal(1, inventory.CountOf(Stone));
        Assert.Null(zone.AutoLootOf(99));
    }

    // Inventário cheio

    [Fact]
    public void FullInventory_TheDropFallsToTheGround_AndTheOwnerPicksItUpLater()
    {
        var zone = CreateZone();
        var (combat, log, inventory, _) = Player();
        Fill(inventory);
        zone.JoinAt(1, "Ana", 19, 10, combat);
        zone.JoinAt(2, "Bia", 18, 10);
        _sessions.Sends.Clear();

        Kill(zone, 1);

        Assert.Equal(0, inventory.CountOf(Stone));
        Assert.Equal([new ItemLooted(Stone, 1, LootDestination.GroundInventoryFull)], Sent<ItemLooted>(1));
        Assert.Empty(Sent<ItemLooted>(2));
        var dropped = Assert.Single(zone.LootIds);
        Assert.True(zone.TryGetEntityById(dropped, out var info));
        Assert.Equal((20, 10, EntityKind.Gatherable, 1), (info.X, info.Y, info.Kind, info.Level));
        Assert.Null(info.CurrentHp);
        Assert.Contains(new EntitySpawned(dropped, info.Name, 20, 10, EntityKind.Gatherable, 1), _sessions.SentTo(1));
        Assert.Contains(new EntitySpawned(dropped, info.Name, 20, 10, EntityKind.Gatherable, 1), _sessions.SentTo(2));
        Assert.True(zone.TryGetLoot(dropped, out var itemId, out var quantity, out var owner));
        Assert.Equal((Stone, 1, 1L), (itemId, quantity, owner));

        // Ainda cheio: recusa, e o item fica.
        _sessions.Sends.Clear();
        zone.Interact(1, dropped);
        Assert.Equal([new GatherRejected(dropped, GatherRejectReason.InventoryFull)], Sent<GatherRejected>(1));
        Assert.Contains(dropped, zone.LootIds);

        // Com espaço aberto: o item vai ao inventário, com o progresso, e some para todos.
        Assert.True(inventory.TryRemove(Letter, 1).Success);
        _sessions.Sends.Clear();
        zone.Interact(1, dropped);

        Assert.Empty(Sent<GatherRejected>(1));
        Assert.Equal(1, inventory.CountOf(Stone));
        Assert.True(log.TryGetProgress("teste-coletar", out var progress));
        Assert.Equal([1], progress);
        Assert.Equal([new QuestProgress("teste-coletar", 0, 1)], Sent<QuestProgress>(1));
        Assert.Empty(zone.LootIds);
        Assert.Contains(new EntityDespawned(dropped), _sessions.SentTo(1));
        Assert.Contains(new EntityDespawned(dropped), _sessions.SentTo(2));
        Assert.False(zone.TryGetEntityById(dropped, out _));
    }

    // Auto-loot desligado

    [Fact]
    public void AutoLootOff_TheDropFallsToTheGround_AndTurningItBackOnSendsToTheInventory()
    {
        var zone = CreateZone();
        var (combat, _, inventory, loot) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);

        Assert.True(zone.SetAutoLoot(1, false));
        Assert.False(loot.AutoLoot);
        Assert.False(zone.AutoLootOf(1));
        _sessions.Sends.Clear();

        Kill(zone, 1);

        Assert.Equal(0, inventory.CountOf(Stone));
        Assert.Empty(Sent<InventorySlotChanged>(1));
        Assert.Equal([new ItemLooted(Stone, 1, LootDestination.GroundAutoLootOff)], Sent<ItemLooted>(1));
        Assert.Single(zone.LootIds);

        Assert.True(zone.SetAutoLoot(1, true));
        Assert.True(loot.AutoLoot);
        _sessions.Sends.Clear();
        Kill(zone, 1);

        Assert.Equal(1, inventory.CountOf(Stone));
        Assert.Equal([new ItemLooted(Stone, 1, LootDestination.Inventory)], Sent<ItemLooted>(1));
        Assert.Single(zone.LootIds);
    }

    [Fact]
    public void SetAutoLoot_AnswersOnlyWhoAsked()
    {
        var zone = CreateZone();
        var (combat, _, _, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        zone.JoinAt(2, "Bia", 18, 10);
        _sessions.Sends.Clear();

        Assert.True(zone.SetAutoLoot(1, false));
        Assert.True(zone.SetAutoLoot(1, true));

        Assert.Equal([new AutoLootState(false), new AutoLootState(true)], Sent<AutoLootState>(1));
        Assert.Empty(Sent<AutoLootState>(2));
        Assert.False(zone.SetAutoLoot(99, false));
    }

    [Fact]
    public void SetAutoLoot_WithoutPreferences_CreatesThem()
    {
        var zone = CreateZone();
        var (combat, _, inventory, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat with { Loot = null });

        Assert.True(zone.SetAutoLoot(1, false));
        Kill(zone, 1);

        Assert.Equal(0, inventory.CountOf(Stone));
        Assert.Single(zone.LootIds);
        Assert.True(zone.TryGetTransferState(1, out var carried, out _, out _));
        Assert.False(carried!.Loot!.AutoLoot);
    }

    // Quem pega

    [Fact]
    public void OtherPlayer_CannotPickItUp_AndTheItemStays()
    {
        var zone = CreateZone();
        var (combat, _, _, _) = Player();
        var (biaCombat, _, biaInventory, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        zone.JoinAt(2, "Bia", 21, 10, biaCombat);
        zone.SetAutoLoot(1, false);
        Kill(zone, 1);
        var dropped = Assert.Single(zone.LootIds);
        _sessions.Sends.Clear();

        zone.Interact(2, dropped);

        Assert.Equal([new GatherRejected(dropped, GatherRejectReason.NotYours)], Sent<GatherRejected>(2));
        Assert.Equal(0, biaInventory.CountOf(Stone));
        Assert.Contains(dropped, zone.LootIds);
        Assert.Empty(Sent<EntityDespawned>(1));
    }

    [Fact]
    public void FreeItem_WithoutOwner_IsPickedUpByAnyPlayer()
    {
        // A queda da morte com karma (docs/tecnico/pvp.md): item no chão sem dono.
        var zone = CreateZone();
        var (combat, _, inventory, _) = Player();
        var (biaCombat, _, biaInventory, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        zone.JoinAt(2, "Bia", 20, 10, biaCombat);

        Assert.True(zone.DropFreeLoot(1, Stone, 3));
        Assert.False(zone.DropFreeLoot(1, Stone, 0));
        Assert.False(zone.DropFreeLoot(99, Stone, 1));
        var dropped = Assert.Single(zone.LootIds);
        Assert.True(zone.TryGetLoot(dropped, out var itemId, out var quantity, out var owner));
        Assert.Equal((Stone, 3, 0L), (itemId, quantity, owner));
        Assert.True(zone.TryGetEntityById(dropped, out var info));
        Assert.Equal((19, 10), (info.X, info.Y));
        _sessions.Sends.Clear();

        zone.Interact(2, dropped);

        Assert.Empty(Sent<GatherRejected>(2));
        Assert.Equal(3, biaInventory.CountOf(Stone));
        Assert.Equal(0, inventory.CountOf(Stone));
        Assert.Empty(zone.LootIds);
        Assert.Contains(new EntityDespawned(dropped), _sessions.SentTo(1));
    }

    [Fact]
    public void FreeItem_DisappearsAfterTheSameLifetime()
    {
        var zone = CreateZone();
        var (combat, _, _, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        Assert.True(zone.DropFreeLoot(1, Stone, 1));

        Advance(zone, (Zone.GroundLootLifetimeSeconds * 1000) - Tick);
        Assert.Single(zone.LootIds);
        Advance(zone);
        Assert.Empty(zone.LootIds);
    }

    [Fact]
    public void Owner_TooFar_GetsOutOfRange_AndTheItemStays()
    {
        var zone = CreateZone();
        var (combat, _, inventory, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        zone.SetAutoLoot(1, false);
        Kill(zone, 1);
        var dropped = Assert.Single(zone.LootIds);

        // Volta a entrar a 4 tiles do item (o alcance é 3), ainda vendo o tile.
        zone.Leave(1);
        zone.JoinAt(1, "Ana", 20 - ZoneOptions.DefaultNpcInteractRangeTiles - 1, 10, combat);
        _sessions.Sends.Clear();

        zone.Interact(1, dropped);

        Assert.Equal([new GatherRejected(dropped, GatherRejectReason.OutOfRange)], Sent<GatherRejected>(1));
        Assert.Equal(0, inventory.CountOf(Stone));
        Assert.Contains(dropped, zone.LootIds);
    }

    [Fact]
    public void DeadOwner_DoesNotPickItUp()
    {
        var zone = CreateZone();
        var (combat, _, inventory, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        zone.SetAutoLoot(1, false);
        Kill(zone, 1);
        var dropped = Assert.Single(zone.LootIds);
        combat.Vitals.TakeDamage(combat.Vitals.MaxHp);
        _sessions.Sends.Clear();

        zone.Interact(1, dropped);

        Assert.Empty(_sessions.SentTo(1));
        Assert.Equal(0, inventory.CountOf(Stone));
        Assert.Contains(dropped, zone.LootIds);
    }

    // Sumiço

    [Fact]
    public void GroundItem_DisappearsAfterTheLifetime()
    {
        var zone = CreateZone();
        var (combat, _, _, _) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        zone.JoinAt(2, "Bia", 18, 10);
        zone.SetAutoLoot(1, false);
        Kill(zone, 1);
        var dropped = Assert.Single(zone.LootIds);
        zone.SetTarget(2, dropped);
        _sessions.Sends.Clear();

        // Um passo antes do fim do tempo: ainda está lá.
        Advance(zone, (Zone.GroundLootLifetimeSeconds * 1000) - (2 * Tick));
        Assert.Contains(dropped, zone.LootIds);
        Assert.DoesNotContain(new EntityDespawned(dropped), _sessions.SentTo(1));

        Advance(zone, 2 * Tick);

        Assert.Empty(zone.LootIds);
        Assert.Contains(new EntityDespawned(dropped), _sessions.SentTo(1));
        Assert.Contains(new EntityDespawned(dropped), _sessions.SentTo(2));
        Assert.True(zone.TryGetEntity(2, out var bia));
        Assert.Null(bia.TargetId);
    }

    // Troca de zona e renascimento

    [Fact]
    public void Preference_GoesAlongOnTheZoneChange()
    {
        var zone = CreateZone();
        var (combat, _, inventory, loot) = Player();
        var ana = zone.JoinAt(1, "Ana", 19, 10, combat);
        zone.SetAutoLoot(1, false);

        Assert.True(zone.TryGetTransferState(1, out var carried, out var lastCombatAt, out var skills));
        Assert.Same(loot, carried!.Loot);
        Assert.Equal(combat, carried);
        zone.Leave(1);

        var other = CreateZone(id: "outra-zona");
        other.Arrive(1, ana, "Ana", 19, 10, inCombat: false, carried, lastCombatAt, skills);
        Assert.False(other.AutoLootOf(1));
        _sessions.Sends.Clear();

        Kill(other, 1);

        Assert.Equal(0, inventory.CountOf(Stone));
        Assert.Equal([new ItemLooted(Stone, 1, LootDestination.GroundAutoLootOff)], Sent<ItemLooted>(1));
        Assert.Single(other.LootIds);
    }

    [Fact]
    public void Preference_GoesAlongOnTheRespawn()
    {
        var zone = CreateZone();
        var world = new GameWorld([zone], zone.ZoneId, TextWriter.Null);
        var (combat, _, _, loot) = Player();
        world.JoinAt(1, "Ana", zone.ZoneId, 19, 10, combat);
        world.SetAutoLoot(1, false);
        Assert.Equal([new AutoLootState(false)], Sent<AutoLootState>(1));

        combat.Vitals.TakeDamage(combat.Vitals.MaxHp);
        Assert.True(world.Respawn(1));

        Assert.False(zone.AutoLootOf(1));
        Assert.False(loot.AutoLoot);
    }

    // Passo do ciclo

    [Fact]
    public void GameStep_SetAutoLoot_ReachesTheZoneAndAnswers_AndEachEntryStartsOn()
    {
        var zone = CreateZone();
        var harness = new StepHarness(_clock, _sessions, zone);
        Enter(harness, 1, "Ana");
        Enter(harness, 2, "Bia");
        Assert.True(zone.AutoLootOf(1));
        _sessions.Sends.Clear();

        Send(harness, 1, new SetAutoLoot(false));
        Run(harness);

        Assert.Equal([new AutoLootState(false)], Sent<AutoLootState>(1));
        Assert.Empty(Sent<AutoLootState>(2));
        Assert.False(zone.AutoLootOf(1));
        Assert.True(zone.AutoLootOf(2));
    }

    [Fact]
    public void GameStep_SetAutoLoot_OutsideTheGame_IsIgnored()
    {
        var zone = CreateZone();
        var harness = new StepHarness(_clock, _sessions, zone);
        Assert.True(harness.Commands.TryWrite(IncomingCommand.Connected(1)));
        Send(harness, 1, new ClientHello(Protocol.Version));
        Run(harness);
        _sessions.Sends.Clear();

        Send(harness, 1, new SetAutoLoot(false));
        Run(harness);

        Assert.Empty(Sent<AutoLootState>(1));
    }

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

    private void Run(StepHarness harness)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(Tick));
        harness.Step.Run();
    }

    private static void Send(StepHarness harness, long id, IMessage message) =>
        Assert.True(harness.Commands.TryWrite(IncomingCommand.Received(id, message)));

    private void Enter(StepHarness harness, long id, string name)
    {
        harness.Characters.Seed(harness.Accounts.IdOf(name), name, ZoneId, 19, 10 + (int)id, classId: "dk");
        Assert.True(harness.Commands.TryWrite(IncomingCommand.Connected(id)));
        Send(harness, id, new ClientHello(Protocol.Version));
        Send(harness, id, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword));
        Run(harness);
        Send(harness, id, new EnterWorldRequest(name));
        Run(harness);
    }
}
