using Valdren.Shared.Data;
using Valdren.Shared.Navigation;
using Valdren.Shared.Quests;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Caminhada automática (#228) com os mapas de <c>data/zones/</c> e as
/// missões de <c>data/quests.json</c>: há rota da Vila para cada zona, cada
/// objetivo tem destino e o personagem chega a ele andando da entrada da Vila.
/// </summary>
public class AutoWalkContentTests
{
    private const string Vila = "vila-de-tharn";

    /// <summary>
    /// Objetivos sem destino, com o motivo (id da missão e índice do objetivo;
    /// -1 é a entrega). Vazia hoje: toda missão tem ponto no mapa.
    /// </summary>
    private static readonly Dictionary<(string QuestId, int Objective), string> Exceptions = new();

    private static readonly Lazy<Dictionary<string, ZoneMap>> LazyZones = new(LoadZones);

    private static Dictionary<string, ZoneMap> Zones => LazyZones.Value;

    private static Dictionary<string, ZoneMap> LoadZones()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "data", "zones");
        var zones = new Dictionary<string, ZoneMap>(StringComparer.Ordinal);
        foreach (var file in Directory.GetFiles(dir, "*.tmj").OrderBy(f => f, StringComparer.Ordinal))
        {
            var id = Path.GetFileNameWithoutExtension(file);
            zones[id] = VilaDeTharnZoneTests.LoadCombined(id);
        }

        return zones;
    }

    private static Dictionary<string, IReadOnlyList<ZoneExit>> Exits() =>
        Zones.ToDictionary(pair => pair.Key, pair => pair.Value.Exits, StringComparer.Ordinal);

    private static Dictionary<string, (ZoneGrid Grid, IReadOnlyList<ZoneExit> Exits)> SimulationZones() =>
        Zones.ToDictionary(pair => pair.Key, pair => (pair.Value.Grid, pair.Value.Exits), StringComparer.Ordinal);

    /// <summary>Cada objetivo de cada missão (progresso: os anteriores cumpridos) e a entrega (-1).</summary>
    public static TheoryData<string, int> Objectives()
    {
        var data = new TheoryData<string, int>();
        foreach (var quest in TestGameData.Real.Quests)
        {
            for (var i = 0; i < quest.Objectives.Count; i++)
            {
                data.Add(quest.Id, i);
            }

            data.Add(quest.Id, -1);
        }

        return data;
    }

    private static int[] ProgressAt(QuestData quest, int objective) =>
        quest.Objectives
            .Select((o, i) => objective < 0 || i < objective ? o.Count : 0)
            .ToArray();

    private static (int X, int Y) VilaEntry()
    {
        var entry = Zones[Vila].Points.First(p => p.Type == ZonePointType.Entry);
        return (entry.X, entry.Y);
    }

    [Fact]
    public void AllZonesAreLoaded()
    {
        Assert.Contains(Vila, Zones.Keys);
        Assert.True(Zones.Count >= 6, $"Só {Zones.Count} zonas em data/zones.");
    }

    [Fact]
    public void ThereIsARouteFromTheVillageToEveryZone()
    {
        var exits = Exits();
        foreach (var zone in Zones.Keys)
        {
            var route = ZoneRouteFinder.Find(exits, Vila, [zone]);

            Assert.True(route is not null, $"Sem rota da Vila até '{zone}'.");
            Assert.Equal(Vila, route[0]);
            Assert.Equal(zone, route[^1]);
        }
    }

    [Theory]
    [MemberData(nameof(Objectives))]
    public void EveryObjectiveHasADestination(string questId, int objective)
    {
        Assert.True(TestGameData.Real.TryGetQuest(questId, out var quest));
        var destination = QuestDestinations.For(quest, ProgressAt(quest, objective), TestGameData.Real, Zones);

        if (Exceptions.ContainsKey((questId, objective)))
        {
            Assert.Null(destination);
            return;
        }

        Assert.True(destination is not null, $"Sem destino para '{questId}', objetivo {objective}.");
        Assert.NotEmpty(destination.Areas);
        Assert.False(string.IsNullOrEmpty(destination.DisplayName));
    }

    [Theory]
    [MemberData(nameof(Objectives))]
    public void EveryDestinationIsReachedFromTheVillageEntry(string questId, int objective)
    {
        Assert.True(TestGameData.Real.TryGetQuest(questId, out var quest));
        var destination = QuestDestinations.For(quest, ProgressAt(quest, objective), TestGameData.Real, Zones);
        if (destination is null)
        {
            Assert.True(Exceptions.ContainsKey((questId, objective)), $"Sem destino para '{questId}', objetivo {objective}.");
            return;
        }

        var (x, y) = VilaEntry();
        var vila = Zones[Vila];
        var walker = new AutoWalker(Exits());
        var start = walker.Start(destination, Vila, vila.Grid, vila.Exits, x, y, 0);

        if (start.Result == AutoWalkStartResult.AlreadyThere)
        {
            return;
        }

        Assert.True(start.Result == AutoWalkStartResult.Started, $"'{questId}', objetivo {objective}: {start.Result}.");
        var result = AutoWalkSimulation.Run(walker, start.Send!.Value, SimulationZones(), Vila, x, y);

        Assert.True(
            result.Event == AutoWalkEvent.Arrived,
            $"'{questId}', objetivo {objective}: parou em {result.Zone} ({result.X}, {result.Y}) com {result.Event}.");
        Assert.Contains(destination.AreasIn(result.Zone), area => area.Contains(result.X, result.Y));
    }
}
