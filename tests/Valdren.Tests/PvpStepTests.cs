using Valdren.Server;
using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Progression;
using Valdren.Shared.Pvp;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// PvP no passo do ciclo (#238), sem rede nem banco (ver <c>docs/tecnico/pvp.md</c>):
/// a perda dobrada e a queda de item na morte com karma, a queda do karma
/// caçando, o <see cref="KarmaChanged"/>, o salvamento e a relação com a troca.
/// Zona <c>a</c> (20×5, não segura); Ana (sessão 1) e Brann (sessão 2), DKs de
/// nível 20 em (2, 2) e (3, 2).
/// </summary>
public class PvpStepTests
{
    private const string Tonic = "tonico-de-cicatriz";
    private const string Sword = "espada-de-desbravador";
    private const string Letter = "carta-do-comprador";
    private const string Gold = "ouro";
    private const int Tick = 50;

    private readonly CommandQueue _commands = new();
    private readonly FakeAccountAuthenticator _accounts;
    private readonly FakeCharacterRequests _characters;
    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly RecordingSnapshotSink _saver = new();
    private Zone _zone = null!;
    private GameStep _step = null!;

    public PvpStepTests()
    {
        _accounts = new FakeAccountAuthenticator(_commands);
        _characters = new FakeCharacterRequests(_commands);
    }

    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    /// <summary>Monta o mundo com a zona <c>a</c> e o sorteio da queda dado.</summary>
    private void Build(ICombatRandom dropRandom, Zone? zone = null)
    {
        var gate = new HandshakeGate(_clock, _sessions, _accounts, _characters);
        _zone = zone ?? new Zone("a", Open(20, 5), 2, 2, _clock, _sessions, random: new FixedCombatRandom(10));
        _step = new GameStep(
            _commands,
            gate,
            new GameWorld([_zone], _zone.ZoneId, TextWriter.Null),
            _saver,
            _clock,
            TestQuests.Data,
            _sessions,
            random: dropRandom);
    }

    private void Send(long id, IMessage message) => Assert.True(_commands.TryWrite(IncomingCommand.Received(id, message)));

