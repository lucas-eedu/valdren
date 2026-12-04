using Valdren.Server.Parties;
using Valdren.Server.World;
using Valdren.Shared.Economy;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// A fonte de ouro (#237): cada elegível do abate recebe a parte de ouro pelo
/// ponto único do loot, depois das missões dele, com
/// <see cref="ZoneOptions.GoldPerMonsterLevel"/> maior que 0. Rato de teste
/// em (20, 10), numa zona aberta de 80×20.
/// </summary>
public class GoldDropTests
{
    private const string Gold = "ouro";
    private const string Stone = "pedra-com-marca";
    private const string Letter = "carta-do-comprador";
    private const int Tick = 50;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();

    /// <summary>Grupos fixos: cada grupo é a lista das sessões, nesta ordem.</summary>
    private sealed class FixedParties(params long[][] parties) : IPartyLookup
    {
        public IReadOnlyList<long> MembersOf(long sessionId) =>
            parties.FirstOrDefault(p => p.Contains(sessionId)) ?? [];
    }

    private Zone CreateZone(int goldPerLevel) =>
        Zone.FromMap(
            "zona-de-missoes",
            MonsterTestWorld.Map(
                MonsterTestWorld.Open(80, 20),
                [new ZonePoint(1, 1, ZonePointType.Entry, null), new ZonePoint(20, 10, ZonePointType.Monster, "rato-de-teste")]),
            _clock,
            _sessions,
            options: new ZoneOptions { GoldPerMonsterLevel = goldPerLevel },
            random: new FixedCombatRandom(10),
            gameData: TestQuests.Data,
            behaviorRandom: new FixedCombatRandom(0));

    /// <summary>Um DK com inventário e preferências de loot próprios; com <paramref name="collect"/>, com <c>teste-coletar</c> ativa.</summary>
    private static (PlayerCombatant Combat, Inventory Inventory) Player(bool collect = false)
    {
        Assert.True(TestQuests.Data.TryGetClass("dk", out var cls));
        var stats = StatCalculator.Compute(cls, 1);
        QuestProgressEntry[] active = collect ? [new QuestProgressEntry("teste-coletar", [0])] : [];
        var log = new QuestLog(active);
        var inventory = new Inventory(TestQuests.Data);
        return (
            new PlayerCombatant(
                1, stats, Vitals.FromStats(stats), cls.BasicAttack, cls.Id, Quests: log, Inventory: inventory, Loot: new LootPreferences()),
            inventory);
    }

    private T[] Sent<T>(long sessionId) => _sessions.SentTo(sessionId).OfType<T>().ToArray();

    /// <summary>Abate o rato com o jogador da sessão (adjacente) e devolve o nível dele.</summary>
    private int Kill(Zone zone, long sessionId)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(1500));
        zone.Step();
        var monster = Assert.Single(zone.MonsterIds);
        Assert.True(zone.TryGetMonster(monster, out var info));
        zone.SetTarget(sessionId, monster);
        _clock.Advance(TimeSpan.FromMilliseconds(Tick));
        zone.Step();
        Assert.Empty(zone.MonsterIds);
        return info.Level;
    }

    [Fact]
    public void Kill_GivesTheGoldToTheInventory_AfterTheQuestDrop()
    {
        var zone = CreateZone(3);
        var (combat, inventory) = Player(collect: true);
        zone.JoinAt(1, "Ana", 19, 10, combat);
        _sessions.Sends.Clear();

        var level = Kill(zone, 1);

        var gold = EconomyRules.GoldShare(level, 1, 3);
        Assert.True(gold >= 3);
        Assert.Equal(gold, inventory.CountOf(Gold));
        Assert.Equal(
            [new ItemLooted(Stone, 1, LootDestination.Inventory), new ItemLooted(Gold, gold, LootDestination.Inventory)],
            Sent<ItemLooted>(1));
        Assert.Contains(new InventorySlotChanged(1, Gold, gold), _sessions.SentTo(1));
    }

    [Fact]
    public void PartyKill_SplitsTheGoldBetweenTheEligible()
    {
        var zone = CreateZone(3);
        zone.SetParties(new FixedParties([1, 2]));
        var (ana, anaBag) = Player();
        var (bia, biaBag) = Player();
        zone.JoinAt(1, "Ana", 19, 10, ana);
        zone.JoinAt(2, "Bia", 21, 10, bia);
        _sessions.Sends.Clear();

        var level = Kill(zone, 1);

        var share = EconomyRules.GoldShare(level, 2, 3);
        Assert.Equal(share, anaBag.CountOf(Gold));
        Assert.Equal(share, biaBag.CountOf(Gold));
        Assert.Equal([new ItemLooted(Gold, share, LootDestination.Inventory)], Sent<ItemLooted>(1));
        Assert.Equal([new ItemLooted(Gold, share, LootDestination.Inventory)], Sent<ItemLooted>(2));
    }

    [Fact]
    public void FullInventory_TheGoldFallsToTheGround()
    {
        var zone = CreateZone(3);
        var (combat, inventory) = Player();
        for (var i = 0; i < Inventory.SlotCount; i++)
        {
            Assert.True(inventory.TryAdd(Letter, 1).Success);
        }

        zone.JoinAt(1, "Ana", 19, 10, combat);
        _sessions.Sends.Clear();

        var level = Kill(zone, 1);

        var gold = EconomyRules.GoldShare(level, 1, 3);
        Assert.Equal(0, inventory.CountOf(Gold));
        Assert.Equal([new ItemLooted(Gold, gold, LootDestination.GroundInventoryFull)], Sent<ItemLooted>(1));
        Assert.True(zone.TryGetLoot(Assert.Single(zone.LootIds), out var itemId, out var quantity, out var owner));
        Assert.Equal((Gold, gold, 1L), (itemId, quantity, owner));
    }

    [Fact]
    public void AutoLootOff_TheGoldFallsToTheGround()
    {
        var zone = CreateZone(3);
        var (combat, inventory) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        Assert.True(zone.SetAutoLoot(1, false));
        _sessions.Sends.Clear();

        var level = Kill(zone, 1);

        Assert.Equal(0, inventory.CountOf(Gold));
        Assert.Equal(
            [new ItemLooted(Gold, EconomyRules.GoldShare(level, 1, 3), LootDestination.GroundAutoLootOff)],
            Sent<ItemLooted>(1));
        Assert.Single(zone.LootIds);
    }

    [Fact]
    public void DefaultZero_GivesNoGold()
    {
        Assert.Equal(0, new ZoneOptions().GoldPerMonsterLevel);
        var zone = CreateZone(0);
        var (combat, inventory) = Player();
        zone.JoinAt(1, "Ana", 19, 10, combat);
        _sessions.Sends.Clear();

        Kill(zone, 1);

        Assert.Equal(0, inventory.CountOf(Gold));
        Assert.Empty(Sent<ItemLooted>(1));
        Assert.Empty(zone.LootIds);
    }

    [Fact]
    public void Validate_RejectsNegativeGold()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZoneOptions { GoldPerMonsterLevel = -1 }.Validate());
    }
}
