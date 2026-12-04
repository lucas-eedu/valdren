using Valdren.Server.World;
using Valdren.Shared.Data;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Ponto do primeiro acesso (#223): a missão 1 e o tile em frente ao NPC que a
/// dá, com a volta ao ponto de entrada da zona inicial. Mapas de teste de
/// 20×20 com a entrada em (1, 1) e a Capitã Mareth Ivenn em (10, 10), com os
/// dados reais (missão 1 = <c>chegada-a-tharn</c>), e o mundo real.
/// </summary>
public class FirstAccessPointTests
{
    private const string Mareth = "mareth-ivenn";
    private const string FirstQuest = "chegada-a-tharn";

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly EntityIdAllocator _ids = new();
    private readonly StringWriter _log = new();

    private string[] LogLines => _log.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Grade 20×20 livre, com os tiles dados bloqueados.</summary>
    private static ZoneGrid Grid(params (int X, int Y)[] blocked)
    {
        var rows = new string[20];
        for (var y = 0; y < rows.Length; y++)
        {
            var row = new char[20];
            for (var x = 0; x < row.Length; x++)
            {
                row[x] = blocked.Contains((x, y)) ? '#' : '.';
            }

            rows[y] = new string(row);
        }

        return ZoneGrid.FromRows(rows);
    }

    private Zone CreateZone(
        string id,
        ZoneGrid grid,
        IReadOnlyList<ZonePoint> points,
        IReadOnlyList<ZoneExit>? exits = null,
        GameData? data = null) =>
        Zone.FromMap(
            id,
            MonsterTestWorld.Map(grid, points, exits),
            _clock,
            _sessions,
            ids: _ids,
            gameData: data ?? TestGameData.Real);

    private Zone StartZone(ZoneGrid grid, IReadOnlyList<ZoneExit>? exits = null, params ZonePoint[] extra) =>
        CreateZone(
            "zona-inicial",
            grid,
            [new(1, 1, ZonePointType.Entry, null), new(10, 10, ZonePointType.Npc, Mareth), .. extra],
            exits);

    private FirstAccessPoint Resolve(Zone start, params Zone[] others) =>
        FirstAccessPoint.Resolve(start, [start, .. others], TestGameData.Real, _log);

    [Fact]
    public void FirstMainQuest_RealData_IsChegadaATharnGivenByMareth()
    {
        var quest = FirstAccessPoint.FirstMainQuest(TestGameData.Real);

        Assert.NotNull(quest);
        Assert.Equal(FirstQuest, quest.Id);
        Assert.Equal(Mareth, quest.GiverNpcId);
        Assert.Equal(QuestCategory.Main, quest.Category);
        Assert.Empty(quest.RequiredQuests);
    }

    [Fact]
    public void Resolve_SouthFree_IsTheTileSouthOfTheNpc()
    {
        var start = StartZone(Grid());

        Assert.Equal(new FirstAccessPoint("zona-inicial", 10, 11, FirstQuest), Resolve(start));
        Assert.Empty(LogLines);
    }

    [Fact]
    public void Resolve_SouthBlocked_IsTheEastTile()
    {
        var start = StartZone(Grid((10, 11)));

        Assert.Equal(new FirstAccessPoint("zona-inicial", 11, 10, FirstQuest), Resolve(start));
        Assert.Empty(LogLines);
    }

    [Fact]
    public void Resolve_SouthAndEastBlocked_IsTheWestTile_ThenTheNorth()
    {
        Assert.Equal(
            new FirstAccessPoint("zona-inicial", 9, 10, FirstQuest),
            Resolve(StartZone(Grid((10, 11), (11, 10)))));
        Assert.Equal(
            new FirstAccessPoint("zona-inicial", 10, 9, FirstQuest),
            Resolve(StartZone(Grid((10, 11), (11, 10), (9, 10)))));
    }

    [Fact]
    public void Resolve_SouthIsAnExit_IsTheEastTile()
    {
        var start = StartZone(Grid(), [new ZoneExit(10, 11, 1, 1, "zona-inicial", 1, 1)]);

        Assert.Equal(new FirstAccessPoint("zona-inicial", 11, 10, FirstQuest), Resolve(start));
    }

    [Fact]
    public void Resolve_SouthIsAnotherNpc_IsTheEastTile()
    {
        var start = StartZone(Grid(), null, new ZonePoint(10, 11, ZonePointType.Npc, "irmao-doran"));

        Assert.Equal(new FirstAccessPoint("zona-inicial", 11, 10, FirstQuest), Resolve(start));
    }

    [Fact]
    public void Resolve_AllFourNeighborsBlocked_FallsBackToTheEntryWithALogLineAndKeepsTheQuest()
    {
        var start = StartZone(Grid((10, 11), (11, 10), (9, 10), (10, 9)));

        Assert.Equal(new FirstAccessPoint("zona-inicial", 1, 1, FirstQuest), Resolve(start));
        var line = Assert.Single(LogLines);
        Assert.Contains("(1, 1)", line);
        Assert.Contains($"'{Mareth}'", line);
    }

    [Fact]
    public void Resolve_NpcAtTheEdge_SkipsTheTilesOutsideTheGrid()
    {
        // Mareth no canto de baixo à direita: sul e leste ficam fora da grade.
        var start = CreateZone(
            "zona-inicial",
            Grid(),
            [new(1, 1, ZonePointType.Entry, null), new(19, 19, ZonePointType.Npc, Mareth)]);

        Assert.Equal(new FirstAccessPoint("zona-inicial", 18, 19, FirstQuest), Resolve(start));
    }

    [Fact]
    public void Resolve_NpcAbsentFromEveryZone_FallsBackToTheEntryWithALogLineAndKeepsTheQuest()
    {
        var start = CreateZone("zona-inicial", Grid(), [new(1, 1, ZonePointType.Entry, null)]);
        var other = CreateZone("outra-zona", Grid(), [new(10, 10, ZonePointType.Npc, "irmao-doran")]);

        Assert.Equal(new FirstAccessPoint("zona-inicial", 1, 1, FirstQuest), Resolve(start, other));
        var line = Assert.Single(LogLines);
        Assert.Contains($"'{Mareth}'", line);
        Assert.Contains($"'{FirstQuest}'", line);
    }

    [Fact]
    public void Resolve_NpcInAnotherZone_IsBornInThatZone()
    {
        var start = CreateZone("zona-inicial", Grid(), [new(1, 1, ZonePointType.Entry, null)]);
        var other = CreateZone("outra-zona", Grid(), [new(4, 5, ZonePointType.Npc, Mareth)]);

        Assert.Equal(new FirstAccessPoint("outra-zona", 4, 6, FirstQuest), Resolve(start, other));
        Assert.Empty(LogLines);
    }

    [Fact]
    public void Resolve_StartZoneComesFirst_EvenWhenAnotherZoneAlsoHasTheNpc()
    {
        var other = CreateZone("a-primeira", Grid(), [new(4, 5, ZonePointType.Npc, Mareth)]);
        var start = StartZone(Grid());

        Assert.Equal(
            new FirstAccessPoint("zona-inicial", 10, 11, FirstQuest),
            FirstAccessPoint.Resolve(start, [other, start], TestGameData.Real, _log));
    }

    [Fact]
    public void Resolve_WithoutMainQuest_FallsBackToTheEntryWithoutQuestAndALogLine()
    {
        var data = MonsterTestWorld.Data();
        var start = CreateZone("zona-inicial", Grid(), [new(1, 1, ZonePointType.Entry, null)], data: data);

        var point = FirstAccessPoint.Resolve(start, [start], data, _log);

        Assert.Equal(new FirstAccessPoint("zona-inicial", 1, 1, null), point);
        Assert.Single(LogLines);
    }

    [Fact]
    public void Resolve_RealWorld_IsANeighborOfMarethInTheVila_AndTheEntityJoinsThere()
    {
        var zonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");
        Assert.True(WorldLoader.TryLoadDirectory(
            zonesDir, "vila-de-tharn", _clock, _sessions, TestGameData.Real, null, TextWriter.Null, out var world, out var error), error);
        var vila = world.Zones["vila-de-tharn"];
        var mareth = vila.NpcEntityIds.Single(id => vila.TryGetNpcId(id, out var npcId) && npcId == Mareth);
        Assert.True(vila.TryGetEntityById(mareth, out var npc));
        Assert.Equal((56, 21), (npc.X, npc.Y));

        var point = FirstAccessPoint.Resolve(world, TestGameData.Real, _log);

        Assert.Equal(FirstQuest, point.QuestId);
        Assert.Equal("vila-de-tharn", point.ZoneId);
        Assert.Empty(LogLines);
        (int X, int Y) expected = vila.IsFreeTile(56, 22)
            ? (56, 22)
            : new[] { (57, 21), (55, 21), (56, 20) }.First(t => vila.IsFreeTile(t.Item1, t.Item2));
        Assert.Equal(expected, (point.X, point.Y));
        Assert.Equal(1, Math.Abs(point.X - 56) + Math.Abs(point.Y - 21));

        // A entrada no mundo põe a entidade no tile resolvido.
        var zone = world.JoinAt(1, "Aldric", point.ZoneId, point.X, point.Y);
        Assert.Same(vila, zone);
        Assert.True(zone.TryGetEntity(1, out var info));
        Assert.Equal((point.X, point.Y), (info.X, info.Y));
    }
}
