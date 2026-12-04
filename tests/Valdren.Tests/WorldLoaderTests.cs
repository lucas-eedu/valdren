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
    private const string Vau = "vau-do-tharn";
    private const string Colinas = "colinas-do-vigia";
    private const string Granjas = "granjas-queimadas";
    private const string Orla = "orla-da-mata";
    private const string Pedreira = "pedreira-velha";
    private const string Guarnicao = "guarnicao-caida";

    private static readonly string DataZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

    /// <summary>
    /// Os dados reais sem as missões com <c>ir_ate</c> (e as escolhas delas):
    /// as cargas de pasta temporária com só parte das zonas não têm os pontos
    /// <c>local</c> dessas missões, que ficam nos Pastos, no Vau e nas Granjas.
    /// Saem junto as que exigem uma delas: a <c>ferro-e-pedra</c> exige a
    /// <c>a-carroca-roubada</c>.
    /// </summary>
    private static readonly Lazy<GameData> RealWithoutGoTo = new(() =>
    {
        var files = TestGameData.RealFiles();
        TestGameData.RemoveQuestsWithObjectives(files, "ir_ate");
        return LoadFiles(files);
    });

    /// <summary>
    /// Os dados de <see cref="TestQuests"/> sem as missões reais com <c>ir_ate</c>:
    /// a única missão com <c>ir_ate</c> que fica é a <c>teste-ir-ate</c> (a
    /// <c>ferro-e-pedra</c> sai junto com a <c>a-carroca-roubada</c>, que ela exige).
    /// </summary>
    private static readonly Lazy<GameData> TestQuestsWithoutRealGoTo = new(() =>
    {
        var files = TestQuests.Files();
        TestGameData.RemoveQuests(
            files,
            q => !((string)q["id"]!).StartsWith("teste-", StringComparison.Ordinal) && TestGameData.HasObjective(q, "ir_ate"));
        return LoadFiles(files);
    });

    private static GameData LoadFiles(Dictionary<string, string> files)
    {
        var result = GameDataLoader.Load(files);
        return result.Data
            ?? throw new InvalidOperationException("Dados de teste inválidos: " + string.Join(Environment.NewLine, result.Errors));
    }

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly StringWriter _log = new();
    private static readonly string DataTilesetsDir = Path.Combine(AppContext.BaseDirectory, "data", "tilesets");

    /// <summary>Raiz temporária: <c>&lt;tmp&gt;/&lt;guid&gt;/</c>, com <c>data/zones/</c> e <c>data/tilesets/</c> dentro.</summary>
    private readonly string _rootDir = Path.Combine(Path.GetTempPath(), "valdren-testes-" + Guid.NewGuid().ToString("N"));

    /// <summary>Pasta temporária das zonas (<c>&lt;raiz&gt;/data/zones/</c>).</summary>
    private readonly string _tempDir;

    /// <summary>
    /// Pasta temporária dos tilesets (<c>&lt;raiz&gt;/data/tilesets/</c>), com os
    /// <c>.tsj</c> de <c>data/tilesets/</c>. As zonas reais usam só os tilesets
    /// LPC: todas vêm do gerador v2 (a última, as Granjas Queimadas, desde a
    /// #150); o <c>provisorio.tsj</c> é copiado junto, mas nenhuma zona o usa.
    /// </summary>
    private readonly string _tilesetsDir;

    public WorldLoaderTests()
    {
        _tempDir = Path.Combine(_rootDir, "data", "zones");
        _tilesetsDir = Path.Combine(_rootDir, "data", "tilesets");
        Directory.CreateDirectory(_tempDir);
        Directory.CreateDirectory(_tilesetsDir);
        foreach (var tileset in Directory.GetFiles(DataTilesetsDir, "*.tsj"))
        {
            File.Copy(tileset, Path.Combine(_tilesetsDir, Path.GetFileName(tileset)));
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_rootDir))
        {
            Directory.Delete(_rootDir, recursive: true);
        }
    }

    /// <summary>
    /// Tirar as missões com <c>ir_ate</c> leva junto as que as exigem: a
    /// <c>ferro-e-pedra</c> sai com a <c>a-carroca-roubada</c>, e as duas
    /// primeiras principais ficam.
    /// </summary>
    [Fact]
    public void WithoutGoTo_TheQuestsThatRequireThemLeaveToo()
    {
        foreach (var data in new[] { RealWithoutGoTo.Value, TestQuestsWithoutRealGoTo.Value })
        {
            Assert.False(data.TryGetQuest("a-carroca-roubada", out _));
            Assert.False(data.TryGetQuest("ferro-e-pedra", out _));
            Assert.True(data.TryGetQuest("chegada-a-tharn", out _));
            Assert.True(data.TryGetQuest("coelhos-dos-pastos", out _));
            Assert.DoesNotContain(
                data.Dialogs.SelectMany(d => d.Choices),
                c => c.QuestId is "a-carroca-roubada" or "ferro-e-pedra");
        }

        Assert.True(TestQuestsWithoutRealGoTo.Value.TryGetQuest("teste-ir-ate", out _));
    }

    /// <summary>
    /// Carrega a pasta. Sem dados dados, usa os reais na pasta real e, nas
    /// pastas temporárias (só parte das zonas), os reais sem as missões com <c>ir_ate</c>.
    /// </summary>
    private bool Load(string dir, out GameWorld? world, out string? error, GameData? gameData = null) =>
        WorldLoader.TryLoadDirectory(
            dir,
            Vila,
            _clock,
            _sessions,
            gameData ?? (dir == DataZonesDir ? TestGameData.Real : RealWithoutGoTo.Value),
            null,
            _log,
            out world,
            out error);

    private void CopyZone(string from, string toName) =>
        File.Copy(Path.Combine(DataZonesDir, from + ".tmj"), Path.Combine(_tempDir, toName));

    private string[] LogLines() =>
        _log.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void DataZones_LoadsTheEightZonesWithStartAtVila()
    {
        Assert.True(Load(DataZonesDir, out var world, out var error), error);

        Assert.Null(error);
        Assert.Equal(
            [Colinas, Granjas, Guarnicao, Orla, Pastos, Pedreira, Vau, Vila],
            world!.Zones.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(Vila, world.StartZone.ZoneId);
        Assert.True(world.StartZone.HasEntry);
        Assert.False(world.Zones[Pastos].HasEntry);
        Assert.False(world.Zones[Vau].HasEntry);
        Assert.False(world.Zones[Colinas].HasEntry);
        Assert.False(world.Zones[Granjas].HasEntry);
        Assert.False(world.Zones[Orla].HasEntry);
        Assert.False(world.Zones[Pedreira].HasEntry);
        Assert.False(world.Zones[Guarnicao].HasEntry);
    }

    [Fact]
    public void DataZones_ReservedExits_AreInactiveAndLoggedOncePerExit()
    {
        Assert.True(Load(DataZonesDir, out var world, out var error), error);

        var lines = LogLines();
        var line = Assert.Single(lines);
        Assert.Contains("'orla-da-mata'", line, StringComparison.Ordinal);
        Assert.Contains("bosque-de-ysmer", line, StringComparison.Ordinal);
        Assert.DoesNotContain(lines, l => l.Contains("para 'colinas-do-vigia'", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.Contains("para 'vau-do-tharn'", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.Contains("para 'granjas-queimadas'", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.Contains("para 'orla-da-mata'", StringComparison.Ordinal));

        Assert.DoesNotContain(lines, l => l.Contains("para 'pedreira-velha'", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.Contains("para 'guarnicao-caida'", StringComparison.Ordinal));

        foreach (var zoneId in new[] { Vila, Pastos, Vau, Colinas, Granjas, Pedreira, Guarnicao })
        {
            var zone = world!.Zones[zoneId];
            for (var i = 0; i < zone.Exits.Count; i++)
            {
                Assert.True(zone.IsExitActive(i), $"Saída de '{zoneId}' para '{zone.Exits[i].DestinationZone}' inativa.");
            }
        }

        var orla = world!.Zones[Orla];
        Assert.Equal(4, orla.Exits.Count);
        for (var i = 0; i < orla.Exits.Count; i++)
        {
            Assert.Equal(orla.Exits[i].DestinationZone != "bosque-de-ysmer", orla.IsExitActive(i));
        }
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
        Assert.Equal(12, world.Zones[Pastos].SpawnPoints.Count);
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
    public void DataZones_VilaHasTheNineVillageNpcs()
    {
        Assert.True(Load(DataZonesDir, out var world, out var error), error);

        var vila = world!.Zones[Vila];
        var npcIds = vila.NpcEntityIds
            .Select(id => vila.TryGetNpcId(id, out var npcId) ? npcId : string.Empty)
            .ToArray();
        Assert.Equal(
            [
                "mareth-ivenn", "mestre-bram", "mestra-kaela", "mestre-velmor", "irma-ilsa", "quadro-de-avisos-tharn",
                "irmao-doran", "olna-ferreira", "velho-tobias",
            ],
            npcIds);
        Assert.Empty(world.Zones[Pastos].NpcEntityIds);
    }

    [Fact]
    public void NpcIdMissingFromData_FailsCitingZoneTileAndId()
    {
        CopyZone(Vila, Vila + ".tmj");
        var mareth = VilaNpc("mareth-ivenn");
        var withoutNpcs = new GameData(TestGameData.Real.Classes, TestGameData.Real.Monsters);

        Assert.False(Load(_tempDir, out var world, out var error, withoutNpcs));

        Assert.Null(world);
        Assert.Contains($"'{Vila}'", error);
        Assert.Contains($"({mareth.X}, {mareth.Y})", error);
        Assert.Contains("mareth-ivenn", error);
        Assert.Contains("não existe em data/npcs.json", error);
    }

    [Fact]
    public void NpcOnBlockedTile_FailsCitingZoneTileAndId()
    {
        var mareth = VilaNpc("mareth-ivenn");
        var root = VilaJson();
        var width = root["width"]!.GetValue<int>();
        Layer(root, TmjZoneReader.CollisionLayer)["data"]!.AsArray()[(mareth.Y * width) + mareth.X] = 5;
        File.WriteAllText(Path.Combine(_tempDir, Vila + ".tmj"), root.ToJsonString());

        Assert.False(Load(_tempDir, out var world, out var error));

        Assert.Null(world);
        Assert.Contains($"'{Vila}'", error);
        Assert.Contains($"({mareth.X}, {mareth.Y})", error);
        Assert.Contains("mareth-ivenn", error);
        Assert.Contains("tile bloqueado", error);
    }

    [Fact]
    public void NpcInsideExit_FailsCitingZoneTileAndId()
    {
        var (exitX, exitY) = VilaExitTile();
        var root = VilaJson();
        var npc = NpcObject(root);
        npc["x"] = (exitX * 32) + 16;
        npc["y"] = (exitY * 32) + 16;
        File.WriteAllText(Path.Combine(_tempDir, Vila + ".tmj"), root.ToJsonString());

        Assert.False(Load(_tempDir, out var world, out var error));

        Assert.Null(world);
        Assert.Contains($"({exitX}, {exitY})", error);
        Assert.Contains("mareth-ivenn", error);
        Assert.Contains("dentro de uma saída", error);
    }

    private static JsonNode VilaJson() => JsonNode.Parse(File.ReadAllText(Path.Combine(DataZonesDir, Vila + ".tmj")))!;

    private static JsonNode Layer(JsonNode root, string name) =>
        root["layers"]!.AsArray().First(l => l!["name"]!.GetValue<string>() == name)!;

    private static JsonNode NpcObject(JsonNode root) =>
        Layer(root, TmjZoneReader.PointsLayer)["objects"]!.AsArray().First(o => o!["properties"]!.AsArray()
            .Any(p => p!["name"]!.GetValue<string>() == "tipo" && p["value"]!.GetValue<string>() == "npc"))!;

    /// <summary>Acrescenta um ponto à camada <c>pontos</c> do mapa, no centro do tile.</summary>
    private static void AddPoint(JsonNode root, string type, string id, int x, int y, int? respawn = null)
    {
        var properties = new JsonArray
        {
            new JsonObject { ["name"] = "tipo", ["type"] = "string", ["value"] = type },
            new JsonObject { ["name"] = "id", ["type"] = "string", ["value"] = id },
        };
        if (respawn is { } seconds)
        {
            properties.Add(new JsonObject { ["name"] = "reaparecimento", ["type"] = "int", ["value"] = seconds });
        }

        Layer(root, TmjZoneReader.PointsLayer)["objects"]!.AsArray().Add(new JsonObject
        {
            ["id"] = 900 + Layer(root, TmjZoneReader.PointsLayer)["objects"]!.AsArray().Count,
            ["name"] = id,
            ["point"] = true,
            ["x"] = (x * 32) + 16,
            ["y"] = (y * 32) + 16,
            ["properties"] = properties,
        });
    }

    private static ZonePoint VilaEntry() =>
        TmjZoneReader.ReadFile(Path.Combine(DataZonesDir, Vila + ".tmj")).Points.First(p => p.Type == ZonePointType.Entry);

    private static ZonePoint VilaNpc(string id) =>
        TmjZoneReader.ReadFile(Path.Combine(DataZonesDir, Vila + ".tmj")).Points.First(p => p.Type == ZonePointType.Npc && p.Id == id);

    /// <summary>Um tile dentro da saída da Vila (o canto superior esquerdo), lido da própria zona.</summary>
    private static (int X, int Y) VilaExitTile()
    {
        var exit = TmjZoneReader.ReadFile(Path.Combine(DataZonesDir, Vila + ".tmj")).Exits[0];
        return (exit.X, exit.Y);
    }

    private void WriteVila(Action<JsonNode> change)
    {
        var root = VilaJson();
        change(root);
        File.WriteAllText(Path.Combine(_tempDir, Vila + ".tmj"), root.ToJsonString());
    }

    [Fact]
    public void GatherPoint_Valid_BecomesAGatherable()
    {
        var entry = VilaEntry();
        WriteVila(root => AddPoint(root, "coleta", "carta-do-comprador", entry.X, entry.Y, respawn: 30));

        Assert.True(Load(_tempDir, out var world, out var error), error);

        Assert.Single(world!.Zones[Vila].GatherableIds);
    }

    [Theory]
    [InlineData("carta-sumida", "não existe em data/items.json")]
    [InlineData("espada-de-desbravador", "não é do tipo missao")]
    public void GatherPoint_WrongItem_FailsCitingZoneTileAndId(string itemId, string expected)
    {
        var entry = VilaEntry();
        WriteVila(root => AddPoint(root, "coleta", itemId, entry.X, entry.Y, respawn: 30));

        Assert.False(Load(_tempDir, out var world, out var error));

        Assert.Null(world);
        Assert.Contains($"'{Vila}'", error);
        Assert.Contains($"({entry.X}, {entry.Y})", error);
        Assert.Contains(itemId, error);
        Assert.Contains(expected, error);
    }

    [Fact]
    public void GatherPoint_OnBlockedTileOrInsideExit_Fails()
    {
        WriteVila(root =>
        {
            var width = root["width"]!.GetValue<int>();
            Layer(root, TmjZoneReader.CollisionLayer)["data"]!.AsArray()[(70 * width) + 60] = 5;
            AddPoint(root, "coleta", "carta-do-comprador", 60, 70, respawn: 30);
        });

        Assert.False(Load(_tempDir, out _, out var blocked));
        Assert.Contains("(60, 70)", blocked);
        Assert.Contains("tile bloqueado", blocked);

        var (exitX, exitY) = VilaExitTile();
        WriteVila(root => AddPoint(root, "coleta", "carta-do-comprador", exitX, exitY, respawn: 30));

        Assert.False(Load(_tempDir, out _, out var inExit));
        Assert.Contains($"({exitX}, {exitY})", inExit);
        Assert.Contains("dentro de uma saída", inExit);
    }

    [Fact]
    public void LocalPoint_RepeatedBetweenZones_Fails()
    {
        var entry = VilaEntry();
        WriteVila(root => AddPoint(root, "local", "marco-de-teste", entry.X, entry.Y));
        var pastos = JsonNode.Parse(File.ReadAllText(Path.Combine(DataZonesDir, Pastos + ".tmj")))!;
        var pastosEntry = TmjZoneReader.ReadFile(Path.Combine(DataZonesDir, Pastos + ".tmj")).Points[0];
        AddPoint(pastos, "local", "marco-de-teste", pastosEntry.X, pastosEntry.Y);
        File.WriteAllText(Path.Combine(_tempDir, Pastos + ".tmj"), pastos.ToJsonString());

        Assert.False(Load(_tempDir, out var world, out var error));

        Assert.Null(world);
        Assert.Contains("marco-de-teste", error);
        Assert.Contains("únicos no mundo", error);
        Assert.Contains($"'{Pastos}'", error);
        Assert.Contains($"'{Vila}'", error);
    }

    [Fact]
    public void GoToObjective_WithoutLocalInAnyZone_Fails_AndWithItLoads()
    {
        CopyZone(Vila, Vila + ".tmj");

        // Sem as missões reais com ir_ate: os locais delas ficam em zonas que
        // não estão na pasta temporária.
        var data = TestQuestsWithoutRealGoTo.Value;
        Assert.False(Load(_tempDir, out var world, out var error, data));
        Assert.Null(world);
        Assert.Contains("teste-ir-ate", error);
        Assert.Contains("marco-de-teste", error);
        Assert.Contains("não existe em nenhuma zona", error);

        var entry = VilaEntry();
        WriteVila(root => AddPoint(root, "local", "marco-de-teste", entry.X, entry.Y));

        Assert.True(Load(_tempDir, out world, out error, data), error);
        Assert.Equal("marco-de-teste", Assert.Single(world!.Zones[Vila].Locals).Id);
    }

    [Fact]
    public void QuestLocalProblem_RealData_HasNone()
    {
        var maps = Directory.GetFiles(DataZonesDir, "*.tmj")
            .Select(f => (Path.GetFileNameWithoutExtension(f), TmjZoneReader.ReadFile(f)));

        Assert.Null(WorldLoader.QuestLocalProblem(maps, TestGameData.Real));
    }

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

    /// <summary>
    /// Acrescenta à Vila mais um tileset, <c>../tilesets/colide.tsj</c>
    /// (<c>firstgid</c> 10000, depois dos tilesets LPC da Vila), e põe na
    /// camada <c>decoracao</c>, no tile (<paramref name="x"/>, <paramref name="y"/>),
    /// o tile 0 dele.
    /// </summary>
    private static void AddCollidingTile(JsonNode root, int x, int y)
    {
        var width = root["width"]!.GetValue<int>();
        root["tilesets"]!.AsArray().Add(new JsonObject { ["firstgid"] = 10000, ["source"] = "../tilesets/colide.tsj" });
        Layer(root, TmjZoneReader.DecorationLayer)["data"]!.AsArray()[(y * width) + x] = 10000;
    }

    /// <summary>Grava <c>colide.tsj</c> na pasta temporária de tilesets: 2 tiles, o 0 com <c>colide</c>.</summary>
    private void WriteCollidingTileset() =>
        File.WriteAllText(Path.Combine(_tilesetsDir, "colide.tsj"), """
            {
              "type": "tileset", "tilewidth": 32, "tileheight": 32, "columns": 2, "tilecount": 2,
              "image": "colide.png", "imagewidth": 64, "imageheight": 32,
              "tiles": [ { "id": 0, "properties": [ { "name": "colide", "type": "bool", "value": true } ] } ]
            }
            """);

    [Fact]
    public void CollidingTileFromTileset_BlocksTheLoadedZoneGrid()
    {
        var entry = VilaEntry();
        var (x, y) = (entry.X + 1, entry.Y);
        Assert.False(TmjZoneReader.ReadFile(Path.Combine(DataZonesDir, Vila + ".tmj")).Grid.IsBlocked(x, y));
        WriteCollidingTileset();
        WriteVila(root => AddCollidingTile(root, x, y));

        Assert.True(Load(_tempDir, out var world, out var error), error);

        Assert.True(world!.Zones[Vila].Grid.IsBlocked(x, y));
        Assert.False(world.Zones[Vila].Grid.IsBlocked(entry.X, entry.Y));
    }

    [Fact]
    public void CollidingTileFromTileset_OnTheEntry_FailsAsBlocked()
    {
        var entry = VilaEntry();
        WriteCollidingTileset();
        WriteVila(root => AddCollidingTile(root, entry.X, entry.Y));

        Assert.False(Load(_tempDir, out var world, out var error));

        Assert.Null(world);
        Assert.Contains("bloqueado", error);
    }

    [Fact]
    public void MissingTileset_FailsCitingZoneAndTileset()
    {
        CopyZone(Vila, Vila + ".tmj");
        File.Delete(Path.Combine(_tilesetsDir, "lpc-terreno.tsj"));

        Assert.False(Load(_tempDir, out var world, out var error));

        Assert.Null(world);
        Assert.Contains($"'{Vila}'", error);
        Assert.Contains("data/tilesets/lpc-terreno.tsj", error);
    }

    [Fact]
    public void InvalidTileset_FailsCitingZone()
    {
        CopyZone(Vila, Vila + ".tmj");
        File.WriteAllText(Path.Combine(_tilesetsDir, "lpc-terreno.tsj"), "{}");

        Assert.False(Load(_tempDir, out var world, out var error));

        Assert.Null(world);
        Assert.Contains($"'{Vila}'", error);
        Assert.Contains("inválido", error);
        Assert.Contains("lpc-terreno.tsj", error);
    }
}
