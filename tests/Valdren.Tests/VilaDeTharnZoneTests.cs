using System.Text.Json;
using Valdren.Shared.Data;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// A Vila de Tharn gerada pelo gerador v2 (issue #146), com a configuração de
/// <c>data/geracao/zonas/vila-de-tharn.json</c> e os carimbos de
/// <c>tools/carimbos/</c>. As posições são provisórias (ver
/// <c>docs/design/2026-12-03-valores-provisorios-vila-de-tharn-v2.md</c>); os
/// testes conferem as regras, não as coordenadas.
/// </summary>
public class VilaDeTharnZoneTests
{
    private const string Vila = "vila-de-tharn";
    private const string Pastos = "pastos-do-moinho";

    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

    /// <summary>Os 15 carimbos da Vila pedidos na issue.</summary>
    private static readonly string[] VillageStamps =
    [
        "palicada-portao", "praca", "casa-madeira-1", "casa-madeira-2", "templo-doran", "forja-olna", "posto-capita",
        "casa-tobias", "mestre-dk", "mestre-arqueiro", "mestre-mago", "mestre-healer", "tendas-desbravadores",
        "barracas-desbravadores", "cais",
    ];

    /// <summary>Carimbo de cada NPC: o NPC fica dentro dele ou ao lado.</summary>
    public static TheoryData<string, string> NpcStamps => new()
    {
        { "mareth-ivenn", "posto-capita" },
        { "irmao-doran", "templo-doran" },
        { "olna-ferreira", "forja-olna" },
        { "velho-tobias", "casa-tobias" },
        { "quadro-de-avisos-tharn", "praca" },
        { "mestre-bram", "mestre-dk" },
        { "mestra-kaela", "mestre-arqueiro" },
        { "mestre-velmor", "mestre-mago" },
        { "irma-ilsa", "mestre-healer" },
    };

    /// <summary>
    /// Lê a zona de <c>data/zones/</c> e soma à camada <c>colisao</c> os tiles
    /// com <c>colide</c> dos tilesets (água, bases de árvores), como o
    /// <c>WorldLoader</c> do servidor.
    /// </summary>
    internal static ZoneMap LoadCombined(string name)
    {
        var map = TmjZoneReader.ReadFile(Path.Combine(DataDir, "zones", name + ".tmj"));
        var mapPath = ZoneAssets.ZoneResourcePath(name);
        var tilesets = ZoneTilesetLoader.LoadAll(
            map,
            mapPath,
            logical => File.ReadAllText(Path.Combine([DataDir, .. logical.Split('/').Skip(1)])));
        return ZoneCollision.Apply(map, tilesets, mapPath);
    }

