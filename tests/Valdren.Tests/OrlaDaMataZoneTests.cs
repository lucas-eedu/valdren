using System.IO.Compression;
using System.Text.Json;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Confere o rascunho provisório da Orla da Mata (gerado por
/// <c>tools/gerar-zonas-rascunho.cs</c>, valores de
/// <c>docs/design/2026-12-02-valores-provisorios-orla-da-mata.md</c>): mata que fecha
/// de sul para norte, trilhas, santuário escondido, saídas e pontos de monstro.
/// </summary>
public class OrlaDaMataZoneTests
{
    private const string Orla = "orla-da-mata";
    private const string Colinas = "colinas-do-vigia";
    private const string Granjas = "granjas-queimadas";
    private const string Bosque = "bosque-de-ysmer";
    private const int ZoneSize = 160;
    private const uint ArvoreGid = 7;
    private const uint ParedeGid = 4;

    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly string ZonesDir = Path.Combine(DataDir, "zones");

    /// <summary>Chegadas na Orla: vinda das Colinas, das Granjas e a futura, do Bosque (tabela de passagens).</summary>
    private static readonly (int X, int Y)[] Arrivals = [(40, 155), (120, 155), (80, 4)];

    /// <summary>Retângulo de tiles, inclusivo.</summary>
    private readonly record struct Box(int X0, int Y0, int X1, int Y1)
    {
        public bool Contains(int x, int y) => x >= X0 && x <= X1 && y >= Y0 && y <= Y1;
    }

    private static readonly Box[] Trails =
    [
        new(38, 58, 41, 159),
        new(118, 58, 121, 159),
        new(38, 118, 121, 121),
        new(38, 58, 121, 61),
        new(78, 0, 81, 61),
    ];

    private static readonly Box WestTrailInForest = new(38, 62, 41, 117);
    private static readonly Box EastTrailInForest = new(118, 62, 121, 117);

    private static readonly Box[] AcolyteClearings =
    [
        new(34, 94, 46, 106),
        new(114, 94, 126, 106),
        new(54, 54, 66, 66),
        new(94, 54, 106, 66),
        new(74, 36, 86, 48),
        new(74, 118, 86, 130),
    ];

    private static readonly Box ShrineClearing = new(54, 70, 106, 110);
    private static readonly Box ShrineWall = new(62, 78, 98, 102);
    private static readonly Box ShrineInterior = new(63, 79, 97, 101);
    private static readonly Box ShrineEntrance = new(79, 78, 81, 78);
    private static readonly Box HiddenCorridor = new(42, 88, 53, 90);
    private static readonly (int X, int Y) ShrineCenter = (80, 90);
    private static readonly (int X, int Y) EntranceTile = (80, 78);

    private static ZoneMap Load(string name) => TmjZoneReader.ReadFile(Path.Combine(ZonesDir, name + ".tmj"));

    private static IEnumerable<(int X, int Y)> OutlineOf(Box box)
    {
        for (var x = box.X0; x <= box.X1; x++)
        {
            yield return (x, box.Y0);
            yield return (x, box.Y1);
        }

        for (var y = box.Y0 + 1; y < box.Y1; y++)
        {
            yield return (box.X0, y);
            yield return (box.X1, y);
        }
    }

    [Fact]
    public void Zone_DrawsOnlyGrassDirtStoneAndTrees()
    {
        var map = Load(Orla);
        var drawn = new HashSet<uint>();

        for (var y = 0; y < ZoneSize; y++)
        {
            for (var x = 0; x < ZoneSize; x++)
            {
                drawn.Add(map.Ground.GetGid(x, y));
                drawn.Add(map.Decoration.GetGid(x, y));
            }
        }

        drawn.Remove(0u);
        Assert.Equal(new uint[] { 1, 2, 4, 7 }, drawn.Order().ToArray());
    }

    [Fact]
    public void Tileset_HasSevenTiles_TheSeventhIsArvore_AndTheOthersKeepNamesAndColors()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir, "tilesets", "provisorio.tsj")));
        var root = document.RootElement;
        Assert.Equal(7, root.GetProperty("tilecount").GetInt32());
        Assert.Equal(224, root.GetProperty("imagewidth").GetInt32());

        var names = root.GetProperty("tiles").EnumerateArray()
            .Select(t => t.GetProperty("properties").EnumerateArray()
                .Single(p => p.GetProperty("name").GetString() == "nome").GetProperty("value").GetString())
            .ToArray();
        Assert.Equal(new[] { "grama", "terra", "agua", "parede", "madeira", "agua-rasa", "arvore" }, names);

        var row = FirstPngRow(File.ReadAllBytes(Path.Combine(DataDir, "tilesets", "provisorio.png")));
        byte[][] colors =
        [
            [0x4A, 0x7A, 0x3A],
            [0x8A, 0x6A, 0x40],
            [0x3A, 0x6E, 0xA8],
            [0x6E, 0x6E, 0x6E],
            [0x7A, 0x4E, 0x2A],
            [0x7A, 0xB4, 0xD8],
            [0x2A, 0x4A, 0x2A],
        ];
        for (var i = 0; i < colors.Length; i++)
        {
            var offset = 1 + (i * 32 + 16) * 3;
            Assert.Equal(colors[i], row[offset..(offset + 3)]);
        }
    }

    [Fact]
    public void Forest_ClosesFromSouthToNorth()
    {
        var gid = CollisionGids(Orla);

        double TreeFraction(int y0, int y1)
        {
            var trees = 0;
            for (var y = y0; y <= y1; y++)
            {
                for (var x = 0; x < ZoneSize; x++)
                {
                    if (gid[y, x] == ArvoreGid)
                    {
                        trees++;
                    }
                }
            }

            return (double)trees / ((y1 - y0 + 1) * ZoneSize);
        }

        var south = TreeFraction(140, 159);
        var middle = TreeFraction(122, 139);
        var north = TreeFraction(0, 57);

        Assert.True(south > 0, "Sem árvores nas fileiras 140 a 159.");
        Assert.True(south < middle, $"Fração de árvores no sul ({south:F3}) não é menor que no meio ({middle:F3}).");
        Assert.True(middle < north, $"Fração de árvores no meio ({middle:F3}) não é menor que no norte ({north:F3}).");
    }

    [Fact]
    public void Trails_AreFreeDirt()
    {
        var map = Load(Orla);

        foreach (var trail in Trails)
        {
            for (var y = trail.Y0; y <= trail.Y1; y++)
            {
                for (var x = trail.X0; x <= trail.X1; x++)
                {
                    Assert.True(map.Ground.GetGid(x, y) == 2u, $"Tile ({x}, {y}) da trilha não é terra.");
                    Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) da trilha está bloqueado.");
                }
            }
        }
    }

    [Fact]
    public void NorthExit_HasTwoWays_WestAndEastTrails()
    {
        var map = Load(Orla);
        var north = Assert.Single(map.Exits, e => e.DestinationZone == Bosque);

        Assert.True(
            TouchesExit(Reachable(map.Grid, 40, 155, WestTrailInForest.Contains), north),
            "Com a trilha oeste fechada, a saída norte fica fora de alcance.");
        Assert.True(
            TouchesExit(Reachable(map.Grid, 40, 155, EastTrailInForest.Contains), north),
            "Com a trilha leste fechada, a saída norte fica fora de alcance.");
        Assert.False(
            TouchesExit(Reachable(map.Grid, 40, 155, (x, y) => WestTrailInForest.Contains(x, y) || EastTrailInForest.Contains(x, y)), north),
            "Com as duas trilhas fechadas, a saída norte ainda é alcançável.");
    }

    [Fact]
    public void Shrine_WallIsStoneExceptTheSingleEntrance_InteriorIsFreeAndReachable()
    {
        var map = Load(Orla);
        var gid = CollisionGids(Orla);

        foreach (var (x, y) in OutlineOf(ShrineWall))
        {
            if (ShrineEntrance.Contains(x, y))
            {
                Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) da entrada do santuário está bloqueado.");
            }
            else
            {
                Assert.True(gid[y, x] == ParedeGid, $"Tile ({x}, {y}) do muro do santuário com gid {gid[y, x]}.");
                Assert.True(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do muro do santuário está livre.");
            }
        }

        Assert.Equal(35, ShrineInterior.X1 - ShrineInterior.X0 + 1);
        Assert.Equal(23, ShrineInterior.Y1 - ShrineInterior.Y0 + 1);

        foreach (var (sx, sy) in new[] { (40, 155), (120, 155) })
        {
            var reachable = Reachable(map.Grid, sx, sy, (_, _) => false);
            for (var y = ShrineInterior.Y0; y <= ShrineInterior.Y1; y++)
            {
                for (var x = ShrineInterior.X0; x <= ShrineInterior.X1; x++)
                {
                    Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do interior do santuário está bloqueado.");
                    Assert.True(reachable[y, x], $"Tile ({x}, {y}) do interior do santuário não é alcançável de ({sx}, {sy}).");
                }
            }
        }

        var closed = Reachable(map.Grid, 40, 155, ShrineEntrance.Contains);
        Assert.False(closed[ShrineCenter.Y, ShrineCenter.X], "Com a entrada fechada, o centro do santuário ainda é alcançável.");
    }

    [Fact]
    public void Shrine_IsHidden_TheCorridorIsTheOnlyWayToItsClearing()
    {
        var map = Load(Orla);

        foreach (var (sx, sy) in new[] { (40, 155), (120, 155) })
        {
            var open = Reachable(map.Grid, sx, sy, (_, _) => false);
            Assert.True(open[84, 58], $"De ({sx}, {sy}), a clareira do santuário fica fora de alcance.");

            var closed = Reachable(map.Grid, sx, sy, HiddenCorridor.Contains);
            for (var y = ShrineClearing.Y0; y <= ShrineClearing.Y1; y++)
            {
                for (var x = ShrineClearing.X0; x <= ShrineClearing.X1; x++)
                {
                    Assert.False(closed[y, x], $"Com o corredor fechado, o tile ({x}, {y}) da clareira do santuário é alcançável de ({sx}, {sy}).");
                }
            }
        }
    }

    [Fact]
    public void HasTheThreeExitsOfThePassageTable()
    {
        var map = Load(Orla);
        var reserved = TharnDraftZonesTests.ReservedByDestination(Orla);

        Assert.Equal(
            new[]
            {
                (36, 158, 8, 2, Colinas, 87, 4, false),
                (116, 158, 8, 2, Granjas, 40, 4, false),
                (76, 0, 8, 2, Bosque, 80, 155, true),
            },
            map.Exits.Select(e => (e.X, e.Y, e.Width, e.Height, e.DestinationZone, e.DestinationX, e.DestinationY, reserved[e.DestinationZone])).ToArray());

        foreach (var exit in map.Exits)
        {
            Assert.True(
                exit.X == 0 || exit.Y == 0 || exit.X + exit.Width == ZoneSize || exit.Y + exit.Height == ZoneSize,
                $"Saída para '{exit.DestinationZone}' fora da borda.");
            for (var y = exit.Y; y < exit.Y + exit.Height; y++)
            {
                for (var x = exit.X; x < exit.X + exit.Width; x++)
                {
                    Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) da saída para '{exit.DestinationZone}' bloqueado.");
                }
            }
        }
    }

    [Theory]
    [InlineData(40, 155)]
    [InlineData(120, 155)]
    public void Exits_AreReachableFromEachArrival(int startX, int startY)
    {
        var map = Load(Orla);
        var reachable = Reachable(map.Grid, startX, startY, (_, _) => false);

        foreach (var exit in map.Exits)
        {
            Assert.True(TouchesExit(reachable, exit), $"Da chegada ({startX}, {startY}), a saída para '{exit.DestinationZone}' fica fora de alcance.");
        }
    }

    [Fact]
    public void ArrivalsFromAndToNeighbours_AreFreeOutsideAndAwayFromExits()
    {
        var orla = Load(Orla);
        // As Colinas vêm do gerador v2 desde a #149 (96×96).
        var colinas = VilaDeTharnZoneTests.LoadCombined(Colinas);
        var granjas = Load(Granjas);

        var fromColinas = Assert.Single(colinas.Exits, e => e.DestinationZone == Orla);
        Assert.Equal((84, 0, 8, 2, 40, 155), (fromColinas.X, fromColinas.Y, fromColinas.Width, fromColinas.Height, fromColinas.DestinationX, fromColinas.DestinationY));
        Assert.False(TharnDraftZonesTests.ReservedByDestination(Colinas)[Orla]);

        var fromGranjas = Assert.Single(granjas.Exits, e => e.DestinationZone == Orla);
        Assert.Equal((36, 0, 8, 2, 120, 155), (fromGranjas.X, fromGranjas.Y, fromGranjas.Width, fromGranjas.Height, fromGranjas.DestinationX, fromGranjas.DestinationY));
        Assert.False(TharnDraftZonesTests.ReservedByDestination(Granjas)[Orla]);

        foreach (var (ax, ay) in Arrivals)
        {
            Assert.False(orla.Grid.IsBlocked(ax, ay), $"Chegada ({ax}, {ay}) bloqueada.");
            Assert.All(orla.Exits, e => Assert.True(
                ChebyshevToRect(ax, ay, e) >= 2,
                $"Chegada ({ax}, {ay}) perto da saída para '{e.DestinationZone}'."));
        }

        foreach (var (target, x, y) in new[] { (colinas, 87, 4), (granjas, 40, 4) })
        {
            Assert.False(target.Grid.IsBlocked(x, y), $"Chegada ({x}, {y}) bloqueada.");
            Assert.All(target.Exits, e => Assert.True(
                ChebyshevToRect(x, y, e) >= 2,
                $"Chegada ({x}, {y}) perto da saída para '{e.DestinationZone}'."));
        }
    }

    [Fact]
    public void HasTheThirteenMonsterPoints()
    {
        var points = Load(Orla).Points.Where(p => p.Type == ZonePointType.Monster).ToArray();

        Assert.Equal(
            new[]
            {
                new ZonePoint(40, 100, ZonePointType.Monster, "acolito-do-culto", 2, 1, 8),
                new ZonePoint(120, 100, ZonePointType.Monster, "acolito-do-culto", 2, 1, 8),
                new ZonePoint(80, 124, ZonePointType.Monster, "acolito-do-culto", 2, 1, 8),
                new ZonePoint(60, 60, ZonePointType.Monster, "acolito-do-culto", 2, 1, 9),
                new ZonePoint(100, 60, ZonePointType.Monster, "acolito-do-culto", 2, 1, 9),
                new ZonePoint(80, 42, ZonePointType.Monster, "acolito-do-culto", 2, 1, 10),
                new ZonePoint(76, 73, ZonePointType.Monster, "guardiao-de-pedra", 1, 0, 10),
                new ZonePoint(84, 73, ZonePointType.Monster, "guardiao-de-pedra", 1, 0, 10),
                new ZonePoint(58, 84, ZonePointType.Monster, "guardiao-de-pedra", 1, 0, 9),
                new ZonePoint(102, 90, ZonePointType.Monster, "guardiao-de-pedra", 1, 0, 9),
                new ZonePoint(70, 106, ZonePointType.Monster, "guardiao-de-pedra", 1, 0, 8),
                new ZonePoint(90, 106, ZonePointType.Monster, "guardiao-de-pedra", 1, 0, 8),
                new ZonePoint(80, 90, ZonePointType.Monster, "arauto-cinzento", 1, 0, 10),
            },
            points);
    }

    /// <summary>
    /// Ponto das missões principais do ato 3 (tarefa 8.4c, valores de
    /// <c>docs/design/2026-12-02-valores-provisorios-missoes-ato-3.md</c>): o
    /// <c>local</c> do santuário na clareira, fora do muro, em tile livre, fora de
    /// saída e alcançável da chegada das Colinas só pelo corredor escondido. É o
    /// único ponto que não é de monstro na Orla.
    /// </summary>
    [Fact]
    public void HasTheAct3ShrineLocalInTheClearing()
    {
        var map = Load(Orla);
        var local = Assert.Single(map.Points, p => p.Type != ZonePointType.Monster);

        Assert.Equal(new ZonePoint(56, 92, ZonePointType.Local, "santuario-da-orla", Radius: 2), local);
        Assert.False(map.Grid.IsBlocked(local.X, local.Y), "O local do santuário está bloqueado.");
        Assert.True(ShrineClearing.Contains(local.X, local.Y), "O local fora da clareira do santuário.");
        Assert.False(ShrineWall.Contains(local.X, local.Y), "O local dentro do muro do santuário.");
        Assert.All(map.Exits, e => Assert.True(ChebyshevToRect(local.X, local.Y, e) >= 1, "O local do santuário está dentro de saída."));

        Assert.True(Reachable(map.Grid, 40, 155, (_, _) => false)[local.Y, local.X], "O local do santuário fica fora de alcance.");
        Assert.False(Reachable(map.Grid, 40, 155, HiddenCorridor.Contains)[local.Y, local.X], "Sem o corredor, o local do santuário ainda é alcançável.");

        // O percurso chega a raio + 1 tiles ao sul do ponto, ainda na clareira e fora do muro.
        var (sx, sy) = (local.X, local.Y + local.Radius + 1);
        Assert.True(ShrineClearing.Contains(sx, sy) && !ShrineWall.Contains(sx, sy), "A chegada do percurso fora da clareira.");
        Assert.False(map.Grid.IsBlocked(sx, sy), "A chegada do percurso está bloqueada.");
    }

    [Fact]
    public void MonsterPoints_FollowTheRegionLayout()
    {
        var map = Load(Orla);
        var points = map.Points.Where(p => p.Type == ZonePointType.Monster).ToArray();

        Assert.All(points, p =>
        {
            Assert.True(TestGameData.Real.TryGetMonster(p.Id, out var monster), $"Id '{p.Id}' fora de data/monsters.json.");
            Assert.NotNull(p.Level);
            Assert.InRange(p.Level!.Value, 8, 10);
            Assert.InRange(p.Level!.Value, monster.MinLevel, monster.MaxLevel);

            switch (p.Id)
            {
                case "acolito-do-culto":
                    var clearing = AcolyteClearings.Where(c => c.Contains(p.X, p.Y)).ToArray();
                    Assert.True(clearing.Length == 1, $"Acólitos em ({p.X}, {p.Y}) fora das clareiras.");
                    Assert.True(
                        Trails.Any(t => Overlaps(t, clearing[0])),
                        $"A clareira dos acólitos em ({p.X}, {p.Y}) não toca nenhuma trilha.");
                    break;
                case "guardiao-de-pedra":
                    Assert.True(
                        ShrineClearing.Contains(p.X, p.Y) && !ShrineWall.Contains(p.X, p.Y),
                        $"Guardião em ({p.X}, {p.Y}) fora do anel do santuário.");
                    break;
                case "arauto-cinzento":
                    Assert.Equal((1, 10), (p.Quantity, p.Level!.Value));
                    Assert.Equal(ShrineCenter, (p.X, p.Y));
                    break;
                default:
                    Assert.Fail($"Monstro '{p.Id}' fora dos monstros da Orla.");
                    break;
            }
        });

        var herald = Assert.Single(points, p => p.Id == "arauto-cinzento");
        Assert.Equal(herald, Assert.Single(points, p => ShrineInterior.Contains(p.X, p.Y)));

        var guardsAtEntrance = points.Count(p => p.Id == "guardiao-de-pedra"
            && TileDistance.Chebyshev(p.X, p.Y, EntranceTile.X, EntranceTile.Y) <= 6);
        Assert.True(guardsAtEntrance >= 2, $"Só {guardsAtEntrance} guardião(ões) perto da entrada do santuário.");
    }

    [Fact]
    public void MonsterPoints_WanderAreaIsFreeOutsideExitsAndTheArrivalsInterest()
    {
        var map = Load(Orla);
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

    private static bool Overlaps(Box a, Box b) =>
        a.X0 <= b.X1 && b.X0 <= a.X1 && a.Y0 <= b.Y1 && b.Y0 <= a.Y1;

    private static int ChebyshevToBox(int x, int y, int x0, int y0, int x1, int y1)
    {
        var dx = Math.Max(Math.Max(x0 - x, 0), x - x1);
        var dy = Math.Max(Math.Max(y0 - y, 0), y - y1);
        return Math.Max(dx, dy);
    }

    private static int ChebyshevToRect(int x, int y, ZoneExit rect) =>
        ChebyshevToBox(x, y, rect.X, rect.Y, rect.X + rect.Width - 1, rect.Y + rect.Height - 1);

    /// <summary>
    /// Tiles alcançáveis a partir de um tile livre, andando em 8 direções com a
    /// regra de canto do servidor (<see cref="TilePathfinder.CanStep"/>); os tiles
    /// em que <paramref name="extraBlocked"/> é verdadeiro contam como bloqueados.
    /// </summary>
    private static bool[,] Reachable(ZoneGrid grid, int startX, int startY, Func<int, int, bool> extraBlocked)
    {
        Assert.False(grid.IsBlocked(startX, startY));

        bool IsPassable(int x, int y) =>
            x >= 0 && y >= 0 && x < grid.Width && y < grid.Height && !grid.IsBlocked(x, y) && !extraBlocked(x, y);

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

    /// <summary>GIDs da camada <c>colisao</c>, indexados por [fileira, coluna].</summary>
    private static uint[,] CollisionGids(string name)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(ZonesDir, name + ".tmj")));
        var layer = document.RootElement.GetProperty("layers").EnumerateArray()
            .Single(l => l.GetProperty("name").GetString() == TmjZoneReader.CollisionLayer);

        var result = new uint[ZoneSize, ZoneSize];
        var i = 0;
        foreach (var tile in layer.GetProperty("data").EnumerateArray())
        {
            result[i / ZoneSize, i % ZoneSize] = tile.GetUInt32();
            i++;
        }

        Assert.Equal(ZoneSize * ZoneSize, i);
        return result;
    }

    /// <summary>
    /// Primeira linha de pixels do PNG (byte de filtro seguido de RGB), lida dos
    /// blocos IDAT descompactados.
    /// </summary>
    private static byte[] FirstPngRow(byte[] png)
    {
        using var idat = new MemoryStream();
        var offset = 8;
        var width = 0;
        while (offset < png.Length)
        {
            var length = ReadBigEndian(png, offset);
            var type = System.Text.Encoding.ASCII.GetString(png, offset + 4, 4);
            if (type == "IHDR")
            {
                width = ReadBigEndian(png, offset + 8);
            }
            else if (type == "IDAT")
            {
                idat.Write(png, offset + 8, length);
            }

            offset += 12 + length;
        }

        idat.Position = 0;
        using var zlib = new ZLibStream(idat, CompressionMode.Decompress);
        var row = new byte[1 + width * 3];
        zlib.ReadExactly(row);
        return row;
    }

    private static int ReadBigEndian(byte[] bytes, int offset) =>
        (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];
}
