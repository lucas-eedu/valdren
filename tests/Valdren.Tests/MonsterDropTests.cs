using Valdren.Server.Parties;
using Valdren.Server.World;
using Valdren.Shared.Data;
using Valdren.Shared.Economy;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Tabela de loot dos monstros (<c>drops</c>, #239): no abate, cada elegível
/// sorteia cada item da lista pelo sorteio da zona; cada sucesso sai pelo
/// ponto único do loot (inventário com auto-loot, chão sem ele ou sem
/// espaço), depois das missões e do ouro. Em grupo, a chance ganha o bônus de
/// loot da zona. Monstro de teste com 10 de vida em (20, 10), numa zona aberta
/// de 80×20; o sorteio fixo devolve 10, então sai o item com chance maior que 10.
/// </summary>
public class MonsterDropTests
{
    private const string Tonic = "tonico-de-cicatriz";
    private const string Infusion = "infusao-de-vigilia";
    private const string Gold = "ouro";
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

    /// <summary>Dados com as classes e os itens reais e o monstro de teste com os <c>drops</c> dados.</summary>
    private static GameData Data(params MonsterDropData[] drops)
    {
        var monster = MonsterTestWorld.Monster("caveira", MonsterBehavior.Defensive, hp: 10)
            with { Drops = drops.Length == 0 ? null : drops };
        return new GameData(TestGameData.Real.Classes, [monster], items: TestGameData.Real.Items);
    }

    private Zone CreateZone(GameData data, FixedCombatRandom random, ZonePartyBonus bonus = default, int goldPerLevel = 0) =>
        Zone.FromMap(
            "zona-de-caca",
            MonsterTestWorld.Map(MonsterTestWorld.Open(80, 20), [MonsterTestWorld.Point(20, 10, "caveira")]) with { PartyBonus = bonus },
            _clock,
            _sessions,
            options: new ZoneOptions { GoldPerMonsterLevel = goldPerLevel },
            random: random,
            gameData: data,
            behaviorRandom: new FixedCombatRandom(0));

    /// <summary>Um DK nível 1 com inventário e preferências de loot próprios.</summary>
    private static (PlayerCombatant Combat, Inventory Inventory) Player(GameData data)
    {
        Assert.True(data.TryGetClass("dk", out var cls));
        var stats = StatCalculator.Compute(cls, 1);
        var inventory = new Inventory(data);
        return (
            new PlayerCombatant(
                1, stats, Vitals.FromStats(stats), cls.BasicAttack, cls.Id, Quests: new QuestLog(), Inventory: inventory, Loot: new LootPreferences()),
            inventory);
    }

    private T[] Sent<T>(long sessionId) => _sessions.SentTo(sessionId).OfType<T>().ToArray();

    /// <summary>Abate o monstro com o jogador da sessão (adjacente) e devolve o nível dele.</summary>
    private int Kill(Zone zone, long sessionId)
    {
        var monster = Assert.Single(zone.MonsterIds);
        Assert.True(zone.TryGetMonster(monster, out var info));
        zone.SetTarget(sessionId, monster);
        _clock.Advance(TimeSpan.FromMilliseconds(Tick));
        zone.Step();
        Assert.Empty(zone.MonsterIds);
        return info.Level;
    }

    private static int LootRolls(FixedCombatRandom random) => random.Calls.Count(c => c == (0, 100));

    [Fact]
    public void Solo_EachDropIsRolled_OnlyTheOnesAboveTheRollComeOut_IntoTheInventory()
    {
        var data = Data(new MonsterDropData(Tonic, 11, 2), new MonsterDropData(Infusion, 10, 1));
        var random = new FixedCombatRandom(10);
        var zone = CreateZone(data, random);
        var (combat, inventory) = Player(data);
        zone.JoinAt(1, "Ana", 19, 10, combat);
        _sessions.Sends.Clear();

        Kill(zone, 1);

        Assert.Equal(2, LootRolls(random));
        Assert.Equal(2, inventory.CountOf(Tonic));
        Assert.Equal(0, inventory.CountOf(Infusion));
        Assert.Equal([new ItemLooted(Tonic, 2, LootDestination.Inventory)], Sent<ItemLooted>(1));
        Assert.Empty(zone.LootIds);
    }

    [Fact]
    public void MonsterWithoutDrops_DoesNotRoll()
    {
        var data = Data();
        var random = new FixedCombatRandom(10);
        var zone = CreateZone(data, random);
        var (combat, inventory) = Player(data);
        zone.JoinAt(1, "Ana", 19, 10, combat);
        _sessions.Sends.Clear();

        Kill(zone, 1);

        Assert.Equal(0, LootRolls(random));
        Assert.Empty(Sent<ItemLooted>(1));
        Assert.Equal(0, inventory.CountOf(Tonic));
    }

    [Fact]
    public void AutoLootOff_TheDropFallsToTheGround_OnTheMonsterTile_OnlyForTheOwner()
    {
        var data = Data(new MonsterDropData(Tonic, 100, 3));
        var zone = CreateZone(data, new FixedCombatRandom(10));
        var (combat, inventory) = Player(data);
        zone.JoinAt(1, "Ana", 19, 10, combat);
        Assert.True(zone.SetAutoLoot(1, false));
        _sessions.Sends.Clear();

        Kill(zone, 1);

        Assert.Equal(0, inventory.CountOf(Tonic));
        Assert.Equal([new ItemLooted(Tonic, 3, LootDestination.GroundAutoLootOff)], Sent<ItemLooted>(1));
        var dropped = Assert.Single(zone.LootIds);
        Assert.True(zone.TryGetLoot(dropped, out var itemId, out var quantity, out var owner));
        Assert.Equal((Tonic, 3, 1L), (itemId, quantity, owner));
        Assert.True(zone.TryGetEntityById(dropped, out var info));
        Assert.Equal((20, 10), (info.X, info.Y));
    }

    [Fact]
    public void FullInventory_TheDropFallsToTheGround()
    {
        var data = Data(new MonsterDropData(Tonic, 100, 1));
        var zone = CreateZone(data, new FixedCombatRandom(10));
        var (combat, inventory) = Player(data);
        for (var i = 0; i < Inventory.SlotCount; i++)
        {
            Assert.True(inventory.TryAdd(Letter, 1).Success);
        }

        zone.JoinAt(1, "Ana", 19, 10, combat);
        _sessions.Sends.Clear();

        Kill(zone, 1);

        Assert.Equal(0, inventory.CountOf(Tonic));
        Assert.Equal([new ItemLooted(Tonic, 1, LootDestination.GroundInventoryFull)], Sent<ItemLooted>(1));
        Assert.Single(zone.LootIds);
    }

    [Fact]
    public void PlayerWithoutInventory_GetsNothing_ButTheRollHappens()
    {
        var data = Data(new MonsterDropData(Tonic, 100, 1));
        var random = new FixedCombatRandom(10);
        var zone = CreateZone(data, random);
        zone.JoinAt(1, "Ana", 19, 10, MonsterTestWorld.Combatant("dk"));
        _sessions.Sends.Clear();

        Kill(zone, 1);

        Assert.Equal(1, LootRolls(random));
        Assert.Empty(Sent<ItemLooted>(1));
        Assert.Empty(zone.LootIds);
    }

    /// <summary>Em grupo, cada elegível sorteia a própria tabela, na ordem dos elegíveis.</summary>
    [Fact]
    public void Group_EachEligibleRollsItsOwnDrops()
    {
        var data = Data(new MonsterDropData(Tonic, 11, 1), new MonsterDropData(Infusion, 50, 2));
        var random = new FixedCombatRandom(10);
        var zone = CreateZone(data, random);
        zone.SetParties(new FixedParties([1, 2]));
        var (ana, anaBag) = Player(data);
        var (bia, biaBag) = Player(data);
        zone.JoinAt(1, "Ana", 19, 10, ana);
        zone.JoinAt(2, "Bia", 21, 10, bia);
        _sessions.Sends.Clear();

        Kill(zone, 1);

        Assert.Equal(4, LootRolls(random));
        foreach (var (session, bag) in new[] { (1L, anaBag), (2L, biaBag) })
        {
            Assert.Equal(1, bag.CountOf(Tonic));
            Assert.Equal(2, bag.CountOf(Infusion));
            Assert.Equal(
                [new ItemLooted(Tonic, 1, LootDestination.Inventory), new ItemLooted(Infusion, 2, LootDestination.Inventory)],
                Sent<ItemLooted>(session));
        }

        var firstAna = _sessions.Sends.FindIndex(s => s.SessionId == 1 && s.Message is ItemLooted);
        var firstBia = _sessions.Sends.FindIndex(s => s.SessionId == 2 && s.Message is ItemLooted);
        Assert.True(firstAna < firstBia);
    }

    /// <summary>
    /// Bônus de loot da zona (+50): em grupo, a chance 8 vira ⌊8 × 1,5⌋ = 12 e
    /// passa do sorteio 10; solo, na mesma zona, fica 8 e não sai; em grupo
    /// numa zona sem bônus, também não.
    /// </summary>
    [Theory]
    [InlineData(true, 50, 1)]
    [InlineData(false, 50, 0)]
    [InlineData(true, 0, 0)]
    public void ZoneLootBonus_OnlyInGroup(bool group, int lootBonus, int expected)
    {
        var data = Data(new MonsterDropData(Tonic, 8, 1));
        var zone = CreateZone(data, new FixedCombatRandom(10), new ZonePartyBonus(30, lootBonus));
        if (group)
        {
            zone.SetParties(new FixedParties([1, 2]));
        }

        var (ana, anaBag) = Player(data);
        var (bia, biaBag) = Player(data);
        zone.JoinAt(1, "Ana", 19, 10, ana);
        zone.JoinAt(2, "Bia", 21, 10, bia);
        _sessions.Sends.Clear();

        Kill(zone, 1);

        Assert.Equal(expected, anaBag.CountOf(Tonic));
        Assert.Equal(group ? expected : 0, biaBag.CountOf(Tonic));
    }

    /// <summary>Por elegível: ouro antes dos drops; o ouro é o mesmo com e sem bônus de grupo na zona.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(30, 50)]
    public void Gold_ComesBeforeTheDrops_AndHasNoPartyBonus(int experienceBonus, int lootBonus)
    {
        var data = Data(new MonsterDropData(Tonic, 100, 1));
        var zone = CreateZone(data, new FixedCombatRandom(10), new ZonePartyBonus(experienceBonus, lootBonus), goldPerLevel: 3);
        zone.SetParties(new FixedParties([1, 2]));
        var (ana, anaBag) = Player(data);
        var (bia, biaBag) = Player(data);
        zone.JoinAt(1, "Ana", 19, 10, ana);
        zone.JoinAt(2, "Bia", 21, 10, bia);
        _sessions.Sends.Clear();

        var level = Kill(zone, 1);

        var gold = EconomyRules.GoldShare(level, 2, 3);
        foreach (var (session, bag) in new[] { (1L, anaBag), (2L, biaBag) })
        {
            Assert.Equal(gold, bag.CountOf(Gold));
            Assert.Equal(1, bag.CountOf(Tonic));
            Assert.Equal(
                [new ItemLooted(Gold, gold, LootDestination.Inventory), new ItemLooted(Tonic, 1, LootDestination.Inventory)],
                Sent<ItemLooted>(session));
        }
    }

    /// <summary>
    /// Ajudante chamado por chefe sai sem loot: o Saqueador real ganha uma
    /// tabela de chance 100 e o Brask o chama a 50%; abater o ajudante não dá nada.
    /// </summary>
    [Fact]
    public void BossHelper_Killed_GivesNoDrops()
    {
        var real = TestGameData.Real;
        var data = new GameData(
            real.Classes,
            real.Monsters.Select(m => m.Id == "saqueador" ? m with { Drops = [new MonsterDropData(Tonic, 100, 1)] } : m),
            real.Levels,
            real.Skills,
            real.Items,
            real.Dialogs,
            real.Npcs,
            real.Quests);
        Assert.True(data.TryGetMonster("brask-o-meio-nome", out var braskData));
        var zone = Zone.FromMap(
            "zona-dos-chefes",
            MonsterTestWorld.Map(
                MonsterTestWorld.Open(60, 40),
                [MonsterTestWorld.Point(30, 20, braskData.Id, level: braskData.MinLevel)]),
            _clock,
            _sessions,
            random: new FixedCombatRandom(10),
            gameData: data,
            behaviorRandom: new FixedCombatRandom(0));
        var brask = Assert.Single(zone.MonsterIds);
        Assert.True(data.TryGetClass("dk", out var cls));
        var stats = StatCalculator.Compute(cls, 30);
        var inventory = new Inventory(data);
        zone.JoinAt(
            1,
            "Ana",
            31,
            20,
            new PlayerCombatant(30, stats, Vitals.FromStats(stats), cls.BasicAttack, cls.Id, Quests: new QuestLog(), Inventory: inventory));

        AdvanceUntil(
            zone,
            () => zone.TryGetMonster(brask, out var info) && (long)info.CurrentHp * 2 <= info.MaxHp,
            () => zone.SetTarget(1, brask));
        var helper = zone.GetBossHelpers(brask)[0];
        _sessions.Sends.Clear();

        AdvanceUntil(zone, () => !zone.TryGetMonster(helper, out _), () => zone.SetTarget(1, helper));

        Assert.Empty(Sent<ItemLooted>(1));
        Assert.Equal(0, inventory.CountOf(Tonic));
        Assert.Empty(zone.LootIds);
    }

    private void AdvanceUntil(Zone zone, Func<bool> condition, Action beforeEachStep)
    {
        for (var t = 0; t < 60000 && !condition(); t += Tick)
        {
            beforeEachStep();
            _clock.Advance(TimeSpan.FromMilliseconds(Tick));
            zone.Step();
        }

        Assert.True(condition(), "A condição não aconteceu no tempo esperado.");
    }
}
