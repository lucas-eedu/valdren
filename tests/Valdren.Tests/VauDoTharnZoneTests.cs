using Valdren.Shared.Data;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Confere o rascunho provisório do Vau do Tharn (gerado por
/// <c>tools/gerar-zonas-rascunho.cs</c>, valores de
/// <c>docs/design/2026-12-02-valores-provisorios-vau-do-tharn.md</c>): rio,
/// travessias, acampamento, saídas e pontos de monstro.
/// </summary>
public class VauDoTharnZoneTests
{
    private const string Vau = "vau-do-tharn";
    private const string Pastos = "pastos-do-moinho";
    private const int ZoneSize = 160;

    private static readonly string ZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

    /// <summary>Chegada no Vau vinda dos Pastos e as das Colinas e das Granjas (tabela de passagens).</summary>
    private static readonly (int X, int Y)[] Arrivals = [(80, 155), (120, 4), (40, 4)];

    private static ZoneMap Load(string name) => TmjZoneReader.ReadFile(Path.Combine(ZonesDir, name + ".tmj"));

    private static bool InVau(int x, int y) => x is >= 32 and <= 47 && y is >= 70 and <= 89;

    private static bool InBridgeDeck(int x, int y) =>
        x is >= 78 and <= 81 && (y is >= 70 and <= 77 || y is >= 82 and <= 89);

    private static bool InLog(int x, int y) => x is >= 119 and <= 120 && y is >= 70 and <= 89;

    private static bool InPalisadeOpening(int x, int y) =>
        (y == 56 && x is >= 78 and <= 81) || (x == 64 && y is >= 40 and <= 43);

    [Fact]
    public void River_CrossesTheWholeZone_ExceptAtTheThreeCrossings()
    {
        var map = Load(Vau);

        for (var x = 0; x < ZoneSize; x++)
        {
            for (var y = 70; y <= 89; y++)
            {
                var crossing = InVau(x, y) || InBridgeDeck(x, y) || InLog(x, y);
                Assert.True(
                    map.Grid.IsBlocked(x, y) == !crossing,
                    $"Tile ({x}, {y}) do rio: bloqueado = {map.Grid.IsBlocked(x, y)}.");
            }
        }
    }

    [Fact]
    public void Ford_UsesShallowWaterTile()
    {
        var map = Load(Vau);
        var mapPath = $"data/zones/{Vau}.tmj";
        var tilesetPath = ZoneAssets.ResolveRelativePath(mapPath, Assert.Single(map.Tilesets).Source);
        var tileset = TsjTilesetReader.ReadFile(Path.Combine(AppContext.BaseDirectory, tilesetPath));
        Assert.Equal(7, tileset.TileCount);

        for (var y = 70; y <= 89; y++)
        {
            for (var x = 32; x <= 47; x++)
            {
                Assert.Equal(6u, map.Ground.GetGid(x, y));
            }
        }
    }

    [Fact]
    public void BrokenBridge_GapIsBlocked()
    {
        var map = Load(Vau);

        for (var y = 78; y <= 81; y++)
        {
            for (var x = 78; x <= 81; x++)
            {
                Assert.True(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do vão da ponte está livre.");
            }
        }
    }

    [Fact]
    public void NorthExits_AreReachableWithOnlyOneCrossing_AndNotWithoutBoth()
    {
        var map = Load(Vau);
        var north = map.Exits.Where(e => e.Y == 0).ToArray();
        Assert.Equal(2, north.Length);

        var withoutFord = Reachable(map.Grid, 80, 155, InVau);
        var withoutLog = Reachable(map.Grid, 80, 155, InLog);
        var withoutBoth = Reachable(map.Grid, 80, 155, (x, y) => InVau(x, y) || InLog(x, y));

        foreach (var exit in north)
        {
            Assert.True(TouchesExit(withoutFord, exit), $"Sem o vau, a saída para '{exit.DestinationZone}' fica fora de alcance.");
            Assert.True(TouchesExit(withoutLog, exit), $"Sem o tronco, a saída para '{exit.DestinationZone}' fica fora de alcance.");
            Assert.False(TouchesExit(withoutBoth, exit), $"Sem o vau e o tronco, a saída para '{exit.DestinationZone}' ainda é alcançável.");
        }
    }

    [Fact]
    public void HasTheThreeExitsOfThePassageTable()
    {
        var map = Load(Vau);
        var reserved = TharnDraftZonesTests.ReservedByDestination(Vau);

        Assert.Equal(
            new[]
            {
                (76, 158, 8, 2, Pastos, 79, 4, false),
                (36, 0, 8, 2, "colinas-do-vigia", 120, 155, false),
                (116, 0, 8, 2, "granjas-queimadas", 40, 155, false),
            },
            map.Exits.Select(e => (e.X, e.Y, e.Width, e.Height, e.DestinationZone, e.DestinationX, e.DestinationY, reserved[e.DestinationZone])).ToArray());

        foreach (var exit in map.Exits)
        {
            Assert.True(exit.Y == 0 || exit.Y + exit.Height == ZoneSize, $"Saída para '{exit.DestinationZone}' fora da borda.");
            for (var y = exit.Y; y < exit.Y + exit.Height; y++)
            {
                for (var x = exit.X; x < exit.X + exit.Width; x++)
                {
                    Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) da saída para '{exit.DestinationZone}' bloqueado.");
                }
            }
        }
    }

    [Fact]
    public void ArrivalFromPastos_IsFreeOutsideAndAwayFromExits()
    {
        var vau = Load(Vau);
        var toVau = Assert.Single(Load(Pastos).Exits, e => e.DestinationZone == Vau);
        Assert.Equal((80, 155), (toVau.DestinationX, toVau.DestinationY));
        Assert.False(TharnDraftZonesTests.ReservedByDestination(Pastos)[Vau]);

        Assert.False(vau.Grid.IsBlocked(80, 155));
        Assert.All(vau.Exits, e => Assert.True(ChebyshevToRect(80, 155, e) >= 2, $"Chegada perto da saída para '{e.DestinationZone}'."));

        var pastos = Load(Pastos);
        Assert.False(pastos.Grid.IsBlocked(79, 4));
        Assert.All(pastos.Exits, e => Assert.True(ChebyshevToRect(79, 4, e) >= 2, $"Chegada nos Pastos perto da saída para '{e.DestinationZone}'."));
    }

    [Fact]
    public void Camp_PalisadeHasExactlyTwoOpenings_AndEnclosesBrask()
    {
        var map = Load(Vau);

        var border = new List<(int X, int Y)>();
        for (var i = 64; i <= 96; i++)
        {
            border.Add((i, 28));
            border.Add((i, 56));
        }

        for (var i = 29; i <= 55; i++)
        {
            border.Add((64, i));
            border.Add((96, i));
        }

        foreach (var (x, y) in border)
        {
            Assert.True(
                map.Grid.IsBlocked(x, y) == !InPalisadeOpening(x, y),
                $"Tile ({x}, {y}) da paliçada: bloqueado = {map.Grid.IsBlocked(x, y)}.");
            if (!InPalisadeOpening(x, y))
            {
                Assert.Equal(5u, map.Decoration.GetGid(x, y));
            }
        }

        var brask = Assert.Single(map.Points, p => p.Id == "brask-o-meio-nome");
        var closed = Reachable(map.Grid, brask.X, brask.Y, InPalisadeOpening);
        Assert.False(closed[155, 80], "Com os portões fechados, o Brask ainda alcança a chegada.");

        var open = Reachable(map.Grid, brask.X, brask.Y, (_, _) => false);
        Assert.True(open[155, 80], "Com os portões abertos, o Brask não alcança a chegada.");
    }

    [Fact]
    public void HasTheFourteenMonsterPoints()
    {
        var points = Load(Vau).Points.Where(p => p.Type == ZonePointType.Monster).ToArray();

        Assert.Equal(
            new[]
            {
                new ZonePoint(40, 100, ZonePointType.Monster, "javali-do-campo", 2, 3, 3),
                new ZonePoint(90, 100, ZonePointType.Monster, "javali-do-campo", 2, 3, 3),
                new ZonePoint(55, 62, ZonePointType.Monster, "javali-do-campo", 2, 3, 4),
                new ZonePoint(100, 63, ZonePointType.Monster, "javali-do-campo", 2, 3, 4),
                new ZonePoint(80, 64, ZonePointType.Monster, "saqueador", 3, 2, 4),
                new ZonePoint(70, 64, ZonePointType.Monster, "saqueador-arqueiro", 1, 1, 4),
                new ZonePoint(52, 40, ZonePointType.Monster, "saqueador", 2, 2, 4),
                new ZonePoint(110, 40, ZonePointType.Monster, "saqueador", 3, 2, 5),
                new ZonePoint(74, 18, ZonePointType.Monster, "saqueador", 2, 2, 5),
                new ZonePoint(88, 20, ZonePointType.Monster, "saqueador-arqueiro", 2, 2, 5),
                new ZonePoint(70, 34, ZonePointType.Monster, "saqueador-arqueiro", 2, 2, 5),
                new ZonePoint(90, 34, ZonePointType.Monster, "saqueador-arqueiro", 2, 2, 5),
                new ZonePoint(80, 50, ZonePointType.Monster, "saqueador", 3, 2, 5),
                new ZonePoint(80, 42, ZonePointType.Monster, "brask-o-meio-nome", 1, 0, 5),
            },
            points);
    }

    /// <summary>
    /// Pontos das missões da região (tarefa 8.5, valores de
    /// <c>docs/design/2026-12-02-valores-provisorios-missoes-secundarias.md</c>):
    /// o local da ponte no tabuleiro sul e os juncos no vau raso; e o do ato 2
    /// (tarefa 8.4b, valores de
    /// <c>docs/design/2026-12-02-valores-provisorios-missoes-ato-2.md</c>): o
    /// local do acampamento, no canto sudoeste da paliçada, por fora dela. Todos
    /// em tiles livres, fora de saída e alcançáveis da chegada dos Pastos.
    /// </summary>
    [Fact]
    public void HasTheQuestPointsOfTheBridgeAndTheFord()
    {
        var map = Load(Vau);
        var points = map.Points.Where(p => p.Type is ZonePointType.Local or ZonePointType.Gather).ToArray();

        Assert.Equal(
            new[]
            {
                new ZonePoint(80, 86, ZonePointType.Local, "ponte-do-tharn", Radius: 2),
                new ZonePoint(34, 72, ZonePointType.Gather, "junco-do-vau", RespawnSeconds: 30),
                new ZonePoint(45, 76, ZonePointType.Gather, "junco-do-vau", RespawnSeconds: 30),
                new ZonePoint(34, 84, ZonePointType.Gather, "junco-do-vau", RespawnSeconds: 30),
                new ZonePoint(45, 88, ZonePointType.Gather, "junco-do-vau", RespawnSeconds: 30),
                new ZonePoint(64, 60, ZonePointType.Local, "acampamento-do-vau", Radius: 3),
            },
            points);

        var reachable = Reachable(map.Grid, 80, 155, (_, _) => false);
        Assert.True(InBridgeDeck(points[0].X, points[0].Y), "O local da ponte fora do tabuleiro.");
        Assert.All(
            points.Where(p => p.Type == ZonePointType.Gather),
            p => Assert.True(InVau(p.X, p.Y), $"Junco em ({p.X}, {p.Y}) fora do vau raso."));

        // O acampamento: na margem norte, fora da paliçada (contorno (64, 28) a (96, 56)).
        var camp = points[^1];
        Assert.True(camp.Y < 70, "O local do acampamento fora da margem norte.");
        Assert.False(camp.X is >= 64 and <= 96 && camp.Y is >= 28 and <= 56, "O local do acampamento dentro da paliçada.");
        Assert.All(points, p =>
        {
            Assert.False(map.Grid.IsBlocked(p.X, p.Y), $"Ponto em ({p.X}, {p.Y}) bloqueado.");
            Assert.True(reachable[p.Y, p.X], $"Ponto em ({p.X}, {p.Y}) fora de alcance.");
            Assert.All(map.Exits, e => Assert.True(ChebyshevToRect(p.X, p.Y, e) >= 1, $"Ponto em ({p.X}, {p.Y}) dentro de saída."));
        });
    }

    [Fact]
    public void MonsterPoints_FollowTheRegionLayout()
    {
        var points = Load(Vau).Points.Where(p => p.Type == ZonePointType.Monster).ToArray();

        static bool InCamp(ZonePoint p) => p.X is >= 65 and <= 95 && p.Y is >= 29 and <= 55;

        Assert.All(points, p =>
        {
            Assert.True(TestGameData.Real.TryGetMonster(p.Id, out var monster), $"Id '{p.Id}' fora de data/monsters.json.");
            Assert.NotNull(p.Level);
            Assert.InRange(p.Level!.Value, 3, 5);
            Assert.InRange(p.Level!.Value, monster.MinLevel, monster.MaxLevel);

            switch (p.Id)
            {
                case "javali-do-campo":
                    var toCrossing = Math.Min(
                        ChebyshevToBox(p.X, p.Y, 32, 70, 47, 89),
                        ChebyshevToBox(p.X, p.Y, 78, 70, 81, 89));
                    Assert.True(toCrossing <= 25, $"Javalis em ({p.X}, {p.Y}) longe do vau e da ponte.");
                    break;
                case "saqueador":
                    Assert.InRange(p.Quantity, 2, 3);
                    break;
                case "saqueador-arqueiro":
                    break;
                case "brask-o-meio-nome":
                    Assert.Equal((80, 42, 1, 5), (p.X, p.Y, p.Quantity, p.Level!.Value));
                    Assert.True(InCamp(p));
                    break;
                default:
                    Assert.Fail($"Monstro '{p.Id}' fora dos monstros do Vau.");
                    break;
            }
        });

        Assert.Single(points, p => p.Id == "brask-o-meio-nome");
        foreach (var id in new[] { "saqueador", "saqueador-arqueiro" })
        {
            Assert.Contains(points, p => p.Id == id && InCamp(p));
            Assert.Contains(points, p => p.Id == id && !InCamp(p));
        }
    }

    [Fact]
    public void MonsterPoints_WanderAreaIsFreeOutsideExitsAndOutsideTheArrivalsInterest()
    {
        var map = Load(Vau);
        var wanderExtra = new Valdren.Server.World.MonsterAiOptions().WanderExtraRadiusTiles;
        var sectors = new Valdren.Server.World.SectorGrid(map.Grid.Width, map.Grid.Height, Valdren.Server.World.ZoneOptions.DefaultSectorSize);

        foreach (var point in map.Points.Where(p => p.Type == ZonePointType.Monster))
        {
            var reach = point.Radius + wanderExtra;
            for (var y = point.Y - reach; y <= point.Y + reach; y++)
            {
                for (var x = point.X - reach; x <= point.X + reach; x++)
                {
                    Assert.InRange(x, 0, map.Grid.Width - 1);
                    Assert.InRange(y, 0, map.Grid.Height - 1);
                    Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do ponto de '{point.Id}' está bloqueado.");
                    Assert.DoesNotContain(map.Exits, e => ChebyshevToRect(x, y, e) == 0);
                    foreach (var (ax, ay) in Arrivals)
                    {
                        Assert.False(
                            sectors.IsInRange(ax, ay, x, y),
                            $"Tile ({x}, {y}) do ponto de '{point.Id}' fica na área de interesse da chegada ({ax}, {ay}).");
                    }
                }
            }
        }
    }

    private static int ChebyshevToBox(int x, int y, int x0, int y0, int x1, int y1)
    {
        var dx = Math.Max(Math.Max(x0 - x, 0), x - x1);
        var dy = Math.Max(Math.Max(y0 - y, 0), y - y1);
        return Math.Max(dx, dy);
    }

    private static int ChebyshevToRect(int x, int y, ZoneExit rect) =>
        ChebyshevToBox(x, y, rect.X, rect.Y, rect.X + rect.Width - 1, rect.Y + rect.Height - 1);

    /// <summary>
    /// Tiles alcançáveis a partir de um tile livre, andando em 4 direções; os
    /// tiles em que <paramref name="extraBlocked"/> é verdadeiro contam como bloqueados.
    /// </summary>
    private static bool[,] Reachable(ZoneGrid grid, int startX, int startY, Func<int, int, bool> extraBlocked)
    {
        Assert.False(grid.IsBlocked(startX, startY));

        var seen = new bool[grid.Height, grid.Width];
        var queue = new Queue<(int X, int Y)>();
        seen[startY, startX] = true;
        queue.Enqueue((startX, startY));

        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
            {
                if (nx < 0 || ny < 0 || nx >= grid.Width || ny >= grid.Height || seen[ny, nx]
                    || grid.IsBlocked(nx, ny) || extraBlocked(nx, ny))
                {
                    continue;
                }

                seen[ny, nx] = true;
                queue.Enqueue((nx, ny));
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
}
