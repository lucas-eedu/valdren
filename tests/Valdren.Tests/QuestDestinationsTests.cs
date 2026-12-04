using Valdren.Shared.Data;
using Valdren.Shared.Quests;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Destino da caminhada automática pelo objetivo atual da missão (#228):
/// NPC de <c>falar</c>, área dos pontos <c>monstro</c>, pontos <c>coleta</c>
/// (ou os monstros das quedas), ponto <c>local</c> com o raio e o NPC da
/// entrega com tudo cumprido.
/// </summary>
public class QuestDestinationsTests
{
    private const string Vila = "vila";
    private const string Campo = "campo";

    private static readonly GameData Data = new(
        [],
        [Monster("lobo", "Lobo"), Monster("chefe-lobo", "Lobo Alfa"), Monster("corvo", "Corvo")],
        items: [Item("pena", "Pena"), Item("erva", "Erva")],
        npcs: [new NpcData("capita", "Capitã", "d"), new NpcData("ferreira", "Ferreira", "d")],
        quests:
        [
            Quest("falar", new QuestObjectiveData(QuestObjectiveType.Talk, NpcId: "ferreira")),
            Quest("derrotar", new QuestObjectiveData(QuestObjectiveType.Defeat, MonsterId: "lobo", Count: 3)),
            Quest("chefe", new QuestObjectiveData(QuestObjectiveType.Boss, MonsterId: "chefe-lobo")),
            Quest("coletar", new QuestObjectiveData(QuestObjectiveType.Collect, ItemId: "erva", Count: 2)),
            Quest(
                "coletar-queda",
                new QuestObjectiveData(QuestObjectiveType.Collect, ItemId: "pena", Count: 2, Drops: [new QuestDropData("corvo", 50)])),
            Quest("ir", new QuestObjectiveData(QuestObjectiveType.GoTo, LocalId: "torre")),
            Quest(
                "varios",
                new QuestObjectiveData(QuestObjectiveType.Talk, NpcId: "ferreira"),
                new QuestObjectiveData(QuestObjectiveType.Defeat, MonsterId: "lobo", Count: 2),
                new QuestObjectiveData(QuestObjectiveType.GoTo, LocalId: "torre")),
            Quest("sem-ponto", new QuestObjectiveData(QuestObjectiveType.GoTo, LocalId: "lugar-nenhum")),
        ]);

    private static readonly Dictionary<string, ZoneMap> Zones = new(StringComparer.Ordinal)
    {
        [Vila] = Map(
            new ZonePoint(5, 5, ZonePointType.Npc, "capita"),
            new ZonePoint(10, 4, ZonePointType.Npc, "ferreira")),
        [Campo] = Map(
            new ZonePoint(20, 20, ZonePointType.Monster, "lobo", Quantity: 3, Radius: 4),
            new ZonePoint(30, 10, ZonePointType.Monster, "lobo", Radius: 2),
            new ZonePoint(40, 40, ZonePointType.Monster, "chefe-lobo", Radius: 1),
            new ZonePoint(12, 30, ZonePointType.Monster, "corvo", Radius: 3),
            new ZonePoint(8, 8, ZonePointType.Gather, "erva"),
            new ZonePoint(9, 12, ZonePointType.Gather, "erva"),
            new ZonePoint(45, 5, ZonePointType.Local, "torre", Radius: 2)),
    };

    private static MonsterData Monster(string id, string name) => TestGameData.Real.Monsters[0] with { Id = id, Name = name };

    private static ItemData Item(string id, string name) => TestGameData.Real.Items[0] with { Id = id, Name = name };

    private static QuestData Quest(string id, params QuestObjectiveData[] objectives) =>
        new(id, "Missão " + id, QuestCategory.Main, "o", "p", "c", "capita", "capita", 1, [], objectives);

    private static ZoneMap Map(params ZonePoint[] points)
    {
        const int size = 50;
        var grid = ZoneGrid.FromRows(Enumerable.Repeat(new string('.', size), size).ToArray());
        var layer = ZoneTileLayer.FromGids(size, size, new uint[size * size]);
        return new ZoneMap(grid, [], points, layer, layer, []);
    }

    private static QuestData Q(string id)
    {
        Assert.True(Data.TryGetQuest(id, out var quest));
        return quest;
    }

    [Fact]
    public void Talk_GoesNextToTheNpc()
    {
        var destination = QuestDestinations.For(Q("falar"), [0], Data, Zones);

        Assert.NotNull(destination);
        Assert.Equal("ferreira", destination.NpcId);
        Assert.Equal("Ferreira", destination.DisplayName);
        Assert.Equal([Vila], destination.Areas.Keys);
        Assert.Equal([TileBounds.Around(10, 4, 1)], destination.Areas[Vila]);
        Assert.Equal([(10, 4)], destination.NpcTiles[Vila]);
    }

    [Fact]
    public void Defeat_GoesToEverySpawnAreaOfTheMonster()
    {
        var destination = QuestDestinations.For(Q("derrotar"), [1], Data, Zones);

        Assert.NotNull(destination);
        Assert.Null(destination.NpcId);
        Assert.Equal("Lobo", destination.DisplayName);
        Assert.Equal([TileBounds.Around(20, 20, 4), TileBounds.Around(30, 10, 2)], destination.Areas[Campo]);
    }

    [Fact]
    public void Boss_GoesToTheBossSpawn()
    {
        var destination = QuestDestinations.For(Q("chefe"), [0], Data, Zones);

        Assert.NotNull(destination);
        Assert.Equal("Lobo Alfa", destination.DisplayName);
        Assert.Equal([TileBounds.Around(40, 40, 1)], destination.Areas[Campo]);
    }

    [Fact]
    public void Collect_GoesNextToTheGatherPoints()
    {
        var destination = QuestDestinations.For(Q("coletar"), [0], Data, Zones);

        Assert.NotNull(destination);
        Assert.Equal("Erva", destination.DisplayName);
        Assert.Equal([TileBounds.Around(8, 8, 1), TileBounds.Around(9, 12, 1)], destination.Areas[Campo]);
    }

    [Fact]
    public void CollectWithoutGatherPoints_GoesToTheDropMonsters()
    {
        var destination = QuestDestinations.For(Q("coletar-queda"), [1], Data, Zones);

        Assert.NotNull(destination);
        Assert.Equal("Pena", destination.DisplayName);
        Assert.Equal([TileBounds.Around(12, 30, 3)], destination.Areas[Campo]);
    }

    [Fact]
    public void GoTo_UsesTheLocalRadius()
    {
        var destination = QuestDestinations.For(Q("ir"), [0], Data, Zones);

        Assert.NotNull(destination);
        Assert.Equal("Missão ir", destination.DisplayName);
        Assert.Equal([TileBounds.Around(45, 5, 2)], destination.Areas[Campo]);
    }

    [Fact]
    public void AllDone_GoesToTheReceiver()
    {
        var destination = QuestDestinations.For(Q("derrotar"), [3], Data, Zones);

        Assert.NotNull(destination);
        Assert.Equal("capita", destination.NpcId);
        Assert.Equal([TileBounds.Around(5, 5, 1)], destination.Areas[Vila]);
    }

    [Theory]
    [InlineData(new[] { 0, 0, 0 }, "ferreira")]
    [InlineData(new[] { 1, 0, 0 }, "lobo")]
    [InlineData(new[] { 1, 1, 0 }, "lobo")]
    [InlineData(new[] { 1, 2, 0 }, "torre")]
    [InlineData(new[] { 0, 2, 1 }, "ferreira")]
    [InlineData(new[] { 1 }, "lobo")]
    public void AlwaysTheFirstIncompleteObjective(int[] progress, string expected)
    {
        var destination = QuestDestinations.For(Q("varios"), progress, Data, Zones);

        Assert.NotNull(destination);
        var name = expected switch
        {
            "ferreira" => "Ferreira",
            "lobo" => "Lobo",
            _ => "Missão varios",
        };
        Assert.Equal(name, destination.DisplayName);
    }

    [Fact]
    public void NoPointInTheMaps_IsNull()
    {
        Assert.Null(QuestDestinations.For(Q("sem-ponto"), [0], Data, Zones));
    }

    [Fact]
    public void UnknownQuest_IsNull()
    {
        Assert.Null(QuestDestinations.For("nao-existe", [0], Data, Zones));
    }

    [Fact]
    public void ReceiverWithoutPoint_IsNull()
    {
        var empty = new Dictionary<string, ZoneMap>(StringComparer.Ordinal) { [Campo] = Zones[Campo] };

        Assert.Null(QuestDestinations.For(Q("falar"), [1], Data, empty));
    }
}
