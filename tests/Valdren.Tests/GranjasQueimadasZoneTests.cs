using System.Globalization;
using System.Text.Json;
using Valdren.Shared.World;
using Valdren.ZoneGen;
using Xunit.Abstractions;

namespace Valdren.Tests;

/// <summary>
/// As Granjas Queimadas geradas pelo gerador v2 (issue #150), com a configuração
/// de <c>data/geracao/zonas/granjas-queimadas.json</c> e os carimbos
/// <c>granja-queimada</c>, <c>celeiro-queimado</c>, <c>espantalho-lavoura</c>,
/// <c>cerca-caida</c> e <c>cemiterio</c> de <c>tools/carimbos/</c>: chão com
/// manchas de terra queimada e cinzas, três granjas em ruína (casa e celeiro),
/// lavouras mortas com espantalho, cercas caídas, árvores secas, o cemitério de
/// onde vêm os mortos e uma luz ambiente cinzenta. As posições são provisórias
/// (ver <c>docs/design/2026-12-03-valores-provisorios-granjas-queimadas-v2.md</c>);
/// os testes conferem as regras e leem as posições da zona e da configuração.
/// Substitui os testes do rascunho de 160×160 de <c>tools/gerar-zonas-rascunho.cs</c>.
/// </summary>
public class GranjasQueimadasZoneTests(ITestOutputHelper output)
{
    private const string Granjas = "granjas-queimadas";
    private const string Vau = "vau-do-tharn";
    private const string Colinas = "colinas-do-vigia";
    private const string Orla = "orla-da-mata";
    private const string House = "granja-queimada";
    private const string Barn = "celeiro-queimado";
    private const string Field = "espantalho-lavoura";
    private const string Fence = "cerca-caida";
    private const string Cemetery = "cemiterio";

    /// <summary>GID da base da <c>arvore_seca</c>: tile 81 do <c>lpc-objetos-diversos.tsj</c> (<c>firstgid</c> 2049).</summary>
    private const uint DeadTreeBaseGid = 2049 + 81;

    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

    private static readonly Lazy<(GeneratedZone Zone, ZoneGenInputs Inputs)> Generated = new(() =>
    {
        var repo = RepositoryRoot();
        var inputs = ZoneGenCli.Load(repo, ConfigPath(), Path.Combine(repo, "tools", "carimbos"));
        return (TerrainGenerator.Generate(inputs), inputs);
    });

    private static ZoneMap Load() => VilaDeTharnZoneTests.LoadCombined(Granjas);

    private static string ConfigPath() => Path.Combine(RepositoryRoot(), "data", "geracao", "zonas", Granjas + ".json");

    private static JsonDocument Config() => JsonDocument.Parse(File.ReadAllText(ConfigPath()));