    private static JsonDocument VilaJson() => JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir, "zones", Vila + ".tmj")));

    private static JsonElement Layer(JsonDocument document, string name) =>
        document.RootElement.GetProperty("layers").EnumerateArray().Single(l => l.GetProperty("name").GetString() == name);

    private static string? Property(JsonElement obj, string name) =>
        obj.GetProperty("properties").EnumerateArray()
            .Where(p => p.GetProperty("name").GetString() == name)
            .Select(p => p.GetProperty("value").ToString())
            .SingleOrDefault();

    /// <summary>Raiz do repositório: a primeira pasta acima da saída dos testes com <c>tools/carimbos</c>.</summary>
    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "tools", "carimbos")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Nenhuma pasta acima da saída dos testes tem 'tools/carimbos'.");
    }

    /// <summary>Carimbos citados na configuração da Vila, com o retângulo lido de cada arquivo.</summary>
    private static List<(string Name, int X, int Y, int Width, int Height)> ConfigStamps()
    {
        var repo = RepositoryRoot();
        using var config = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "data", "geracao", "zonas", Vila + ".json")));
        var result = new List<(string, int, int, int, int)>();
        foreach (var item in config.RootElement.GetProperty("carimbos").EnumerateArray())
        {
            var name = item.GetProperty("arquivo").GetString()!;
            using var stamp = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "tools", "carimbos", name + ".tmj")));
            result.Add((
                name,
                item.GetProperty("x").GetInt32(),
                item.GetProperty("y").GetInt32(),
                stamp.RootElement.GetProperty("width").GetInt32(),
                stamp.RootElement.GetProperty("height").GetInt32()));
        }

        return result;
    }

    private static int ChebyshevToRect(int x, int y, int rx, int ry, int rw, int rh)
    {
        var dx = Math.Max(Math.Max(rx - x, 0), x - (rx + rw - 1));
        var dy = Math.Max(Math.Max(ry - y, 0), y - (ry + rh - 1));
        return Math.Max(dx, dy);
    }

    private static bool InExit(ZoneMap map, int x, int y) =>
        map.Exits.Any(e => x >= e.X && x < e.X + e.Width && y >= e.Y && y < e.Y + e.Height);

    /// <summary>Tiles alcançáveis a partir de um tile livre, andando em 4 direções, com bloqueios extras opcionais.</summary>
    private static bool[,] Reachable(ZoneGrid grid, int startX, int startY, Func<int, int, bool>? alsoBlocked = null)
    {
        Assert.False(grid.IsBlocked(startX, startY), $"Origem ({startX}, {startY}) bloqueada.");

        var seen = new bool[grid.Height, grid.Width];
        var queue = new Queue<(int X, int Y)>();
        seen[startY, startX] = true;
        queue.Enqueue((startX, startY));

        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
            {
                if (nx < 0 || ny < 0 || nx >= grid.Width || ny >= grid.Height || seen[ny, nx] || grid.IsBlocked(nx, ny)
                    || (alsoBlocked?.Invoke(nx, ny) ?? false))
                {
                    continue;
                }

                seen[ny, nx] = true;
                queue.Enqueue((nx, ny));
            }
        }

        return seen;
    }

    [Fact]
    public void Vila_Has96x96Tiles_IsSafe_AndIsAdjustedByHandOverGeneratorV2()
    {
        var map = LoadCombined(Vila);
        Assert.Equal((96, 96), (map.Grid.Width, map.Grid.Height));
        Assert.True(map.IsSafe);

        using var document = VilaJson();
        var root = document.RootElement;
        Assert.Equal("v2", Property(root, "gerador"));
        Assert.Equal("True", Property(root, "provisorio"));
        Assert.Equal("True", Property(root, "segura"));
        Assert.Equal(
            "bool",
            root.GetProperty("properties").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "segura").GetProperty("type").GetString());
        // Desde a #224 a Vila é composta à mão sobre a base do gerador v2: o gerador não a sobrescreve.
        Assert.Equal("True", Property(root, "ajustada_a_mao"));
        Assert.DoesNotContain("lpc-fazenda", root.GetProperty("tilesets").ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Vila_KeepsThePointNamesTypesAndIds()
    {
        using var document = VilaJson();

        var points = Layer(document, TmjZoneReader.PointsLayer).GetProperty("objects").EnumerateArray()
            .Select(o => (o.GetProperty("name").GetString(), Property(o, "tipo"), Property(o, "id")))
            .ToArray();

        Assert.Equal(
            new (string?, string?, string?)[]
            {
                ("entrada", "entrada", null),
                ("renascimento", "renascimento", null),
                ("mareth", "npc", "mareth-ivenn"),
                ("bram", "npc", "mestre-bram"),
                ("kaela", "npc", "mestra-kaela"),
                ("velmor", "npc", "mestre-velmor"),
                ("ilsa", "npc", "irma-ilsa"),
                ("quadro", "npc", "quadro-de-avisos-tharn"),
                ("doran", "npc", "irmao-doran"),
                ("olna", "npc", "olna-ferreira"),
                ("tobias", "npc", "velho-tobias"),
            },
            points);
    }

    [Fact]
    public void Vila_KeepsTheNorthExitToPastos()
    {
        using var document = VilaJson();
        var exit = Assert.Single(Layer(document, TmjZoneReader.ExitsLayer).GetProperty("objects").EnumerateArray());
        Assert.Equal("saida_norte", exit.GetProperty("name").GetString());

        // A chegada nos Pastos fica na frente da saída do sul deles (gerador v2 desde a #147).
        var map = LoadCombined(Vila);
        var parsed = Assert.Single(map.Exits);
        var back = Assert.Single(LoadCombined(Pastos).Exits, e => e.DestinationZone == Vila);
        Assert.Equal((0, Pastos), (parsed.Y, parsed.DestinationZone));
        Assert.InRange(parsed.DestinationX, back.X, back.X + back.Width - 1);
        Assert.InRange(back.Y - parsed.DestinationY, 2, 4);
    }

    [Fact]
    public void Vila_HasOneFreeEntryAndOneFreeRespawn_NearDoran()
    {
        var map = LoadCombined(Vila);

        var entry = Assert.Single(map.Points, p => p.Type == ZonePointType.Entry);
        var respawn = Assert.Single(map.Points, p => p.Type == ZonePointType.Respawn);
        var doran = Assert.Single(map.Points, p => p.Type == ZonePointType.Npc && p.Id == "irmao-doran");

        foreach (var point in new[] { entry, respawn })
        {
            Assert.False(map.Grid.IsBlocked(point.X, point.Y), $"{point.Type} em ({point.X}, {point.Y}) bloqueado.");
            Assert.False(InExit(map, point.X, point.Y), $"{point.Type} em ({point.X}, {point.Y}) dentro da saída.");
        }

        Assert.InRange(TileDistance.Chebyshev(respawn.X, respawn.Y, doran.X, doran.Y), 0, 6);
    }

    [Fact]
    public void Vila_EachNpcIsOnAFreeTileOutsideExits_WithAFreeNeighbor_ResolvedAgainstRealData()
    {
        var map = LoadCombined(Vila);
        var npcs = map.Points.Where(p => p.Type == ZonePointType.Npc).ToArray();
        var zone = Valdren.Server.World.Zone.FromMap(
            Vila, map, new FakeClock(), new RecordingSessionControl(), gameData: TestGameData.Real);

        Assert.Equal(9, npcs.Length);
        Assert.Equal(9, zone.NpcEntityIds.Count);
        foreach (var npc in npcs)
        {
            Assert.False(map.Grid.IsBlocked(npc.X, npc.Y), $"'{npc.Id}' em ({npc.X}, {npc.Y}) bloqueado.");
            Assert.False(InExit(map, npc.X, npc.Y), $"'{npc.Id}' em ({npc.X}, {npc.Y}) dentro da saída.");

            // O QuestWalkthrough fala com o NPC parado ao lado dele.
            Assert.Contains(
                new[] { (1, 0), (-1, 0), (0, 1), (0, -1) },
                d => !map.Grid.IsBlocked(npc.X + d.Item1, npc.Y + d.Item2) && !InExit(map, npc.X + d.Item1, npc.Y + d.Item2));

            Assert.True(TestGameData.Real.TryGetNpc(npc.Id, out var data), $"Id '{npc.Id}' fora de data/npcs.json.");
            var entity = Assert.Single(zone.NpcEntityIds, id => zone.TryGetNpcId(id, out var found) && found == npc.Id);
            Assert.True(zone.TryGetEntityById(entity, out var info));
            Assert.Equal((data.Name, npc.X, npc.Y), (info.Name, info.X, info.Y));
        }

        var board = Assert.Single(npcs, p => p.Id == "quadro-de-avisos-tharn");
        Assert.True(TestGameData.Real.TryGetNpc(board.Id, out var boardData));
        Assert.Equal(NpcKind.NoticeBoard, boardData.Kind);
    }

    [Fact]
    public void Vila_PositionsEveryNpcOfTheData()
    {
        var ids = LoadCombined(Vila).Points.Where(p => p.Type == ZonePointType.Npc).Select(p => p.Id!).ToArray();

        Assert.Equal(ids.Length, ids.Distinct().Count());
        Assert.Equal(
            TestGameData.Real.Npcs.Select(n => n.Id).Order(StringComparer.Ordinal),
            ids.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Vila_HasNoMonsterLocalNorGatherPoint()
    {
        Assert.DoesNotContain(
            LoadCombined(Vila).Points,
            p => p.Type is ZonePointType.Monster or ZonePointType.Local or ZonePointType.Gather);
    }

    [Fact]
    public void Vila_EntryRespawnAndArrivalFromPastos_ReachTheExitAndEachOther()
    {
        var vila = LoadCombined(Vila);
        var pastos = LoadCombined(Pastos);

        var entry = vila.Points.Single(p => p.Type == ZonePointType.Entry);
        var respawn = vila.Points.Single(p => p.Type == ZonePointType.Respawn);
        var exit = Assert.Single(vila.Exits);
        var arrival = Assert.Single(pastos.Exits, e => e.DestinationZone == Vila);
        Assert.False(vila.Grid.IsBlocked(arrival.DestinationX, arrival.DestinationY), "A chegada vinda dos Pastos está bloqueada.");
        Assert.False(InExit(vila, arrival.DestinationX, arrival.DestinationY), "A chegada vinda dos Pastos está dentro da saída.");

        var starts = new[] { (entry.X, entry.Y), (respawn.X, respawn.Y), (arrival.DestinationX, arrival.DestinationY) };
        foreach (var (sx, sy) in starts)
        {
            var reached = Reachable(vila.Grid, sx, sy);
            Assert.True(
                Enumerable.Range(exit.X, exit.Width).Any(x => Enumerable.Range(exit.Y, exit.Height).Any(y => reached[y, x])),
                $"Sem caminho livre de ({sx}, {sy}) até a saída para os Pastos.");
            foreach (var (tx, ty) in starts)
            {
                Assert.True(reached[ty, tx], $"Sem caminho livre de ({sx}, {sy}) até ({tx}, {ty}).");
            }

            foreach (var npc in vila.Points.Where(p => p.Type == ZonePointType.Npc))
            {
                Assert.True(reached[npc.Y, npc.X], $"Sem caminho livre de ({sx}, {sy}) até '{npc.Id}'.");
            }
        }
    }

    [Fact]
    public void Config_CitesTheFifteenVillageStamps_NoneWithLpcFazenda()
    {
        var stamps = ConfigStamps();
        var names = stamps.Select(s => s.Name).Distinct().ToList();

        Assert.All(VillageStamps, name => Assert.Contains(name, names));
        foreach (var name in names)
        {
            var text = File.ReadAllText(Path.Combine(RepositoryRoot(), "tools", "carimbos", name + ".tmj"));
            Assert.DoesNotContain("lpc-fazenda", text, StringComparison.Ordinal);
        }
    }

    [Theory]
    [MemberData(nameof(NpcStamps))]
    public void Vila_EachNpcIsInsideOrBesideItsStamp(string npcId, string stamp)
    {
        var map = LoadCombined(Vila);
        var npc = Assert.Single(map.Points, p => p.Type == ZonePointType.Npc && p.Id == npcId);
        var rect = Assert.Single(ConfigStamps(), s => s.Name == stamp);

        Assert.InRange(ChebyshevToRect(npc.X, npc.Y, rect.X, rect.Y, rect.Width, rect.Height), 0, 2);
    }

    [Fact]
    public void Vila_RespawnIsInsideOrBesideTheTemple()
    {
        var respawn = LoadCombined(Vila).Points.Single(p => p.Type == ZonePointType.Respawn);
        var temple = Assert.Single(ConfigStamps(), s => s.Name == "templo-doran");

        Assert.InRange(ChebyshevToRect(respawn.X, respawn.Y, temple.X, temple.Y, temple.Width, temple.Height), 0, 2);
    }

    /// <summary>
    /// A paliçada fecha a vila: com os portões tapados (o vão entre os trechos
    /// do lado norte e a abertura do <c>palicada-portao</c>), quem sai da
    /// entrada não passa do retângulo dos carimbos de paliçada; sem tapar, a
    /// saída é alcançada (ver <see cref="Vila_EntryRespawnAndArrivalFromPastos_ReachTheExitAndEachOther"/>).
    /// </summary>
    [Fact]
    public void Vila_PalisadeClosesTheVillageExceptAtTheGates()
    {
        var map = LoadCombined(Vila);
        var entry = map.Points.Single(p => p.Type == ZonePointType.Entry);
        var fences = ConfigStamps().Where(s => s.Name.StartsWith("palicada-", StringComparison.Ordinal)).ToList();
        Assert.Contains(fences, s => s.Name == "palicada-trecho-horizontal");
        Assert.Contains(fences, s => s.Name == "palicada-trecho-vertical");
        Assert.Contains(fences, s => s.Name == "palicada-portao");

        var left = fences.Min(s => s.X);
        var top = fences.Min(s => s.Y);
        var right = fences.Max(s => s.X + s.Width - 1);
        var bottom = fences.Max(s => s.Y + s.Height - 1);
        bool InsideBox(int x, int y) => x >= left && x <= right && y >= top && y <= bottom;
        bool InFence(int x, int y) => fences.Any(s => x >= s.X && x < s.X + s.Width && y >= s.Y && y < s.Y + s.Height);

        // Vão do norte: tiles das fileiras dos trechos de cima, entre o primeiro e
        // o último deles, fora de qualquer carimbo.
        var north = fences.Where(s => s.Y == top).ToList();
        var northRows = north.Max(s => s.Height);
        var northStart = north.Min(s => s.X);
        var northEnd = north.Max(s => s.X + s.Width - 1);
        bool NorthGap(int x, int y) => y >= top && y < top + northRows && x > northStart && x < northEnd && !InFence(x, y);
        var gate = fences.Single(s => s.Name == "palicada-portao");
        bool SouthGate(int x, int y) => x >= gate.X && x < gate.X + gate.Width && y >= gate.Y && y < gate.Y + gate.Height;

        Assert.True(InsideBox(entry.X, entry.Y), "A entrada fica fora da paliçada.");
        Assert.Contains(
            Enumerable.Range(left, right - left + 1),
            x => NorthGap(x, top) && !map.Grid.IsBlocked(x, top));

        var reached = Reachable(map.Grid, entry.X, entry.Y, (x, y) => NorthGap(x, y) || SouthGate(x, y));
        for (var y = 0; y < map.Grid.Height; y++)
        {
            for (var x = 0; x < map.Grid.Width; x++)
            {
                Assert.False(reached[y, x] && !InsideBox(x, y), $"Com os portões tapados, a entrada alcança ({x}, {y}), fora da paliçada.");
            }
        }
    }

    /// <summary>O caminho de terra gerado passa pelo vão do norte, entre a saída e a vila.</summary>
    [Fact]
    public void Vila_DirtPathCrossesTheNorthGate()
    {
        using var document = VilaJson();
        var width = document.RootElement.GetProperty("width").GetInt32();
        var ground2 = Layer(document, TmjZoneReader.Ground2Layer).GetProperty("data").EnumerateArray().Select(t => t.GetUInt32()).ToArray();
        var fences = ConfigStamps().Where(s => s.Name.StartsWith("palicada-trecho-horizontal", StringComparison.Ordinal)).ToList();
        var top = fences.Min(s => s.Y);
        var north = fences.Where(s => s.Y == top).OrderBy(s => s.X).ToList();

        // Vão: entre o fim de um trecho e o começo do seguinte, na fileira de cima.
        var gapStart = -1;
        var gapEnd = -1;
        for (var i = 0; i + 1 < north.Count; i++)
        {
            if (north[i + 1].X > north[i].X + north[i].Width)
            {
                gapStart = north[i].X + north[i].Width;
                gapEnd = north[i + 1].X - 1;
            }
        }

        Assert.True(gapStart >= 0, "O lado norte da paliçada não tem vão.");
        Assert.Contains(Enumerable.Range(gapStart, gapEnd - gapStart + 1), x => ground2[(top * width) + x] != 0);
        var exit = Assert.Single(LoadCombined(Vila).Exits);
        Assert.InRange(exit.X, gapStart - exit.Width, gapEnd);
    }
}
