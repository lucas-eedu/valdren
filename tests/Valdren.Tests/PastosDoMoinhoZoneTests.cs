using System.Globalization;
using System.Text.Json;
using Valdren.Shared.World;
using Valdren.ZoneGen;
using Xunit.Abstractions;

namespace Valdren.Tests;

/// <summary>
/// Os Pastos do Moinho gerados pelo gerador v2 (issue #147), com a configuração
/// de <c>data/geracao/zonas/pastos-do-moinho.json</c> e os carimbos
/// <c>moinho-abandonado</c>, <c>carroca-roubada</c>, <c>cerca-caida</c> e
/// <c>ponte-madeira-vertical</c> de <c>tools/carimbos/</c>: campo aberto com
/// grama variada e manchas de terra, riacho com ponte de madeira, moinho numa
/// clareira à vista da estrada das carroças (da Vila, ao sul, ao Vau, ao norte),
/// a carroça roubada à beira dela, cercas caídas e bosquetes. As posições são
/// provisórias (ver
/// <c>docs/design/2026-12-03-valores-provisorios-pastos-do-moinho-v2.md</c>); os
/// testes conferem as regras e leem as posições da zona e da configuração.
/// Recebeu os fatos só dos Pastos que ficavam em <see cref="TharnDraftZonesTests"/>
/// quando a zona era o rascunho de 160×160.
/// </summary>
public class PastosDoMoinhoZoneTests(ITestOutputHelper output)
{
    private const string Pastos = "pastos-do-moinho";
    private const string Vila = "vila-de-tharn";
    private const string Vau = "vau-do-tharn";
    private const string Mill = "moinho-abandonado";
    private const string Cart = "carroca-roubada";
    private const string Fence = "cerca-caida";

    /// <summary>Borda deixada de fora na conta do campo aberto.</summary>
    private const int Border = 6;

    /// <summary>GIDs do tabuleiro dos dois carimbos de ponte de madeira (camada <c>chao</c>).</summary>
    private static readonly uint[] DeckGids = [590, 622, 654, 657, 658, 659];

    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

    private static readonly Lazy<(GeneratedZone Zone, ZoneGenInputs Inputs)> Generated = new(() =>
    {
        var repo = RepositoryRoot();
        var inputs = ZoneGenCli.Load(repo, ConfigPath(), Path.Combine(repo, "tools", "carimbos"));
        return (TerrainGenerator.Generate(inputs), inputs);
    });

    private static ZoneMap Load() => VilaDeTharnZoneTests.LoadCombined(Pastos);

    private static string ConfigPath() => Path.Combine(RepositoryRoot(), "data", "geracao", "zonas", Pastos + ".json");

    private static JsonDocument Config() => JsonDocument.Parse(File.ReadAllText(ConfigPath()));