    private static JsonDocument GranjasJson() => JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir, "zones", Granjas + ".tmj")));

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

    private static JsonElement? PropertyElement(JsonElement obj, string name) =>
        obj.GetProperty("properties").EnumerateArray()
            .Where(p => p.GetProperty("name").GetString() == name)
            .Select(p => (JsonElement?)p)
            .SingleOrDefault();

    private static string? Property(JsonElement obj, string name) =>
        PropertyElement(obj, name)?.GetProperty("value").ToString();

    private static string? PropertyType(JsonElement obj, string name) =>
        PropertyElement(obj, name)?.GetProperty("type").GetString();

    /// <summary>Nomes dos pontos, na ordem da camada <c>pontos</c> (a mesma de <see cref="ZoneMap.Points"/>).</summary>
    private static string[] PointNames()
    {
        using var document = GranjasJson();
        return document.RootElement.GetProperty("layers").EnumerateArray()
            .Single(l => l.GetProperty("name").GetString() == TmjZoneReader.PointsLayer)
            .GetProperty("objects").EnumerateArray()
            .Select(o => o.GetProperty("name").GetString()!)
            .ToArray();
    }

    /// <summary>Ponto da zona pelo nome.</summary>
    private static ZonePoint Point(ZoneMap map, string name)
    {
        var names = PointNames();
        Assert.Equal(names.Length, map.Points.Count);
        var index = Array.IndexOf(names, name);
        Assert.True(index >= 0, $"Ponto '{name}' fora da zona.");
        return map.Points[index];
    }

    /// <summary>Retângulos colados de um carimbo, lidos da zona gerada.</summary>
    private static (int X, int Y, int Width, int Height)[] StampRects(string name) =>
        Generated.Value.Zone.StampAreas
            .Where(s => s.Name == name)
            .Select(s => (s.X, s.Y, s.Width, s.Height))
            .ToArray();

    private static (int X, int Y, int Width, int Height) CemeteryRect() => Assert.Single(StampRects(Cemetery));

    private static bool InRect((int X, int Y, int Width, int Height) r, int x, int y, int margin = 0) =>
        x >= r.X - margin && x < r.X + r.Width + margin && y >= r.Y - margin && y < r.Y + r.Height + margin;

    private static bool InAnyStamp(int x, int y) =>
        Generated.Value.Zone.StampAreas.Any(s => InRect((s.X, s.Y, s.Width, s.Height), x, y));

    private static int ChebyshevToRect(int x, int y, (int X, int Y, int Width, int Height) r)
    {
        var dx = Math.Max(Math.Max(r.X - x, 0), x - (r.X + r.Width - 1));
        var dy = Math.Max(Math.Max(r.Y - y, 0), y - (r.Y + r.Height - 1));
        return Math.Max(dx, dy);
    }

    private static int ChebyshevBetween((int X, int Y, int Width, int Height) a, (int X, int Y, int Width, int Height) b)
    {
        var dx = Math.Max(Math.Max(b.X - (a.X + a.Width - 1), 0), a.X - (b.X + b.Width - 1));
        var dy = Math.Max(Math.Max(b.Y - (a.Y + a.Height - 1), 0), a.Y - (b.Y + b.Height - 1));
        return Math.Max(dx, dy);
    }

    private static int ChebyshevToExit(int x, int y, ZoneExit e) => ChebyshevToRect(x, y, (e.X, e.Y, e.Width, e.Height));

    /// <summary>Ids locais (no <c>lpc-terreno</c>) de todas as peças de um bloco de terreno.</summary>
    private static HashSet<int> BlockTiles(string block)
    {
        var found = Generated.Value.Inputs.Blocks.Find(block)!;
        var tiles = found.Roles.Values.ToHashSet();
        tiles.UnionWith(found.Variations);
        return tiles;
    }

    private static bool Ground2Is(HashSet<int> tiles, int x, int y)
    {
        var zone = Generated.Value.Zone;
        var gid = zone.Ground2[(y * zone.Width) + x];
        return gid != 0 && tiles.Contains((int)gid - 1);
    }

    /// <summary>Células de terra do caminho: no traçado do caminho e com tile do bloco <c>terra</c> no <c>chao_2</c>.</summary>
    private static bool[,] RoadCells()
    {
        var zone = Generated.Value.Zone;
        var terra = BlockTiles("terra");
        var result = new bool[zone.Width, zone.Height];
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                result[x, y] = zone.PathMask[x, y] && Ground2Is(terra, x, y);
            }
        }

        return result;
    }

    private static IEnumerable<(int X, int Y)> Cells(bool[,] cells)
    {
        for (var y = 0; y < cells.GetLength(1); y++)
        {
            for (var x = 0; x < cells.GetLength(0); x++)
            {
                if (cells[x, y])
                {
                    yield return (x, y);
                }
            }
        }
    }

    /// <summary>Menor distância de Chebyshev de (x, y) até uma célula marcada.</summary>
    private static int DistanceTo(bool[,] cells, int x, int y) =>
        Cells(cells).Select(c => Math.Max(Math.Abs(c.X - x), Math.Abs(c.Y - y))).DefaultIfEmpty(int.MaxValue).Min();

    /// <summary>As três chegadas nas Granjas: vindas do Vau, das Colinas e da Orla, lidas das saídas delas.</summary>
    private static (int X, int Y)[] Arrivals() =>
        new[] { Vau, Colinas, Orla }
            .Select(z => Assert.Single(VilaDeTharnZoneTests.LoadCombined(z).Exits, e => e.DestinationZone == Granjas))
            .Select(e => (e.DestinationX, e.DestinationY))
            .ToArray();

    /// <summary>
    /// Tiles alcançáveis a partir de um tile livre, andando em 8 direções com a
    /// regra de canto do servidor (<see cref="TilePathfinder.CanStep"/>).
    /// </summary>
    private static bool[,] Reachable(ZoneGrid grid, int startX, int startY)
    {
        Assert.False(grid.IsBlocked(startX, startY), $"Origem ({startX}, {startY}) bloqueada.");

        bool IsPassable(int x, int y) =>
            x >= 0 && y >= 0 && x < grid.Width && y < grid.Height && !grid.IsBlocked(x, y);

        var seen = new bool[grid.Height, grid.Width];
        var queue = new Queue<(int X, int Y)>();
        seen[startY, startX] = true;
        queue.Enqueue((startX, startY));

        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            foreach (var (dx, dy) in TilePathfinder.Directions)
            {
                if (!TilePathfinder.CanStep(IsPassable, x, y, dx, dy) || seen[y + dy, x + dx])
                {
                    continue;
                }

                seen[y + dy, x + dx] = true;
                queue.Enqueue((x + dx, y + dy));
            }
        }

        return seen;
    }

    private static bool TouchesExit(bool[,] reachable, ZoneExit exit)
    {
        for (var y = exit.Y; y < exit.Y + exit.Height; y++)
        {
            for (var x = exit.X; x < exit.X + exit.Width; x++)
            {
                if (reachable[y, x])
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static (int X, int Y, int Width, int Height) SpawnRect(ZonePoint point) =>
        (point.X - point.Radius, point.Y - point.Radius, (2 * point.Radius) + 1, (2 * point.Radius) + 1);

    /// <summary>Área de vagar de um ponto de monstro (raio mais o extra do servidor).</summary>
    private static (int X, int Y, int Width, int Height) WanderRect(ZonePoint point)
    {
        var reach = point.Radius + new Valdren.Server.World.MonsterAiOptions().WanderExtraRadiusTiles;
        return (point.X - reach, point.Y - reach, (2 * reach) + 1, (2 * reach) + 1);
    }

    private static bool HasFreeNeighbour(ZoneMap map, int x, int y) =>
        new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Any(d => !map.Grid.IsBlocked(x + d.Item1, y + d.Item2));

    /// <summary>
    /// Regras de um <c>local</c> ao lado de um carimbo: fora da reserva, a até 4
    /// tiles do retângulo, em tile livre, com terra do caminho a até 2 tiles e a
    /// coluna que o <c>QuestWalkthrough.WalkIntoLocal</c> percorre livre.
    /// </summary>
    private static void AssertLocalBesideStamp(ZoneMap map, ZonePoint local, (int X, int Y, int Width, int Height) stamp)
    {
        Assert.False(InRect(stamp, local.X, local.Y, margin: 1), $"O local '{local.Id}' dentro da reserva do carimbo.");
        Assert.InRange(ChebyshevToRect(local.X, local.Y, stamp), 1, 4);
        Assert.False(map.Grid.IsBlocked(local.X, local.Y), $"O local '{local.Id}' em tile bloqueado.");
        Assert.True(DistanceTo(RoadCells(), local.X, local.Y) <= 2, $"O local '{local.Id}' longe da terra do caminho.");
        for (var y = local.Y; y <= local.Y + local.Radius + 1; y++)
        {
            Assert.False(map.Grid.IsBlocked(local.X, y), $"Tile ({local.X}, {y}) da coluna do local '{local.Id}' bloqueado.");
        }
    }

    [Fact]
    public void Granjas_Has96x96Tiles_IsNotSafe_HasAGreyAmbientLight_AndComesFromGeneratorV2_WithTheFarmTileset()
    {
        var map = Load();
        Assert.Equal((96, 96), (map.Grid.Width, map.Grid.Height));
        Assert.False(map.IsSafe);

        Assert.NotNull(map.AmbientLight);
        var luminance = map.AmbientLight!.Value.Luminance;
        output.WriteLine($"Luminância da luz ambiente: {luminance:F3}");
        Assert.InRange(luminance, 0.5, 0.75);
        Assert.False(ZoneLights.IsDark(map.AmbientLight), $"Luz ambiente {map.AmbientLight} é escura.");

        using var document = GranjasJson();
        using var config = Config();
        var root = document.RootElement;
        Assert.Equal("v2", Property(root, "gerador"));
        Assert.Equal("True", Property(root, "provisorio"));
        Assert.Equal(config.RootElement.GetProperty("semente").GetInt32().ToString(CultureInfo.InvariantCulture), Property(root, "semente"));
        Assert.Null(Property(root, "segura"));
        Assert.Null(Property(root, "ajustada_a_mao"));
        Assert.Equal("color", PropertyType(root, "luz_ambiente"));
        Assert.Equal(config.RootElement.GetProperty("luzAmbiente").GetString(), Property(root, "luz_ambiente"));

        var farm = Assert.Single(
            root.GetProperty("tilesets").EnumerateArray(),
            t => t.GetProperty("source").GetString() == "../tilesets/lpc-fazenda.tsj");
        Assert.Equal(5153, farm.GetProperty("firstgid").GetInt32());
    }

    [Fact]
    public void Config_IsProvisional_NotSafe_WithoutWaterOrPlateaus_AndCitesTheStamps()
    {
        using var config = Config();
        var root = config.RootElement;
        Assert.True(root.GetProperty("provisorio").GetBoolean());
        Assert.False(root.TryGetProperty("segura", out _));
        Assert.False(root.TryGetProperty("rios", out _));
        Assert.False(root.TryGetProperty("lagos", out _));
        Assert.False(root.TryGetProperty("platos", out _));
        Assert.True(root.TryGetProperty("luzAmbiente", out _));

        var stamps = root.GetProperty("carimbos").EnumerateArray().Select(c => c.GetProperty("arquivo").GetString()).ToArray();
        Assert.Single(stamps, s => s == Cemetery);
        Assert.Equal(3, stamps.Count(s => s == House));
        Assert.Equal(3, stamps.Count(s => s == Barn));
        Assert.True(stamps.Count(s => s == Field) >= 3, "Menos de 3 lavouras com espantalho.");
        Assert.True(stamps.Count(s => s == Fence) >= 3, "Menos de 3 cercas caídas.");
    }

    [Fact]
    public void Generation_HasNoWaterCrossingWarning()
    {
        Assert.Empty(Generated.Value.Zone.Warnings);
    }

    /// <summary>
    /// Terra queimada e cinzas: o <c>chao_2</c> tem <c>terra_vermelha</c> e
    /// <c>cascalho_escuro</c> fora do caminho e dos carimbos, juntos em pelo
    /// menos 12% dessas células; não há grama florida.
    /// </summary>
    [Fact]
    public void Ground_HasBurnedEarthAndAshes_AndNoFloweredGrass()
    {
        var (zone, _) = Generated.Value;
        var burned = BlockTiles("terra_vermelha");
        var ashes = BlockTiles("cascalho_escuro");
        var flowers = BlockTiles("grama_florida");

        var cells = 0;
        var burnedCells = 0;
        var ashCells = 0;
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                Assert.False(Ground2Is(flowers, x, y), $"Grama florida em ({x}, {y}).");
                if (zone.PathMask[x, y] || InAnyStamp(x, y))
                {
                    continue;
                }

                cells++;
                if (Ground2Is(burned, x, y))
                {
                    burnedCells++;
                }

                if (Ground2Is(ashes, x, y))
                {
                    ashCells++;
                }
            }
        }

        var fraction = (double)(burnedCells + ashCells) / cells;
        output.WriteLine($"Terra queimada: {burnedCells} células; cinzas: {ashCells} células; juntas: {fraction:P1}");
        Assert.True(burnedCells > 0, "Sem terra queimada no chao_2.");
        Assert.True(ashCells > 0, "Sem cinzas no chao_2.");
        Assert.True(fraction >= 0.12, $"Terra queimada e cinzas cobrem só {fraction:P1} das células fora do caminho e dos carimbos.");
    }

    [Fact]
    public void DeadTrees_HaveAtLeastEightBases()
    {
        var (zone, _) = Generated.Value;
        var bases = zone.Objects.Count(g => g == DeadTreeBaseGid);
        output.WriteLine($"Bases de árvore seca: {bases}");
        Assert.True(bases >= 8, $"Só {bases} base(s) de árvore seca.");
        Assert.Contains(zone.PlacedObjects, o => o.Name == "arvore_seca");
    }

    /// <summary>
    /// Pelo menos 3 lavouras mortas com espantalho, cada uma a até 12 tiles de
    /// uma casa ou de um celeiro queimado.
    /// </summary>
    [Fact]
    public void DeadFields_AreNextToTheFarms()
    {
        var fields = StampRects(Field);
        Assert.True(fields.Length >= 3, $"Só {fields.Length} lavoura(s) com espantalho.");
        var farms = StampRects(House).Concat(StampRects(Barn)).ToArray();
        Assert.All(fields, f => Assert.True(
            farms.Min(b => ChebyshevBetween(f, b)) <= 12,
            $"Lavoura em ({f.X}, {f.Y}) a mais de 12 tiles de uma granja."));
    }

    /// <summary>
    /// Três granjas em ruína: três casas e três celeiros queimados, cada casa com
    /// um celeiro a até 16 tiles; nenhum carimbo cruza saída, outro carimbo ou a
    /// faixa de chegada (a 4 tiles da saída).
    /// </summary>
    [Fact]
    public void Farms_AreThreeHousesWithTheirBarns_AwayFromExitsArrivalsAndEachOther()
    {
        var map = Load();
        var houses = StampRects(House);
        var barns = StampRects(Barn);
        Assert.Equal(3, houses.Length);
        Assert.Equal(3, barns.Length);
        Assert.All(houses, h => Assert.True(
            barns.Min(b => ChebyshevBetween(h, b)) <= 16,
            $"Casa em ({h.X}, {h.Y}) sem celeiro a até 16 tiles."));

        var arrivals = Arrivals();
        var all = Generated.Value.Zone.StampAreas.Select(s => (s.X, s.Y, s.Width, s.Height)).ToArray();
        for (var i = 0; i < all.Length; i++)
        {
            var stamp = all[i];
            for (var j = i + 1; j < all.Length; j++)
            {
                Assert.True(ChebyshevBetween(stamp, all[j]) >= 1, $"Carimbos em ({stamp.X}, {stamp.Y}) e ({all[j].X}, {all[j].Y}) se cruzam.");
            }

            foreach (var exit in map.Exits)
            {
                Assert.True(
                    ChebyshevBetween(stamp, (exit.X, exit.Y, exit.Width, exit.Height)) > 4,
                    $"Carimbo em ({stamp.X}, {stamp.Y}) cruza a saída para '{exit.DestinationZone}' ou a faixa de chegada dela.");
            }

            Assert.All(arrivals, a => Assert.False(InRect(stamp, a.X, a.Y, margin: 1), $"Chegada {a} na reserva do carimbo em ({stamp.X}, {stamp.Y})."));
        }
    }

    /// <summary>
    /// Pelo menos 3 cercas caídas coladas (os tiles do carimbo estão na zona),
    /// fora das áreas de surgimento e a pelo menos 2 tiles da terra do caminho.
    /// </summary>
    [Fact]
    public void Fences_ArePasted_AwayFromTheRoadAndTheSpawnAreas()
    {
        var (zone, _) = Generated.Value;
        var map = Load();
        var fences = StampRects(Fence);
        Assert.True(fences.Length >= 3, $"Só {fences.Length} cerca(s) caída(s).");

        using var stamp = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "tools", "carimbos", Fence + ".tmj")));
        var layers = stamp.RootElement.GetProperty("layers").EnumerateArray()
            .ToDictionary(l => l.GetProperty("name").GetString()!, l => l.GetProperty("data").EnumerateArray().Select(d => d.GetUInt32()).ToArray());
        var width = stamp.RootElement.GetProperty("width").GetInt32();
        var zoneLayers = new Dictionary<string, uint[]> { ["objetos"] = zone.Objects, ["acima"] = zone.Above, ["colisao"] = zone.Collision };

        var road = RoadCells();
        var spawns = map.Points.Where(p => p.Type == ZonePointType.Monster).Select(SpawnRect).ToArray();
        foreach (var fence in fences)
        {
            var pasted = 0;
            foreach (var (layer, cells) in zoneLayers)
            {
                if (!layers.TryGetValue(layer, out var data))
                {
                    continue;
                }

                for (var i = 0; i < data.Length; i++)
                {
                    if (data[i] == 0)
                    {
                        continue;
                    }

                    var (x, y) = (fence.X + (i % width), fence.Y + (i / width));
                    Assert.Equal(data[i], cells[(y * zone.Width) + x]);
                    pasted++;
                }
            }

            Assert.True(pasted > 0, $"Cerca em ({fence.X}, {fence.Y}) sem tiles de cerca.");

            for (var y = fence.Y; y < fence.Y + fence.Height; y++)
            {
                for (var x = fence.X; x < fence.X + fence.Width; x++)
                {
                    Assert.True(DistanceTo(road, x, y) >= 2, $"Tile ({x}, {y}) da cerca encosta na estrada.");
                    Assert.DoesNotContain(spawns, s => InRect(s, x, y));
                }
            }
        }
    }

    /// <summary>
    /// O cemitério fica no terço norte, a pelo menos 10 tiles das saídas; o
    /// portão (células (4–6, 8) do carimbo) é livre, e o interior livre (fileiras
    /// 1 e 4, colunas 1–9, e o bloco (4–6, 6–8)) é alcançável das três chegadas.
    /// </summary>
    [Fact]
    public void Cemetery_IsInTheNorthernThird_AwayFromExits_WithAFreeGateAndAReachableInside()
    {
        var map = Load();
        var cemetery = CemeteryRect();
        Assert.Equal((11, 9), (cemetery.Width, cemetery.Height));
        Assert.True(cemetery.Y <= 31, "O cemitério fora do terço norte.");

        foreach (var exit in map.Exits)
        {
            Assert.True(
                ChebyshevBetween(cemetery, (exit.X, exit.Y, exit.Width, exit.Height)) >= 10,
                $"Cemitério a menos de 10 tiles da saída para '{exit.DestinationZone}'.");
        }

        var inside = new List<(int X, int Y)>();
        for (var x = 1; x <= 9; x++)
        {
            inside.Add((x, 1));
            inside.Add((x, 4));
        }

        for (var y = 6; y <= 8; y++)
        {
            for (var x = 4; x <= 6; x++)
            {
                inside.Add((x, y));
            }
        }

        foreach (var (ax, ay) in Arrivals())
        {
            var reachable = Reachable(map.Grid, ax, ay);
            foreach (var (cx, cy) in inside)
            {
                var (x, y) = (cemetery.X + cx, cemetery.Y + cy);
                Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do cemitério bloqueado.");
                Assert.True(reachable[y, x], $"Tile ({x}, {y}) do cemitério fora de alcance da chegada ({ax}, {ay}).");
            }
        }
    }

    /// <summary>
    /// O <c>local_cemiterio</c> fica logo ao sul do portão, fora da reserva, e os
    /// mortos do cemitério ficam fora dele, a até 8 tiles, um a oeste e outro a
    /// leste do local.
    /// </summary>
    [Fact]
    public void CemeteryLocal_IsSouthOfTheGate_WithTheCemeteryDeadOnEachSide()
    {
        var map = Load();
        var cemetery = CemeteryRect();
        var local = Point(map, "local_cemiterio");
        Assert.Equal((ZonePointType.Local, "cemiterio-das-granjas", 3), (local.Type, local.Id, local.Radius));
        AssertLocalBesideStamp(map, local, cemetery);
        Assert.True(local.Y > cemetery.Y + cemetery.Height - 1, "O local não fica ao sul do cemitério.");

        var west = Point(map, "mortos_cemiterio_oeste");
        var east = Point(map, "mortos_cemiterio_leste");
        foreach (var dead in new[] { west, east })
        {
            Assert.False(InRect(cemetery, dead.X, dead.Y), $"Mortos em ({dead.X}, {dead.Y}) dentro do cemitério.");
            Assert.True(ChebyshevToRect(dead.X, dead.Y, cemetery) <= 8, $"Mortos em ({dead.X}, {dead.Y}) longe do cemitério.");
        }

        Assert.True(west.X < local.X, "Os mortos do oeste não ficam a oeste do local.");
        Assert.True(east.X > local.X, "Os mortos do leste não ficam a leste do local.");
    }

    /// <summary>
    /// Granja do Norte: o local da casa ao lado de uma casa queimada; a caixa de
    /// cartas e o arqueiro dentro dela; os saqueadores a até 14 tiles do arqueiro.
    /// </summary>
    [Fact]
    public void NorthFarm_HasItsLocal_TheLetterBoxAndTheArcherInsideTheHouse()
    {
        var map = Load();
        var local = Point(map, "local_granja_norte");
        Assert.Equal((ZonePointType.Local, "casa-da-granja-norte", 3), (local.Type, local.Id, local.Radius));
        var house = StampRects(House).OrderBy(h => ChebyshevToRect(local.X, local.Y, h)).First();
        AssertLocalBesideStamp(map, local, house);

        var box = Point(map, "caixa_granja_norte");
        Assert.Equal((ZonePointType.Gather, "caixa-de-cartas", 30), (box.Type, box.Id, box.RespawnSeconds));
        Assert.True(InRect(house, box.X, box.Y), "A caixa de cartas fora da casa da Granja do Norte.");
        Assert.False(map.Grid.IsBlocked(box.X, box.Y));
        Assert.True(HasFreeNeighbour(map, box.X, box.Y), "A caixa de cartas sem vizinho livre.");

        var archer = Point(map, "arqueiro_casa_norte");
        Assert.True(InRect(house, archer.X, archer.Y), "O arqueiro do norte fora da casa da Granja do Norte.");
        var raiders = Point(map, "saqueadores_granja_norte");
        Assert.True(TileDistance.Chebyshev(raiders.X, raiders.Y, archer.X, archer.Y) <= 14, "Saqueadores longe da Granja do Norte.");
    }

    /// <summary>
    /// Granjas do Leste e do Sul: cada arqueiro numa casa diferente (e não na do
    /// Norte), os arqueiros do celeiro num celeiro, e os saqueadores perto.
    /// </summary>
    [Fact]
    public void EastAndSouthFarms_HaveTheirArchersAndRaiders()
    {
        var map = Load();
        var houses = StampRects(House);
        int HouseOf(ZonePoint p)
        {
            var index = Array.FindIndex(houses, h => InRect(h, p.X, p.Y));
            Assert.True(index >= 0, $"Arqueiro em ({p.X}, {p.Y}) fora de uma casa.");
            return index;
        }

        var north = HouseOf(Point(map, "arqueiro_casa_norte"));
        var eastArcher = Point(map, "arqueiro_casa_leste");
        var southArcher = Point(map, "arqueiro_casa_sul");
        var east = HouseOf(eastArcher);
        var south = HouseOf(southArcher);
        Assert.Equal(3, new[] { north, east, south }.Distinct().Count());

        Assert.True(ChebyshevToRect(Point(map, "saqueadores_casa_leste").X, Point(map, "saqueadores_casa_leste").Y, houses[east]) <= 14);
        Assert.True(ChebyshevToRect(Point(map, "saqueadores_casa_sul").X, Point(map, "saqueadores_casa_sul").Y, houses[south]) <= 14);

        var barnArchers = Point(map, "arqueiros_celeiro_leste");
        var barn = Assert.Single(StampRects(Barn), b => InRect(b, barnArchers.X, barnArchers.Y));
        var barnRaiders = Point(map, "saqueadores_celeiro_leste");
        Assert.True(ChebyshevToRect(barnRaiders.X, barnRaiders.Y, barn) <= 14, "Saqueadores longe do celeiro do leste.");
    }

    /// <summary>
    /// As 4 espigas ficam em tiles livres, a até 3 tiles da mesma lavoura, fora
    /// da reserva dela, cada uma com um vizinho livre; a lavoura fica na metade sul.
    /// </summary>
    [Fact]
    public void Spikes_SurroundOneSouthernDeadField()
    {
        var map = Load();
        var spikes = new[] { 1, 2, 3, 4 }.Select(i => Point(map, $"espiga_campo_sul_{i}")).ToArray();
        Assert.All(spikes, s => Assert.Equal((ZonePointType.Gather, "espiga-das-granjas", 30), (s.Type, s.Id, s.RespawnSeconds)));

        var field = Assert.Single(StampRects(Field), f => spikes.All(s => ChebyshevToRect(s.X, s.Y, f) <= 3));
        Assert.True(field.Y >= 48, "A lavoura das espigas fora da metade sul.");
        Assert.All(spikes, s =>
        {
            Assert.False(InRect(field, s.X, s.Y, margin: 1), $"Espiga em ({s.X}, {s.Y}) na reserva da lavoura.");
            Assert.False(map.Grid.IsBlocked(s.X, s.Y), $"Espiga em ({s.X}, {s.Y}) bloqueada.");
            Assert.True(HasFreeNeighbour(map, s.X, s.Y), $"Espiga em ({s.X}, {s.Y}) sem vizinho livre.");
        });
    }

    [Fact]
    public void KeepsTheThreeExits_WithTheirNamesSizesAndDestinations_NoneReserved_OnTheirEdges()
    {
        using var document = GranjasJson();
        var exits = document.RootElement.GetProperty("layers").EnumerateArray()
            .Single(l => l.GetProperty("name").GetString() == TmjZoneReader.ExitsLayer)
            .GetProperty("objects").EnumerateArray()
            .Select(o => (o.GetProperty("name").GetString(), Property(o, "destino_zona")))
            .ToArray();
        Assert.Equal(
            new (string?, string?)[] { ("saida_sul", Vau), ("saida_colinas", Colinas), ("saida_orla", Orla) },
            exits);

        var reserved = TharnDraftZonesTests.ReservedByDestination(Granjas);
        Assert.Equal(new[] { (Vau, false), (Colinas, false), (Orla, false) }, reserved.Select(p => (p.Key, p.Value)).ToArray());

        var map = Load();
        Assert.Equal(
            new[] { (Vau, 8, 2, 79, 4), (Colinas, 2, 8, 91, 47), (Orla, 8, 2, 79, 91) },
            map.Exits.Select(e => (e.DestinationZone, e.Width, e.Height, e.DestinationX, e.DestinationY)).ToArray());

        Assert.Equal(map.Grid.Height, map.Exits[0].Y + map.Exits[0].Height);
        Assert.Equal(0, map.Exits[1].X);
        Assert.Equal(0, map.Exits[2].Y);
    }

    [Fact]
    public void KeepsTheTwentyTwoPoints_WithTheSameNamesIdsQuantitiesRadiiLevelsAndRespawns()
    {
        Assert.Equal(
            new[]
            {
                "mortos_campo_sul", "mortos_campo_sul_fundo", "mortos_campo_norte", "mortos_campo_norte_sul",
                "mortos_campo_leste", "mortos_cemiterio_oeste", "mortos_cemiterio_leste",
                "saqueadores_estrada_sul", "saqueadores_casa_sul", "saqueadores_granja_norte",
                "saqueadores_casa_leste", "saqueadores_celeiro_leste",
                "arqueiro_casa_norte", "arqueiro_casa_leste", "arqueiro_casa_sul", "arqueiros_celeiro_leste",
                "local_granja_norte", "caixa_granja_norte",
                "espiga_campo_sul_1", "espiga_campo_sul_2", "espiga_campo_sul_3", "espiga_campo_sul_4",
                "local_cemiterio",
            },
            PointNames());

        var map = Load();
        Assert.Equal(
            new (ZonePointType, string?, int, int, int?, int?)[]
            {
                (ZonePointType.Monster, "morto-das-granjas", 3, 3, 6, null),
                (ZonePointType.Monster, "morto-das-granjas", 3, 3, 6, null),
                (ZonePointType.Monster, "morto-das-granjas", 3, 3, 7, null),
                (ZonePointType.Monster, "morto-das-granjas", 3, 3, 7, null),
                (ZonePointType.Monster, "morto-das-granjas", 3, 3, 7, null),
                (ZonePointType.Monster, "morto-das-granjas", 2, 1, 8, null),
                (ZonePointType.Monster, "morto-das-granjas", 2, 1, 8, null),
                (ZonePointType.Monster, "saqueador", 2, 2, 6, null),
                (ZonePointType.Monster, "saqueador", 3, 2, 6, null),
                (ZonePointType.Monster, "saqueador", 3, 2, 7, null),
                (ZonePointType.Monster, "saqueador", 2, 2, 7, null),
                (ZonePointType.Monster, "saqueador", 3, 2, 7, null),
                (ZonePointType.Monster, "saqueador-arqueiro", 1, 0, 7, null),
                (ZonePointType.Monster, "saqueador-arqueiro", 1, 0, 7, null),
                (ZonePointType.Monster, "saqueador-arqueiro", 1, 0, 6, null),
                (ZonePointType.Monster, "saqueador-arqueiro", 2, 1, 7, null),
                (ZonePointType.Local, "casa-da-granja-norte", 1, 3, null, null),
                (ZonePointType.Gather, "caixa-de-cartas", 1, 0, null, 30),
                (ZonePointType.Gather, "espiga-das-granjas", 1, 0, null, 30),
                (ZonePointType.Gather, "espiga-das-granjas", 1, 0, null, 30),
                (ZonePointType.Gather, "espiga-das-granjas", 1, 0, null, 30),
                (ZonePointType.Gather, "espiga-das-granjas", 1, 0, null, 30),
                (ZonePointType.Local, "cemiterio-das-granjas", 1, 3, null, null),
            },
            map.Points.Select(p => (p.Type, (string?)p.Id, p.Quantity, p.Radius, p.Level, p.RespawnSeconds == 0 ? (int?)null : p.RespawnSeconds)).ToArray());

        Assert.DoesNotContain(map.Points, p => p.Type is ZonePointType.Entry or ZonePointType.Respawn or ZonePointType.Npc);
        var monsters = map.Points.Where(p => p.Type == ZonePointType.Monster).ToArray();
        Assert.Equal(16, monsters.Length);
        Assert.Equal(37, monsters.Sum(p => p.Quantity));
    }

    /// <summary>
    /// Níveis de 6 a 8, dentro da faixa de cada monstro, subindo de sul para
    /// norte: os de nível 6 ficam, em média, ao sul dos de nível 7, e os de
    /// nível 8 (cemitério) no terço norte.
    /// </summary>
    [Fact]
    public void MonsterLevels_RiseFromSouthToNorth_AndMatchData()
    {
        var monsters = Load().Points.Where(p => p.Type == ZonePointType.Monster).ToArray();
        Assert.All(monsters, p =>
        {
            Assert.True(TestGameData.Real.TryGetMonster(p.Id, out var monster), $"Id '{p.Id}' fora de data/monsters.json.");
            Assert.NotNull(p.Level);
            Assert.InRange(p.Level!.Value, 6, 8);
            Assert.InRange(p.Level!.Value, monster.MinLevel, monster.MaxLevel);
            Assert.Contains(p.Id, new[] { "morto-das-granjas", "saqueador", "saqueador-arqueiro" });
        });

        var level6 = monsters.Where(p => p.Level == 6).Average(p => p.Y);
        var level7 = monsters.Where(p => p.Level == 7).Average(p => p.Y);
        Assert.True(level6 > level7, $"Nível 6 com y médio {level6:F1}, não maior que o do nível 7 ({level7:F1}).");
        Assert.All(monsters.Where(p => p.Level == 8), p => Assert.True(p.Y <= 31, $"Monstro de nível 8 em ({p.X}, {p.Y}) fora do terço norte."));
    }

    [Fact]
    public void Points_AreFreeOutsideExits_AndReachableFromTheThreeArrivals()
    {
        var map = Load();
        var arrivals = Arrivals();
        var reachables = arrivals.Select(a => Reachable(map.Grid, a.X, a.Y)).ToArray();

        foreach (var p in map.Points)
        {
            Assert.False(map.Grid.IsBlocked(p.X, p.Y), $"Ponto '{p.Id}' em ({p.X}, {p.Y}) bloqueado.");
            Assert.All(map.Exits, e => Assert.True(ChebyshevToExit(p.X, p.Y, e) >= 1, $"Ponto '{p.Id}' em ({p.X}, {p.Y}) dentro de saída."));
            Assert.Single(map.Points, o => o.X == p.X && o.Y == p.Y);
            for (var i = 0; i < arrivals.Length; i++)
            {
                Assert.True(reachables[i][p.Y, p.X], $"Ponto '{p.Id}' em ({p.X}, {p.Y}) fora de alcance da chegada {arrivals[i]}.");
            }
        }
    }

    /// <summary>
    /// Surgimento livre, dentro da grade e sem sobrepor o de outro ponto; vagar
    /// dentro da grade, fora das saídas e da área de interesse das três chegadas,
    /// e livre fora dos carimbos (dentro deles o monstro vaga entre as paredes,
    /// lápides e restos do próprio carimbo).
    /// </summary>
    [Fact]
    public void MonsterPoints_SpawnAreaIsFree_WanderAreaStaysInsideOutsideExitsAndTheArrivalsInterest()
    {
        var map = Load();
        var sectors = new Valdren.Server.World.SectorGrid(map.Grid.Width, map.Grid.Height, Valdren.Server.World.ZoneOptions.DefaultSectorSize);
        var arrivals = Arrivals();
        var monsters = map.Points.Where(p => p.Type == ZonePointType.Monster).ToArray();

        for (var i = 0; i < monsters.Length; i++)
        {
            var point = monsters[i];
            var spawn = SpawnRect(point);
            for (var j = i + 1; j < monsters.Length; j++)
            {
                Assert.True(
                    ChebyshevBetween(spawn, SpawnRect(monsters[j])) >= 1,
                    $"Surgimento de ({point.X}, {point.Y}) sobrepõe o de ({monsters[j].X}, {monsters[j].Y}).");
            }

            for (var y = spawn.Y; y < spawn.Y + spawn.Height; y++)
            {
                for (var x = spawn.X; x < spawn.X + spawn.Width; x++)
                {
                    Assert.InRange(x, 0, map.Grid.Width - 1);
                    Assert.InRange(y, 0, map.Grid.Height - 1);
                    Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do surgimento de '{point.Id}' em ({point.X}, {point.Y}) bloqueado.");
                }
            }

            var wander = WanderRect(point);
            for (var y = wander.Y; y < wander.Y + wander.Height; y++)
            {
                for (var x = wander.X; x < wander.X + wander.Width; x++)
                {
                    Assert.InRange(x, 0, map.Grid.Width - 1);
                    Assert.InRange(y, 0, map.Grid.Height - 1);
                    if (!InAnyStamp(x, y))
                    {
                        Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do vagar de '{point.Id}' em ({point.X}, {point.Y}) bloqueado.");
                    }

                    Assert.DoesNotContain(map.Exits, e => ChebyshevToExit(x, y, e) == 0);
                    foreach (var (ax, ay) in arrivals)
                    {
                        Assert.False(
                            sectors.IsInRange(ax, ay, x, y),
                            $"Tile ({x}, {y}) do ponto de '{point.Id}' fica na área de interesse da chegada ({ax}, {ay}).");
                    }
                }
            }
        }
    }

    /// <summary>
    /// As chegadas do Vau, das Colinas e da Orla são tiles livres, a pelo menos 2
    /// tiles de toda saída e na frente da saída de volta, e delas se chega às três
    /// saídas. As Colinas e a Orla continuam chegando em (4, 80) e (40, 4).
    /// </summary>
    [Fact]
    public void Arrivals_AreFreeTilesInFrontOfTheWayBack_ReachingTheThreeExits()
    {
        var map = Load();
        var backs = new[] { Vau, Colinas, Orla };
        var arrivals = Arrivals();
        Assert.Equal((4, 80), arrivals[1]);
        Assert.Equal((40, 4), arrivals[2]);

        for (var i = 0; i < arrivals.Length; i++)
        {
            var (x, y) = arrivals[i];
            Assert.False(map.Grid.IsBlocked(x, y), $"Chegada ({x}, {y}) bloqueada.");
            Assert.All(map.Exits, e => Assert.True(ChebyshevToExit(x, y, e) >= 2, $"Chegada ({x}, {y}) perto da saída para '{e.DestinationZone}'."));

            var back = Assert.Single(map.Exits, e => e.DestinationZone == backs[i]);
            Assert.InRange(ChebyshevToExit(x, y, back), 2, 4);

            var reachable = Reachable(map.Grid, x, y);
            foreach (var exit in map.Exits)
            {
                Assert.True(TouchesExit(reachable, exit), $"Da chegada ({x}, {y}) não se chega à saída para '{exit.DestinationZone}'.");
            }
        }
    }
}