    private void Run(int milliseconds = Tick)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        _step.Run();
    }

    private void Enter(
        long id,
        string name,
        int x,
        int y = 2,
        int level = 20,
        int? hp = null,
        IReadOnlyList<InventoryEntry>? inventory = null,
        IReadOnlyList<EquipmentEntry>? equipment = null)
    {
        _characters.Seed(
            _accounts.IdOf(name), name, _zone.ZoneId, x, y, hp, level: level, inventory: inventory, equipment: equipment);
        Assert.True(_commands.TryWrite(IncomingCommand.Connected(id)));
        Send(id, new ClientHello(Protocol.Version));
        Send(id, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword));
        Run();
        Send(id, new EnterWorldRequest(name));
        Run();
    }

    private OnlineCharacter Online(long id)
    {
        Assert.True(_step.Online.TryGet(id, out var character));
        return character;
    }

    private int EntityOf(long id)
    {
        Assert.True(_zone.TryGetEntity(id, out var info));
        return info.EntityId;
    }

    private T[] Sent<T>(long id) => _sessions.SentTo(id).OfType<T>().ToArray();

    /// <summary>Ana com o karma e a experiência dados e Brann; Brann bate em Ana até ela morrer (Ana entra com vida 1).</summary>
    private void KillAnaByBrann(int anaKarma, long anaExperience = 0, bool forced = false)
    {
        var ana = Online(1);
        ana.Pvp.Karma = anaKarma;
        ana.SetProgress(ana.Level, anaExperience, ana.Stats);
        Run();
        _sessions.Sends.Clear();
        _saver.Submitted.Clear();

        Send(2, forced ? new ForceAttack(EntityOf(1)) : new SelectTarget(EntityOf(1)));
        Run();
        Assert.True(Online(1).Vitals.IsDead);
    }

    // Entrada

    [Fact]
    public void EnterWorld_SendsTheKarmaRightAfterThePlayerStatus()
    {
        Build(new FixedCombatRandom(50));
        Enter(1, "Ana", 2);

        var sent = _sessions.SentTo(1);
        var status = Array.FindIndex(sent, m => m is PlayerStatus);
        Assert.Equal(new KarmaChanged(0), sent[status + 1]);
        Assert.Equal(0, Online(1).Pvp.Karma);
    }

    // Perda de experiência

    [Fact]
    public void DeathWithKarma_LosesTheDoubleOfTheExperience()
    {
        Build(new FixedCombatRandom(50));
        Enter(1, "Ana", 2, hp: 1);
        Enter(2, "Brann", 3);
        var experience = TestQuests.Data.ExperienceToNext(20) / 2;

        KillAnaByBrann(300, experience);

        var loss = ExperienceRules.DeathLoss(TestQuests.Data, 20, experience, 200);
        Assert.True(loss > ExperienceRules.DeathLoss(TestQuests.Data, 20, experience));
        Assert.Equal([new ExperienceLost(loss)], Sent<ExperienceLost>(1));
        Assert.Equal(experience - loss, Online(1).Experience);
        Assert.Equal(300, Online(1).Pvp.Karma); // o karma não cai ao morrer
        Assert.Equal(0, Online(2).Pvp.Karma); // Ana tinha karma: Brann não ganha
        Assert.Empty(Sent<ItemDroppedOnDeath>(1)); // o sorteio falhou
    }

    [Fact]
    public void PvpDeathWithoutKarma_LosesTheNormalExperience_AndTheKillerGetsKarmaAndIsSaved()
    {
        Build(new FixedCombatRandom(0));
        Enter(1, "Ana", 2, hp: 1, inventory: [new InventoryEntry(0, Tonic, 5)]);
        Enter(2, "Brann", 3);
        var experience = TestQuests.Data.ExperienceToNext(20) / 2;

        KillAnaByBrann(0, experience, forced: true);

        var loss = ExperienceRules.DeathLoss(TestQuests.Data, 20, experience);
        Assert.Equal([new ExperienceLost(loss)], Sent<ExperienceLost>(1));
        Assert.Equal([new InventoryEntry(0, Tonic, 5)], Online(1).Inventory.ToEntries()); // sem karma, nada cai
        Assert.Empty(Sent<ItemDroppedOnDeath>(1));

        Assert.Equal(PvpRules.KarmaPerKill, Online(2).Pvp.Karma);
        Assert.Equal([new KarmaChanged(PvpRules.KarmaPerKill)], Sent<KarmaChanged>(2));
        Assert.Empty(Sent<KarmaChanged>(1));
        Assert.Contains(_saver.Submitted, s => s.CharacterId == 2 && s.Karma == PvpRules.KarmaPerKill);
        Assert.Contains(new EntityPvpStatus(EntityOf(2), PvpStatus.Karma), _sessions.SentTo(1));
    }

    // Queda de item

    [Fact]
    public void DeathWithKarma_DropsTheWholeInventoryStack_FreeOnTheGround_AndTheSaveHasItOut()
    {
        Build(new FixedCombatRandom(0));
        Enter(1, "Ana", 2, hp: 1, inventory: [new InventoryEntry(4, Tonic, 5), new InventoryEntry(6, Tonic, 2)]);
        Enter(2, "Brann", 3);

        KillAnaByBrann(300);

        Assert.Equal([new InventoryEntry(6, Tonic, 2)], Online(1).Inventory.ToEntries());
        Assert.Contains(new InventorySlotChanged(4, string.Empty, 0), _sessions.SentTo(1));
        Assert.Equal([new ItemDroppedOnDeath(Tonic, 5)], Sent<ItemDroppedOnDeath>(1));
        var dropped = Assert.Single(_zone.LootIds);
        Assert.True(_zone.TryGetLoot(dropped, out var itemId, out var quantity, out var owner));
        Assert.Equal((Tonic, 5, 0L), (itemId, quantity, owner));
        Assert.True(_zone.TryGetEntityById(dropped, out var info));
        Assert.Equal((2, 2), (info.X, info.Y));

        var saved = _saver.Submitted.Last(s => s.CharacterId == 1);
        Assert.Equal([new InventoryEntry(6, Tonic, 2)], saved.Inventory);
        Assert.Equal(300, saved.Karma);

        // Sem dono: Brann pega.
        Send(2, new InteractWithEntity(dropped));
        Run();
        Assert.Equal(5, Online(2).Inventory.CountOf(Tonic));
        Assert.Empty(_zone.LootIds);
    }

    [Fact]
    public void DeathWithKarma_CanDropTheEquippedItem_WithTheStatsAndTheAppearance()
    {
        Build(new FixedCombatRandom(0));
        Enter(1, "Ana", 2, hp: 1, equipment: [new EquipmentEntry(EquipmentSlot.MainHand, Sword)]);
        Enter(2, "Brann", 3);
        var attackBefore = Online(1).Stats.PhysicalAttack;

        KillAnaByBrann(300);

        Assert.Null(Online(1).Equipment[EquipmentSlot.MainHand]);
        Assert.True(Online(1).Stats.PhysicalAttack < attackBefore);
        Assert.Equal([new ItemDroppedOnDeath(Sword, 1)], Sent<ItemDroppedOnDeath>(1));
        Assert.Contains(Sent<EntityAppearance>(2), a => a.EntityId == EntityOf(1) && a.Slots.All(s => s.Length == 0));
        Assert.Empty(Sent<EquipmentRejected>(1));
        Assert.True(_zone.TryGetLoot(Assert.Single(_zone.LootIds), out var itemId, out _, out var owner));
        Assert.Equal((Sword, 0L), (itemId, owner));
        Assert.Empty(_saver.Submitted.Last(s => s.CharacterId == 1).Equipment);
    }

    [Fact]
    public void DeathWithKarma_WhenTheRollFails_NothingDrops()
    {
        Build(new FixedCombatRandom(PvpRules.DropChancePercent));
        Enter(1, "Ana", 2, hp: 1, inventory: [new InventoryEntry(0, Tonic, 5)]);
        Enter(2, "Brann", 3);

        KillAnaByBrann(300);

        Assert.Equal([new InventoryEntry(0, Tonic, 5)], Online(1).Inventory.ToEntries());
        Assert.Empty(Sent<ItemDroppedOnDeath>(1));
        Assert.Empty(_zone.LootIds);
    }

    [Fact]
    public void QuestItemAndGold_NeverDrop()
    {
        Build(new FixedCombatRandom(0));
        Enter(1, "Ana", 2, hp: 1, inventory: [new InventoryEntry(0, Letter, 1), new InventoryEntry(1, Gold, 100)]);
        Enter(2, "Brann", 3);

        KillAnaByBrann(300);

        Assert.Equal([new InventoryEntry(0, Letter, 1), new InventoryEntry(1, Gold, 100)], Online(1).Inventory.ToEntries());
        Assert.Empty(Sent<ItemDroppedOnDeath>(1));
        Assert.Empty(_zone.LootIds);
    }

    // Queda do karma

    [Fact]
    public void MonsterKill_LowersTheKarma_BackToNormal_AndTheGoldStillArrives()
    {
        var zone = Zone.FromMap(
            "zona-de-missoes",
            MonsterTestWorld.Map(
                MonsterTestWorld.Open(80, 20),
                [new ZonePoint(1, 1, ZonePointType.Entry, null), new ZonePoint(20, 10, ZonePointType.Monster, "rato-de-teste")]),
            _clock,
            _sessions,
            options: new ZoneOptions { GoldPerMonsterLevel = 3 },
            random: new FixedCombatRandom(10),
            gameData: TestQuests.Data,
            behaviorRandom: new FixedCombatRandom(0));
        Build(new FixedCombatRandom(50), zone);
        Enter(1, "Ana", 19, 10, level: 1);
        Online(1).Pvp.Karma = PvpRules.KarmaPerMonsterKill;
        Run(1500);
        Assert.Equal(PvpStatus.Karma, _zone.PvpStatusOf(1));
        _sessions.Sends.Clear();

        Send(1, new SelectTarget(Assert.Single(_zone.MonsterIds)));
        Run();

        Assert.Empty(_zone.MonsterIds);
        Assert.Equal(0, Online(1).Pvp.Karma);
        Assert.Equal([new KarmaChanged(0)], Sent<KarmaChanged>(1));
        Assert.Equal(PvpStatus.Normal, _zone.PvpStatusOf(1));
        Assert.Equal(new EntityPvpStatus(EntityOf(1), PvpStatus.Normal), Sent<EntityPvpStatus>(1).Last());
        Assert.True(Online(1).Inventory.CountOf(Gold) > 0);
    }

    // Troca

    [Fact]
    public void PvpHit_CancelsTheOpenTradeForCombat()
    {
        Build(new FixedCombatRandom(50));
        Enter(1, "Ana", 2);
        Enter(2, "Brann", 3);
        Send(1, new TradeRequest(EntityOf(2), null));
        Run();
        Send(2, new TradeRequestResponse(true));
        Run();
        Assert.True(_step.Trades.IsTrading(1));
        _sessions.Sends.Clear();

        Send(2, new ForceAttack(EntityOf(1)));
        Run();

        Assert.Single(Sent<EntityDamaged>(1));
        Assert.False(_step.Trades.IsTrading(1));
        Assert.Equal([new TradeClosed("Brann", TradeCloseReason.InCombat)], Sent<TradeClosed>(1));
        Assert.Equal([new TradeClosed("Ana", TradeCloseReason.InCombat)], Sent<TradeClosed>(2));
    }

    [Fact]
    public void PlayerWithKarma_CanStillRequestATrade()
    {
        Build(new FixedCombatRandom(50));
        Enter(1, "Ana", 2);
        Enter(2, "Brann", 3);
        Online(1).Pvp.Karma = 300;
        _sessions.Sends.Clear();

        Send(1, new TradeRequest(EntityOf(2), null));
        Run();

        Assert.Single(Sent<TradeRequestReceived>(2));
        Assert.Empty(Sent<TradeRejected>(1));
    }
}
