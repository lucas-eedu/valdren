using System.Text.Json.Nodes;
using Valdren.Server.World;
using Valdren.Shared.Data;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Carga de todas as zonas de uma pasta pelo <see cref="WorldLoader"/>: a
/// pasta <c>data/zones/</c> real e pastas temporárias com erros.
/// </summary>
public sealed class WorldLoaderTests : IDisposable
{
    private const string Vila = "vila-de-tharn";
    private const string Pastos = "pastos-do-moinho";

    private static readonly string DataZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly StringWriter _log = new();
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "valdren-testes-" + Guid.NewGuid().ToString("N"));

    public WorldLoaderTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private bool Load(string dir, out GameWorld? world, out string? error, GameData? gameData = null) =>
        WorldLoader.TryLoadDirectory(dir, Vila, _clock, _sessions, gameData ?? TestGameData.Real, null, _log, out world, out error);

    private void CopyZone(string from, string toName) =>
        File.Copy(Path.Combine(DataZonesDir, from + ".tmj"), Path.Combine(_tempDir, toName));

    private string[] LogLines() =>
        _log.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void DataZones_LoadsBothZonesWithStartAtVila()
    {
        Assert.True(Load(DataZonesDir, out var world, out var error), error);

        Assert.Null(error);
        Assert.Equal([Pastos, Vila], world!.Zones.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(Vila, world.StartZone.ZoneId);
        Assert.True(world.StartZone.HasEntry);
        Assert.False(world.Zones[Pastos].HasEntry);
    }

    [Fact]
    public void DataZones_ReservedExitToVau_IsInactiveAndLoggedOnce()
    {
        Assert.True(Load(DataZonesDir, out var world, out var error), error);

        var line = Assert.Single(LogLines());
        Assert.Contains(Pastos, line);
        Assert.Contains("vau-do-tharn", line);

        var pastos = world!.Zones[Pastos];
        for (var i = 0; i < pastos.Exits.Count; i++)
        {
            Assert.Equal(pastos.Exits[i].DestinationZone == Vila, pastos.IsExitActive(i));
        }

        Assert.True(world.Zones[Vila].IsExitActive(0));
    }

    [Fact]
    public void DataZones_NewPlayerEntersAtVilaEntry()
    {
        Assert.True(Load(DataZonesDir, out var world, out _));
        var entry = TmjZoneReader.ReadFile(Path.Combine(DataZonesDir, Vila + ".tmj"))
            .Points.First(p => p.Type == ZonePointType.Entry);

        world!.Join(10, "Ana");

        Assert.True(world.TryGetZoneOf(10, out var zone));
        Assert.Equal(Vila, zone.ZoneId);
        Assert.True(zone.TryGetEntity(10, out var info));
        Assert.Equal((entry.X, entry.Y), (info.X, info.Y));
    }

    [Fact]
    public void MissingDirectory_Fails()
    {
        var missing = Path.Combine(_tempDir, "nao-existe");

        Assert.False(Load(missing, out var world, out var error));

        Assert.Null(world);
        Assert.Contains("não existe", error);
    }

    [Fact]
    public void FileNameOutsideIdFormat_Fails()
    {
        CopyZone(Vila, Vila + ".tmj");
        CopyZone(Pastos, "Pastos_Velhos.tmj");

        Assert.False(Load(_tempDir, out _, out var error));

        Assert.Contains("Pastos_Velhos", error);
        Assert.Contains("formato", error);
    }

    [Fact]
    public void InvalidMap_FailsCitingZone()
    {
        CopyZone(Vila, Vila + ".tmj");
        File.WriteAllText(Path.Combine(_tempDir, "quebrada.tmj"), "{}");

        Assert.False(Load(_tempDir, out _, out var error));

        Assert.Contains("'quebrada'", error);
        Assert.Contains("inválido", error);
    }

    [Fact]
    public void StartZoneMissing_Fails()
    {
        CopyZone(Pastos, Pastos + ".tmj");

        Assert.False(Load(_tempDir, out _, out var error));

        Assert.Contains(Vila, error);
        Assert.Contains("não foi encontrada", error);
    }

    [Fact]
    public void StartZoneWithoutEntry_Fails()
    {
        // Os Pastos não têm ponto de entrada: servem de zona inicial sem entrada.
        CopyZone(Pastos, Vila + ".tmj");

        Assert.False(Load(_tempDir, out _, out var error));

        Assert.Contains("ponto de entrada", error);
    }

    [Fact]
    public void StartZoneWithBlockedEntry_Fails()
    {
        var source = Path.Combine(DataZonesDir, Vila + ".tmj");
        var entry = TmjZoneReader.ReadFile(source).Points.First(p => p.Type == ZonePointType.Entry);
        var root = JsonNode.Parse(File.ReadAllText(source))!;
        var width = root["width"]!.GetValue<int>();
        var collision = root["layers"]!.AsArray()
            .First(l => l!["name"]!.GetValue<string>() == TmjZoneReader.CollisionLayer)!;
        collision["data"]!.AsArray()[(entry.Y * width) + entry.X] = 5;
        File.WriteAllText(Path.Combine(_tempDir, Vila + ".tmj"), root.ToJsonString());

        Assert.False(Load(_tempDir, out _, out var error));

        Assert.Contains("bloqueado", error);
    }

    [Fact]
    public void DataZones_PastosHaveMonstersAndVilaHasNone()
    {
        Assert.True(Load(DataZonesDir, out var world, out var error), error);

        Assert.Empty(world!.Zones[Vila].MonsterIds);
        Assert.Equal(6, world.Zones[Pastos].SpawnPoints.Count);
        Assert.Equal(world.Zones[Pastos].SpawnPoints.Sum(p => p.Quantity), world.Zones[Pastos].MonsterIds.Count);
    }

    [Fact]
    public void MonsterIdMissingFromData_FailsCitingZoneAndId()
    {
        CopyZone(Vila, Vila + ".tmj");
        CopyZone(Pastos, Pastos + ".tmj");
        var withoutMonsters = new GameData(TestGameData.Real.Classes, []);

        Assert.False(Load(_tempDir, out var world, out var error, withoutMonsters));

        Assert.Null(world);
        Assert.Contains($"'{Pastos}'", error);
        Assert.Contains("coelho-de-chifre", error);
        Assert.Contains("não existe em data/monsters.json", error);
    }

    [Fact]
    public void DataZones_VilaHasCaptainMarethAndTheFourMasters()
    {
        Assert.True(Load(DataZonesDir, out var world, out var error), error);

        var vila = world!.Zones[Vila];
        var npcIds = vila.NpcEntityIds
            .Select(id => vila.TryGetNpcId(id, out var npcId) ? npcId : string.Empty)
            .ToArray();
        Assert.Equal(["mareth-ivenn", "mestre-bram", "mestra-kaela", "mestre-velmor", "irma-ilsa"], npcIds);
        Assert.Empty(world.Zones[Pastos].NpcEntityIds);
    }

    [Fact]
    public void NpcIdMissingFromData_FailsCitingZoneTileAndId()
    {
        CopyZone(Vila, Vila + ".tmj");
        var withoutNpcs = new GameData(TestGameData.Real.Classes, TestGameData.Real.Monsters);

        Assert.False(Load(_tempDir, out var world, out var error, withoutNpcs));

        Assert.Null(world);
        Assert.Contains($"'{Vila}'", error);
        Assert.Contains("(84, 76)", error);
        Assert.Contains("mareth-ivenn", error);
        Assert.Contains("não existe em data/npcs.json", error);
    }

    [Fact]
    public void NpcOnBlockedTile_FailsCitingZoneTileAndId()
    {
        var root = VilaJson();
        var width = root["width"]!.GetValue<int>();
        Layer(root, TmjZoneReader.CollisionLayer)["data"]!.AsArray()[(76 * width) + 84] = 5;
        File.WriteAllText(Path.Combine(_tempDir, Vila + ".tmj"), root.ToJsonString());

        Assert.False(Load(_tempDir, out var world, out var error));

        Assert.Null(world);
        Assert.Contains($"'{Vila}'", error);
        Assert.Contains("(84, 76)", error);
        Assert.Contains("mareth-ivenn", error);
        Assert.Contains("tile bloqueado", error);
    }

    [Fact]
    public void NpcInsideExit_FailsCitingZoneTileAndId()
    {
        var root = VilaJson();
        var npc = NpcObject(root);
        npc["x"] = (79 * 32) + 16;
        npc["y"] = 16;
        File.WriteAllText(Path.Combine(_tempDir, Vila + ".tmj"), root.ToJsonString());

        Assert.False(Load(_tempDir, out var world, out var error));

        Assert.Null(world);
        Assert.Contains("(79, 0)", error);
        Assert.Contains("mareth-ivenn", error);
        Assert.Contains("dentro de uma saída", error);
    }

    private static JsonNode VilaJson() => JsonNode.Parse(File.ReadAllText(Path.Combine(DataZonesDir, Vila + ".tmj")))!;

    private static JsonNode Layer(JsonNode root, string name) =>
        root["layers"]!.AsArray().First(l => l!["name"]!.GetValue<string>() == name)!;

    private static JsonNode NpcObject(JsonNode root) =>
        Layer(root, TmjZoneReader.PointsLayer)["objects"]!.AsArray().First(o => o!["properties"]!.AsArray()
            .Any(p => p!["name"]!.GetValue<string>() == "tipo" && p["value"]!.GetValue<string>() == "npc"))!;

    [Fact]
    public void OtherFiles_AreIgnored()
    {
        CopyZone(Vila, Vila + ".tmj");
        File.WriteAllText(Path.Combine(_tempDir, "leia-me.txt"), "não é zona");

        Assert.True(Load(_tempDir, out var world, out var error), error);

        Assert.Equal([Vila], world!.Zones.Keys);

        // Sem os Pastos, a saída norte da Vila fica inativa e é registrada.
        Assert.Contains(Pastos, Assert.Single(LogLines()));
    }
}