    private static JsonDocument PastosJson() => JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir, "zones", Pastos + ".tmj")));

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

    private static string? Property(JsonElement obj, string name) =>
        obj.GetProperty("properties").EnumerateArray()
            .Where(p => p.GetProperty("name").GetString() == name)
            .Select(p => p.GetProperty("value").ToString())
            .SingleOrDefault();

    /// <summary>Retângulos colados de um carimbo, lidos da zona gerada.</summary>
    private static (int X, int Y, int Width, int Height)[] StampRects(string name) =>
        Generated.Value.Zone.StampAreas
            .Where(s => s.Name == name)
            .Select(s => (s.X, s.Y, s.Width, s.Height))
            .ToArray();

    private static (int X, int Y, int Width, int Height) MillRect() => Assert.Single(StampRects(Mill));

    private static (int X, int Y, int Width, int Height) CartRect() => Assert.Single(StampRects(Cart));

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

    /// <summary>Células com tile do tabuleiro de ponte de madeira na camada <c>chao</c>.</summary>
    private static bool[,] DeckCells()
    {
        var zone = Generated.Value.Zone;
        var result = new bool[zone.Width, zone.Height];
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                result[x, y] = DeckGids.Contains(zone.Ground[(y * zone.Width) + x]);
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

    /// <summary>Se há ligação em vizinhança de 4 só pelas células permitidas, de uma origem a um destino.</summary>
    private static bool Connected(bool[,] allowed, Func<int, int, bool> isStart, Func<int, int, bool> isGoal)
    {
        var width = allowed.GetLength(0);
        var height = allowed.GetLength(1);
        var seen = new bool[width, height];
        var queue = new Queue<(int X, int Y)>();
        foreach (var (x, y) in Cells(allowed).Where(c => isStart(c.X, c.Y)))
        {
            seen[x, y] = true;
            queue.Enqueue((x, y));
        }

        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            if (isGoal(x, y))
            {
                return true;
            }

            foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
            {
                if (nx < 0 || ny < 0 || nx >= width || ny >= height || seen[nx, ny] || !allowed[nx, ny])
                {
                    continue;
                }

                seen[nx, ny] = true;
                queue.Enqueue((nx, ny));
            }
        }

        return false;
    }

    /// <summary>As duas chegadas nos Pastos: vinda da Vila e do Vau, lidas das saídas delas.</summary>
    private static (int X, int Y)[] Arrivals() =>
        new[] { Vila, Vau }
            .Select(z => Assert.Single(VilaDeTharnZoneTests.LoadCombined(z).Exits, e => e.DestinationZone == Pastos))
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

    /// <summary>Área de vagar de um ponto de monstro (raio mais o extra do servidor).</summary>
    private static (int X, int Y, int Width, int Height) WanderRect(ZonePoint point)
    {
        var reach = point.Radius + new Valdren.Server.World.MonsterAiOptions().WanderExtraRadiusTiles;
        return (point.X - reach, point.Y - reach, (2 * reach) + 1, (2 * reach) + 1);
    }

    [Fact]
    public void Pastos_Has96x96Tiles_IsNotSafe_AndComesFromGeneratorV2_WithTheFarmTileset()
    {
        var map = Load();
        Assert.Equal((96, 96), (map.Grid.Width, map.Grid.Height));
        Assert.False(map.IsSafe);
        Assert.Null(map.AmbientLight);

        using var document = PastosJson();
        using var config = Config();
        var root = document.RootElement;
        Assert.Equal("v2", Property(root, "gerador"));
        Assert.Equal("True", Property(root, "provisorio"));
        Assert.Equal(config.RootElement.GetProperty("semente").GetInt32().ToString(CultureInfo.InvariantCulture), Property(root, "semente"));
        Assert.Null(Property(root, "segura"));
        Assert.Null(Property(root, "luz_ambiente"));
        Assert.Null(Property(root, "ajustada_a_mao"));

        var farm = Assert.Single(
            root.GetProperty("tilesets").EnumerateArray(),
            t => t.GetProperty("source").GetString() == "../tilesets/lpc-fazenda.tsj");
        Assert.Equal(5153, farm.GetProperty("firstgid").GetInt32());
    }

    [Fact]
    public void Config_IsProvisional_NotSafe_WithABrook_CitesTheStampsAndTheWoodenBridges()
    {
        using var config = Config();
        var root = config.RootElement;
        Assert.True(root.GetProperty("provisorio").GetBoolean());
        Assert.False(root.TryGetProperty("segura", out _));
        Assert.False(root.TryGetProperty("luzAmbiente", out _));

        var river = Assert.Single(root.GetProperty("rios").EnumerateArray());
        Assert.Equal("riacho", river.GetProperty("tipo").GetString());

        var stamps = root.GetProperty("carimbos").EnumerateArray().Select(c => c.GetProperty("arquivo").GetString()).ToArray();
        Assert.Single(stamps, s => s == Mill);
        Assert.Single(stamps, s => s == Cart);
        Assert.True(stamps.Count(s => s == Fence) >= 3, "Menos de 3 cópias da cerca caída.");

        var bridges = root.GetProperty("pontes").EnumerateArray().Select(p => p.GetProperty("arquivo").GetString()).ToArray();
        Assert.Contains("ponte-madeira-vertical", bridges);
        Assert.Contains("ponte-madeira-horizontal", bridges);
    }

    [Fact]
    public void Generation_HasNoWaterCrossingWarning()
    {
        Assert.Empty(Generated.Value.Zone.Warnings);
    }

    /// <summary>
    /// A estrada das carroças: terra de caminho e tabuleiro de ponte ligam a
    /// frente da saída do sul (Vila) à da saída do norte (Vau), e sem o
    /// tabuleiro a ligação some (o riacho é atravessado pela ponte, não por vau).
    /// </summary>
    [Fact]
    public void CartRoad_LinksBothExits_CrossingTheBrookOverTheBridge()
    {
        var map = Load();
        var road = RoadCells();
        var deck = DeckCells();
        Assert.NotEmpty(Cells(deck));

        var south = Assert.Single(map.Exits, e => e.DestinationZone == Vila);
        var north = Assert.Single(map.Exits, e => e.DestinationZone == Vau);
        bool NearSouth(int x, int y) => ChebyshevToExit(x, y, south) <= 3;
        bool NearNorth(int x, int y) => ChebyshevToExit(x, y, north) <= 3;

        var withDeck = new bool[map.Grid.Width, map.Grid.Height];
        foreach (var (x, y) in Cells(road).Concat(Cells(deck)))
        {
            withDeck[x, y] = true;
        }

        Assert.True(Connected(withDeck, NearSouth, NearNorth), "Sem estrada contínua da saída do sul à do norte.");
        Assert.False(Connected(road, NearSouth, NearNorth), "A estrada liga as saídas sem passar pela ponte.");
    }

    [Fact]
    public void Brook_HasWater_DoesNotCrossTheZoneEdgeToEdge_AndHasAWoodenBridge()
    {
        var zone = Generated.Value.Zone;
        Assert.Contains(Cells(Mask(zone.Water)), _ => true);

        bool Any(Func<int, (int X, int Y)> cell, int count) =>
            Enumerable.Range(0, count).Select(cell).Any(c => zone.Water[c.X, c.Y]);
        var west = Any(y => (0, y), zone.Height);
        var east = Any(y => (zone.Width - 1, y), zone.Height);
        var northEdge = Any(x => (x, 0), zone.Width);
        var southEdge = Any(x => (x, zone.Height - 1), zone.Width);
        Assert.False(west && east, "O riacho atravessa a zona de oeste a leste.");
        Assert.False(northEdge && southEdge, "O riacho atravessa a zona de norte a sul.");

        Assert.Contains(zone.StampAreas, s => s.Name is "ponte-madeira-vertical" or "ponte-madeira-horizontal");
        Assert.NotEmpty(Cells(DeckCells()));
    }

    private static bool[,] Mask(Mask mask)
    {
        var result = new bool[mask.Width, mask.Height];
        for (var y = 0; y < mask.Height; y++)
        {
            for (var x = 0; x < mask.Width; x++)
            {
                result[x, y] = mask[x, y];
            }
        }

        return result;
    }

    /// <summary>
    /// O moinho fica inteiro na faixa do meio, à vista da estrada, numa
    /// clareira: no anel de 3 tiles em volta dele só bloqueia o que vem de
    /// outro carimbo.
    /// </summary>
    [Fact]
    public void Mill_IsInTheMiddleBand_InSightOfTheRoad_InAClearing()
    {
        var map = Load();
        var mill = MillRect();
        Assert.True(mill.Y >= 24 && mill.Y + mill.Height - 1 <= 71, $"Moinho nas fileiras {mill.Y} a {mill.Y + mill.Height - 1}, fora da faixa do meio.");

        var road = RoadCells();
        var nearest = Cells(road).Min(c => ChebyshevToRect(c.X, c.Y, mill));
        Assert.True(nearest <= 14, $"Moinho a {nearest} tiles da estrada.");

        for (var y = mill.Y - 3; y < mill.Y + mill.Height + 3; y++)
        {
            for (var x = mill.X - 3; x < mill.X + mill.Width + 3; x++)
            {
                if (InRect(mill, x, y) || !map.Grid.IsBlocked(x, y))
                {
                    continue;
                }

                Assert.True(InAnyStamp(x, y), $"Tile ({x}, {y}) bloqueado na clareira do moinho.");
            }
        }
    }

    /// <summary>
    /// A carroça roubada fica à beira da estrada, com o local dela logo ao lado
    /// (fora da reserva, na coluna livre que o <c>QuestWalkthrough.WalkIntoLocal</c>
    /// percorre) e as quatro pedras trabalhadas nos cantos livres do carimbo.
    /// </summary>
    [Fact]
    public void Cart_IsBesideTheRoad_WithItsLocalAndTheFourWorkedStones()
    {
        var map = Load();
        var cart = CartRect();
        var road = RoadCells();
        var nearest = Cells(road).Min(c => ChebyshevToRect(c.X, c.Y, cart));
        Assert.True(nearest <= 2, $"Carroça a {nearest} tiles da terra do caminho.");

        var local = Assert.Single(map.Points, p => p.Type == ZonePointType.Local && p.Id == Cart);
        Assert.Equal(3, local.Radius);
        Assert.False(InRect(cart, local.X, local.Y, margin: 1), "O local da carroça dentro da reserva do carimbo.");
        Assert.InRange(ChebyshevToRect(local.X, local.Y, cart), 1, 4);
        for (var y = local.Y; y <= local.Y + local.Radius + 1; y++)
        {
            Assert.False(map.Grid.IsBlocked(local.X, y), $"Tile ({local.X}, {y}) da coluna do local da carroça bloqueado.");
        }

        var stones = map.Points.Where(p => p.Id == "pedra-trabalhada").ToArray();
        Assert.Equal(4, stones.Length);
        Assert.All(stones, s =>
        {
            Assert.Equal((ZonePointType.Gather, 30), (s.Type, s.RespawnSeconds));
            Assert.True(ChebyshevToRect(s.X, s.Y, cart) <= 3, $"Pedra em ({s.X}, {s.Y}) longe da carroça.");
            Assert.False(map.Grid.IsBlocked(s.X, s.Y), $"Pedra em ({s.X}, {s.Y}) bloqueada.");
            Assert.Contains(
                new[] { (1, 0), (-1, 0), (0, 1), (0, -1) },
                d => !map.Grid.IsBlocked(s.X + d.Item1, s.Y + d.Item2));
        });
    }

    /// <summary>
    /// As quatro ervas-de-cicatriz ficam em volta do moinho, uma em cada
    /// quadrante, fora dele e a até 6 tiles; o local do moinho fica fora da
    /// reserva, a até 4 tiles, com a coluna do <c>WalkIntoLocal</c> livre.
    /// </summary>
    [Fact]
    public void Herbs_SurroundTheMill_AndTheMillLocalIsNextToIt()
    {
        var map = Load();
        var mill = MillRect();
        var herbs = map.Points.Where(p => p.Id == "erva-de-cicatriz").ToArray();
        Assert.Equal(4, herbs.Length);
        Assert.All(herbs, h =>
        {
            Assert.Equal((ZonePointType.Gather, 45), (h.Type, h.RespawnSeconds));
            Assert.False(InRect(mill, h.X, h.Y), $"Erva em ({h.X}, {h.Y}) dentro do moinho.");
            Assert.True(ChebyshevToRect(h.X, h.Y, mill) <= 6, $"Erva em ({h.X}, {h.Y}) longe do moinho.");
            Assert.False(map.Grid.IsBlocked(h.X, h.Y), $"Erva em ({h.X}, {h.Y}) bloqueada.");
        });

        var centerX2 = (2 * mill.X) + mill.Width;
        var centerY2 = (2 * mill.Y) + mill.Height;
        Assert.Equal(4, herbs.Select(h => (2 * h.X < centerX2, 2 * h.Y < centerY2)).Distinct().Count());

        var local = Assert.Single(map.Points, p => p.Type == ZonePointType.Local && p.Id == Mill);
        Assert.Equal(3, local.Radius);
        Assert.False(InRect(mill, local.X, local.Y, margin: 1), "O local do moinho dentro da reserva do carimbo.");
        Assert.InRange(ChebyshevToRect(local.X, local.Y, mill), 1, 4);
        Assert.False(map.Grid.IsBlocked(local.X, local.Y));
        for (var y = local.Y; y <= local.Y + local.Radius + 1; y++)
        {
            Assert.False(map.Grid.IsBlocked(local.X, y), $"Tile ({local.X}, {y}) da coluna do local do moinho bloqueado.");
        }
    }

    /// <summary>
    /// Pelo menos 3 cercas caídas coladas (os tiles do carimbo estão na zona),
    /// uma perto do moinho, nenhuma encostada na estrada nem na área de vagar
    /// de um ponto de monstro.
    /// </summary>
    [Fact]
    public void Fences_ArePasted_OneNearTheMill_AwayFromTheRoadAndTheMonsters()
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
        var wanders = map.Points.Where(p => p.Type == ZonePointType.Monster).Select(WanderRect).ToArray();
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
                    Assert.DoesNotContain(wanders, w => InRect(w, x, y));
                }
            }
        }

        Assert.Contains(fences, f => ChebyshevBetween(f, MillRect()) <= 4);
    }

    /// <summary>
    /// Campo aberto: fora da borda e dos carimbos, no máximo 12% das células
    /// bloqueiam; há pelo menos 3 bosquetes, longe da estrada, e arbustos.
    /// </summary>
    [Fact]
    public void Field_IsOpen_WithGrovesAwayFromTheRoad_AndBushes()
    {
        var map = Load();
        var (zone, _) = Generated.Value;

        var cells = 0;
        var blocked = 0;
        for (var y = Border; y < map.Grid.Height - Border; y++)
        {
            for (var x = Border; x < map.Grid.Width - Border; x++)
            {
                if (InAnyStamp(x, y))
                {
                    continue;
                }

                cells++;
                if (map.Grid.IsBlocked(x, y))
                {
                    blocked++;
                }
            }
        }

        var fraction = (double)blocked / cells;
        output.WriteLine($"Fração bloqueada no campo: {fraction:P1}");
        Assert.True(fraction <= 0.12, $"Fração bloqueada no campo de {fraction:P1}.");

        using var config = Config();
        var groves = config.RootElement.GetProperty("florestas").EnumerateArray()
            .Select(f => (C: f.GetProperty("centro"), R: f.GetProperty("raios")))
            .Select(f => (Cx: f.C[0].GetInt32(), Cy: f.C[1].GetInt32(), Rx: f.R[0].GetInt32(), Ry: f.R[1].GetInt32()))
            .ToArray();
        Assert.True(groves.Length >= 3, $"Só {groves.Length} bosquete(s).");

        var road = RoadCells();
        foreach (var (cx, cy, rx, ry) in groves)
        {
            for (var y = cy - ry; y <= cy + ry; y++)
            {
                for (var x = cx - rx; x <= cx + rx; x++)
                {
                    var dx = (double)(x - cx) / rx;
                    var dy = (double)(y - cy) / ry;
                    if ((dx * dx) + (dy * dy) > 1.0)
                    {
                        continue;
                    }

                    Assert.True(DistanceTo(road, x, y) >= 3, $"Tile ({x}, {y}) do bosquete em ({cx}, {cy}) encosta na estrada.");
                }
            }
        }

        Assert.Contains(zone.PlacedObjects, o => o.Name == "arbusto_grande_2");
    }

    /// <summary>
    /// Grama variada e lavouras: o <c>chao_2</c> tem grama florida e manchas
    /// de terra fora do caminho, cobrindo pelo menos 5% das células fora do
    /// caminho e dos carimbos.
    /// </summary>
    [Fact]
    public void Ground_HasFloweredGrassAndDirtPatchesLikeAbandonedFields()
    {
        var (zone, _) = Generated.Value;
        var terra = BlockTiles("terra");
        var flowers = BlockTiles("grama_florida");

        var cells = 0;
        var dirt = 0;
        var flowered = 0;
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                if (zone.PathMask[x, y] || InAnyStamp(x, y))
                {
                    continue;
                }

                cells++;
                if (Ground2Is(terra, x, y))
                {
                    dirt++;
                }

                if (Ground2Is(flowers, x, y))
                {
                    flowered++;
                }
            }
        }

        var fraction = (double)dirt / cells;
        output.WriteLine($"Manchas de terra: {fraction:P1}; grama florida: {flowered} células");
        Assert.True(flowered > 0, "Sem grama florida no chao_2.");
        Assert.True(fraction >= 0.05, $"Manchas de terra cobrem só {fraction:P1} das células fora do caminho e dos carimbos.");
    }

    [Fact]
    public void KeepsTheTwoExits_WithTheirNamesSizesAndDestinations_NoneReserved()
    {
        using var document = PastosJson();
        var exits = document.RootElement.GetProperty("layers").EnumerateArray()
            .Single(l => l.GetProperty("name").GetString() == TmjZoneReader.ExitsLayer)
            .GetProperty("objects").EnumerateArray()
            .Select(o => (o.GetProperty("name").GetString(), Property(o, "destino_zona")))
            .ToArray();
        Assert.Equal(new (string?, string?)[] { ("saida_sul", Vila), ("saida_norte", Vau) }, exits);

        var reserved = TharnDraftZonesTests.ReservedByDestination(Pastos);
        Assert.Equal(new[] { (Vila, false), (Vau, false) }, reserved.Select(p => (p.Key, p.Value)).ToArray());
        Assert.True(File.Exists(Path.Combine(DataDir, "zones", Vau + ".tmj")));

        var map = Load();
        Assert.Equal(
            new[] { (Vila, 4, 1, 47, 3), (Vau, 4, 1, 63, 91) },
            map.Exits.Select(e => (e.DestinationZone, e.Width, e.Height, e.DestinationX, e.DestinationY)).ToArray());

        var south = map.Exits[0];
        var north = map.Exits[1];
        Assert.Equal(map.Grid.Height, south.Y + south.Height);
        Assert.Equal(0, north.Y);
    }

    [Fact]
    public void KeepsTheTwentyTwoPoints_WithTheSameNamesIdsQuantitiesRadiiLevelsAndRespawns()
    {
        using var document = PastosJson();
        var names = document.RootElement.GetProperty("layers").EnumerateArray()
            .Single(l => l.GetProperty("name").GetString() == TmjZoneReader.PointsLayer)
            .GetProperty("objects").EnumerateArray()
            .Select(o => o.GetProperty("name").GetString())
            .ToArray();
        Assert.Equal(
            new[]
            {
                "coelhos_leste", "coelhos_oeste", "coelhos_cerca", "coelhos_noroeste",
                "javalis_oeste", "javalis_trilha", "javalis_moinho", "javalis_leste",
                "saqueadores_oeste", "saqueadores_cerca", "saqueadores_vau", "saqueadores_moinho",
                "erva_moinho_1", "erva_moinho_2", "erva_moinho_3", "erva_moinho_4",
                "local_moinho", "local_carroca",
                "pedra_carroca_1", "pedra_carroca_2", "pedra_carroca_3", "pedra_carroca_4",
            },
            names);

        var map = Load();
        Assert.Equal(
            new (ZonePointType, string?, int, int, int?, int?)[]
            {
                (ZonePointType.Monster, "coelho-de-chifre", 3, 3, 1, null),
                (ZonePointType.Monster, "coelho-de-chifre", 3, 3, 1, null),
                (ZonePointType.Monster, "coelho-de-chifre", 3, 3, 2, null),
                (ZonePointType.Monster, "coelho-de-chifre", 2, 3, 2, null),
                (ZonePointType.Monster, "javali-do-campo", 2, 3, 2, null),
                (ZonePointType.Monster, "javali-do-campo", 2, 3, 2, null),
                (ZonePointType.Monster, "javali-do-campo", 2, 3, 3, null),
                (ZonePointType.Monster, "javali-do-campo", 2, 3, 3, null),
                (ZonePointType.Monster, "saqueador", 2, 2, 2, null),
                (ZonePointType.Monster, "saqueador", 3, 2, 2, null),
                (ZonePointType.Monster, "saqueador", 2, 2, 3, null),
                (ZonePointType.Monster, "saqueador", 3, 2, 3, null),
                (ZonePointType.Gather, "erva-de-cicatriz", 1, 0, null, 45),
                (ZonePointType.Gather, "erva-de-cicatriz", 1, 0, null, 45),
                (ZonePointType.Gather, "erva-de-cicatriz", 1, 0, null, 45),
                (ZonePointType.Gather, "erva-de-cicatriz", 1, 0, null, 45),
                (ZonePointType.Local, Mill, 1, 3, null, null),
                (ZonePointType.Local, Cart, 1, 3, null, null),
                (ZonePointType.Gather, "pedra-trabalhada", 1, 0, null, 30),
                (ZonePointType.Gather, "pedra-trabalhada", 1, 0, null, 30),
                (ZonePointType.Gather, "pedra-trabalhada", 1, 0, null, 30),
                (ZonePointType.Gather, "pedra-trabalhada", 1, 0, null, 30),
            },
            map.Points.Select(p => (p.Type, (string?)p.Id, p.Quantity, p.Radius, p.Level, p.RespawnSeconds == 0 ? (int?)null : p.RespawnSeconds)).ToArray());

        Assert.DoesNotContain(map.Points, p => p.Type is ZonePointType.Entry or ZonePointType.Respawn or ZonePointType.Npc);
        var monsters = map.Points.Where(p => p.Type == ZonePointType.Monster).ToArray();
        Assert.Equal(12, monsters.Length);
        Assert.Equal(29, monsters.Sum(p => p.Quantity));
    }

    /// <summary>
    /// Coelhos no sul, perto da Vila; javalis no meio; saqueadores no norte, em
    /// grupos de 2 ou 3; níveis de 1 a 3, dentro da faixa de cada monstro.
    /// </summary>
    [Fact]
    public void MonsterPoints_FollowTheRegionLayout_AndMatchData()
    {
        Assert.All(Load().Points.Where(p => p.Type == ZonePointType.Monster), p =>
        {
            Assert.True(TestGameData.Real.TryGetMonster(p.Id, out var monster), $"Id '{p.Id}' fora de data/monsters.json.");
            Assert.NotNull(p.Level);
            Assert.InRange(p.Level!.Value, 1, 3);
            Assert.InRange(p.Level!.Value, monster.MinLevel, monster.MaxLevel);
            switch (p.Id)
            {
                case "coelho-de-chifre":
                    Assert.True(p.Y >= 60, $"Coelhos em ({p.X}, {p.Y}) fora do sul dos Pastos.");
                    break;
                case "javali-do-campo":
                    Assert.True(p.Y is >= 36 and <= 58, $"Javalis em ({p.X}, {p.Y}) fora do meio dos Pastos.");
                    break;
                case "saqueador":
                    Assert.True(p.Y <= 44, $"Saqueadores em ({p.X}, {p.Y}) fora do norte dos Pastos.");
                    Assert.InRange(p.Quantity, 2, 3);
                    break;
                default:
                    Assert.Fail($"Monstro '{p.Id}' fora dos monstros dos Pastos.");
                    break;
            }
        });
    }

    [Fact]
    public void Points_AreFreeOutsideExits_DoNotOverlap_AndAreReachableFromBothArrivals()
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
    /// A área de vagar de cada ponto de monstro é livre, fica dentro da grade,
    /// fora das saídas e fora da área de interesse das duas chegadas.
    /// </summary>
    [Fact]
    public void MonsterPoints_WanderAreaIsFree_InsideTheGrid_OutsideExitsAndTheArrivalsInterest()
    {
        var map = Load();
        var sectors = new Valdren.Server.World.SectorGrid(map.Grid.Width, map.Grid.Height, Valdren.Server.World.ZoneOptions.DefaultSectorSize);
        var arrivals = Arrivals();

        foreach (var point in map.Points.Where(p => p.Type == ZonePointType.Monster))
        {
            var wander = WanderRect(point);
            for (var y = wander.Y; y < wander.Y + wander.Height; y++)
            {
                for (var x = wander.X; x < wander.X + wander.Width; x++)
                {
                    Assert.InRange(x, 0, map.Grid.Width - 1);
                    Assert.InRange(y, 0, map.Grid.Height - 1);
                    Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do vagar de '{point.Id}' em ({point.X}, {point.Y}) bloqueado.");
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
    /// As chegadas da Vila e do Vau são tiles livres, a pelo menos 2 tiles de
    /// toda saída e na frente da saída de volta, e delas se chega às duas saídas.
    /// O Vau continua chegando em (79, 4).
    /// </summary>
    [Fact]
    public void Arrivals_AreFreeTilesInFrontOfTheWayBack_ReachingBothExits()
    {
        var map = Load();
        var backs = new[] { Vila, Vau };
        var arrivals = Arrivals();
        Assert.Equal((79, 4), arrivals[1]);

        for (var i = 0; i < arrivals.Length; i++)
        {
            var (x, y) = arrivals[i];
            Assert.False(map.Grid.IsBlocked(x, y), $"Chegada ({x}, {y}) bloqueada.");
            Assert.All(map.Exits, e => Assert.True(ChebyshevToExit(x, y, e) >= 2, $"Chegada ({x}, {y}) perto da saída para '{e.DestinationZone}'."));

            var back = Assert.Single(map.Exits, e => e.DestinationZone == backs[i]);
            Assert.InRange(x, back.X, back.X + back.Width - 1);
            Assert.InRange(ChebyshevToExit(x, y, back), 2, 4);

            var reachable = Reachable(map.Grid, x, y);
            foreach (var exit in map.Exits)
            {
                Assert.True(TouchesExit(reachable, exit), $"Da chegada ({x}, {y}) não se chega à saída para '{exit.DestinationZone}'.");
            }
        }
    }
}
