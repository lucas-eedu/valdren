using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Confere o rascunho provisório das Colinas do Vigia (gerado por
/// <c>tools/gerar-zonas-rascunho.cs</c>, valores de
/// <c>docs/design/2026-12-02-valores-provisorios-colinas-do-vigia.md</c>): encostas,
/// elevação, ruína da torre de vigia, saídas e pontos de monstro.
/// </summary>
public class ColinasDoVigiaZoneTests
{
    private const string Colinas = "colinas-do-vigia";
    private const string Vau = "vau-do-tharn";
    private const int ZoneSize = 160;

    private static readonly string ZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

    /// <summary>Chegada nas Colinas vinda do Vau, a das Granjas e a da Orla, todas existentes (tabela de passagens).</summary>
    private static readonly (int X, int Y)[] Arrivals = [(120, 155), (155, 80), (120, 4)];

    /// <summary>Tile de referência dentro da torre (ponto <c>local</c> da tarefa 8.4c).</summary>
    private static readonly (int X, int Y) TowerCenter = (40, 74);

    private static ZoneMap Load(string name) => TmjZoneReader.ReadFile(Path.Combine(ZonesDir, name + ".tmj"));

    private static bool InSouthWestPass(int x, int y) => x is >= 36 and <= 43 && y is >= 108 and <= 111;

    private static bool InSouthEastPass(int x, int y) => x is >= 116 and <= 123 && y is >= 108 and <= 111;

    private static bool InNorthWestPass(int x, int y) => x is >= 66 and <= 73 && y is >= 40 and <= 43;

    private static bool InNorthEastPass(int x, int y) => x is >= 116 and <= 123 && y is >= 40 and <= 43;

    private static bool InEastRamp(int x, int y) => x is >= 61 and <= 62 && y is >= 78 and <= 81;

    private static bool InSouthRamp(int x, int y) => x is >= 38 and <= 41 && y is >= 95 and <= 96;

    private static bool InDoor(int x, int y) => y == 80 && x is >= 39 and <= 41;

    private static bool InBreach(int x, int y) => x == 46 && y is >= 72 and <= 73;

    private static bool InTowerInterior(int x, int y) => x is >= 35 and <= 45 && y is >= 69 and <= 79;

    private static bool InElevation(int x, int y) => x is >= 22 and <= 62 && y is >= 56 and <= 96;

    private static bool InRing(int x, int y) =>
        InElevation(x, y) && !(x is >= 24 and <= 60 && y is >= 58 and <= 94);

    [Fact]
    public void Zone_DrawsOnlyGrassDirtAndStone()
    {
        var map = Load(Colinas);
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
        Assert.Equal(new uint[] { 1, 2, 4 }, drawn.Order().ToArray());
    }

    [Fact]
    public void Slopes_CrossTheWholeZone_ExceptAtTheirTwoPassages()
    {
        var map = Load(Colinas);

        for (var x = 0; x < ZoneSize; x++)
        {
            for (var y = 108; y <= 111; y++)
            {
                var pass = InSouthWestPass(x, y) || InSouthEastPass(x, y);
                Assert.True(map.Grid.IsBlocked(x, y) == !pass, $"Tile ({x}, {y}) da encosta sul: bloqueado = {map.Grid.IsBlocked(x, y)}.");
            }

            for (var y = 40; y <= 43; y++)
            {
                var pass = InNorthWestPass(x, y) || InNorthEastPass(x, y);
                Assert.True(map.Grid.IsBlocked(x, y) == !pass, $"Tile ({x}, {y}) da encosta norte: bloqueado = {map.Grid.IsBlocked(x, y)}.");
            }
        }
    }

    [Fact]
    public void Exits_StayReachableWithAnyOnePassageClosed()
    {
        var map = Load(Colinas);
        Func<int, int, bool>[] passages = [InSouthWestPass, InSouthEastPass, InNorthWestPass, InNorthEastPass];

        foreach (var closed in passages)
        {
            var reachable = Reachable(map.Grid, 120, 155, closed);
            foreach (var exit in map.Exits)
            {
                Assert.True(TouchesExit(reachable, exit), $"Com uma passagem fechada, a saída para '{exit.DestinationZone}' fica fora de alcance.");
            }
        }
    }

    [Fact]
    public void Slopes_CloseTheWayWhenBothPassagesAreClosed()
    {
        var map = Load(Colinas);
        var east = Assert.Single(map.Exits, e => e.DestinationZone == "granjas-queimadas");
        var north = Assert.Single(map.Exits, e => e.DestinationZone == "orla-da-mata");

        var withoutSouth = Reachable(map.Grid, 120, 155, (x, y) => InSouthWestPass(x, y) || InSouthEastPass(x, y));
        Assert.False(TouchesExit(withoutSouth, east), "Sem as passagens da encosta sul, a saída leste ainda é alcançável.");
        Assert.False(TouchesExit(withoutSouth, north), "Sem as passagens da encosta sul, a saída norte ainda é alcançável.");

        var withoutNorth = Reachable(map.Grid, 120, 155, (x, y) => InNorthWestPass(x, y) || InNorthEastPass(x, y));
        Assert.True(TouchesExit(withoutNorth, east), "Sem as passagens da encosta norte, a saída leste fica fora de alcance.");
        Assert.False(TouchesExit(withoutNorth, north), "Sem as passagens da encosta norte, a saída norte ainda é alcançável.");
    }

    [Fact]
    public void Elevation_RingIsBlockedExceptTheTwoRamps()
    {
        var map = Load(Colinas);

        for (var y = 56; y <= 96; y++)
        {
            for (var x = 22; x <= 62; x++)
            {
                if (!InRing(x, y))
                {
                    continue;
                }

                var ramp = InEastRamp(x, y) || InSouthRamp(x, y);
                Assert.True(map.Grid.IsBlocked(x, y) == !ramp, $"Tile ({x}, {y}) do anel da elevação: bloqueado = {map.Grid.IsBlocked(x, y)}.");
            }
        }
    }

    [Fact]
    public void Elevation_IsReachableOnlyThroughTheRamps()
    {
        var map = Load(Colinas);

        var withoutRamps = Reachable(map.Grid, 120, 155, (x, y) => InEastRamp(x, y) || InSouthRamp(x, y));
        Assert.False(withoutRamps[TowerCenter.Y, TowerCenter.X], "Sem as rampas, o interior da torre ainda é alcançável.");

        var onlySouth = Reachable(map.Grid, 120, 155, InEastRamp);
        Assert.True(onlySouth[TowerCenter.Y, TowerCenter.X], "Só com a rampa sul, o interior da torre fica fora de alcance.");

        var onlyEast = Reachable(map.Grid, 120, 155, InSouthRamp);
        Assert.True(onlyEast[TowerCenter.Y, TowerCenter.X], "Só com a rampa leste, o interior da torre fica fora de alcance.");
    }

    [Fact]
    public void Tower_WallsAreBlockedExceptDoorAndBreach_AndInteriorIsFree_WithOnlyTheAct3Points()
    {
        var map = Load(Colinas);

        for (var i = 34; i <= 46; i++)
        {
            foreach (var (x, y) in new[] { (i, 68), (i, 80), (34, i + 34), (46, i + 34) })
            {
                var opening = InDoor(x, y) || InBreach(x, y);
                Assert.True(map.Grid.IsBlocked(x, y) == !opening, $"Tile ({x}, {y}) da parede da torre: bloqueado = {map.Grid.IsBlocked(x, y)}.");
            }
        }

        var reachable = Reachable(map.Grid, 120, 155, (_, _) => false);
        for (var y = 69; y <= 79; y++)
        {
            for (var x = 35; x <= 45; x++)
            {
                Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do interior da torre está bloqueado.");
                Assert.True(reachable[y, x], $"Tile ({x}, {y}) do interior da torre não é alcançável.");
            }
        }

        Assert.DoesNotContain(map.Points, p => p.Type == ZonePointType.Monster && InTowerInterior(p.X, p.Y));
        Assert.Equal(
            new[]
            {
                new ZonePoint(40, 74, ZonePointType.Local, "torre-de-vigia", Radius: 3),
                new ZonePoint(37, 71, ZonePointType.Gather, "sinal-do-culto", RespawnSeconds: 30),
            },
            map.Points.Where(p => InTowerInterior(p.X, p.Y)).ToArray());

        var closed = Reachable(map.Grid, 120, 155, (x, y) => InDoor(x, y) || InBreach(x, y));
        Assert.False(closed[TowerCenter.Y, TowerCenter.X], "Com a porta e a brecha fechadas, o interior da torre ainda é alcançável.");
    }

    [Fact]
    public void HasTheThreeExitsOfThePassageTable()
    {
        var map = Load(Colinas);
        var reserved = TharnDraftZonesTests.ReservedByDestination(Colinas);

        Assert.Equal(
            new[]
            {
                (116, 158, 8, 2, Vau, 15, 4, false),
                (158, 76, 2, 8, "granjas-queimadas", 4, 80, false),
                (116, 0, 8, 2, "orla-da-mata", 40, 155, false),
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

    [Fact]
    public void ArrivalsFromAndToVau_AreFreeOutsideAndAwayFromExits()
    {
        var colinas = Load(Colinas);
        // O Vau vem do gerador v2 desde a #148: a água bloqueia pelo 'colide' do tileset.
        var vau = VilaDeTharnZoneTests.LoadCombined(Vau);

        var toColinas = Assert.Single(vau.Exits, e => e.DestinationZone == Colinas);
        Assert.Equal((12, 0, 120, 155), (toColinas.X, toColinas.Y, toColinas.DestinationX, toColinas.DestinationY));
        Assert.False(TharnDraftZonesTests.ReservedByDestination(Vau)[Colinas]);
        Assert.False(TharnDraftZonesTests.ReservedByDestination(Vau)["granjas-queimadas"]);

        var toVau = Assert.Single(colinas.Exits, e => e.DestinationZone == Vau);
        Assert.Equal((15, 4), (toVau.DestinationX, toVau.DestinationY));
        Assert.False(vau.Grid.IsBlocked(15, 4));
        Assert.All(vau.Exits, e => Assert.True(ChebyshevToRect(15, 4, e) >= 2, $"Chegada no Vau perto da saída para '{e.DestinationZone}'."));

        foreach (var (ax, ay) in Arrivals)
        {
            Assert.False(colinas.Grid.IsBlocked(ax, ay), $"Chegada ({ax}, {ay}) bloqueada.");
            Assert.All(colinas.Exits, e => Assert.True(
                ChebyshevToRect(ax, ay, e) >= 2,
                $"Chegada ({ax}, {ay}) perto da saída para '{e.DestinationZone}'."));
        }
    }

    [Fact]
    public void HasTheElevenMonsterPoints()
    {
        var points = Load(Colinas).Points.Where(p => p.Type == ZonePointType.Monster).ToArray();

        Assert.Equal(
            new[]
            {
                new ZonePoint(30, 125, ZonePointType.Monster, "lobo-das-colinas", 3, 3, 5),
                new ZonePoint(75, 142, ZonePointType.Monster, "lobo-das-colinas", 3, 3, 5),
                new ZonePoint(150, 122, ZonePointType.Monster, "lobo-das-colinas", 3, 3, 6),
                new ZonePoint(92, 54, ZonePointType.Monster, "lobo-das-colinas", 4, 3, 6),
                new ZonePoint(100, 95, ZonePointType.Monster, "lobo-das-colinas", 4, 3, 6),
                new ZonePoint(40, 20, ZonePointType.Monster, "lobo-das-colinas", 4, 3, 7),
                new ZonePoint(85, 30, ZonePointType.Monster, "lobo-das-colinas", 3, 3, 7),
                new ZonePoint(150, 30, ZonePointType.Monster, "lobo-das-colinas", 3, 3, 7),
                new ZonePoint(52, 74, ZonePointType.Monster, "acolito-do-culto", 2, 2, 7),
                new ZonePoint(40, 88, ZonePointType.Monster, "acolito-do-culto", 2, 2, 7),
                new ZonePoint(40, 62, ZonePointType.Monster, "acolito-do-culto", 1, 1, 7),
            },
            points);
    }

    /// <summary>
    /// Ponto das missões da região (tarefa 8.5, valores de
    /// <c>docs/design/2026-12-02-valores-provisorios-missoes-secundarias.md</c>):
    /// a insígnia do vigia na trilha, ao pé da rampa sul, em tile livre, fora de
    /// saída, fora do interior da torre e alcançável da chegada do Vau.
    /// </summary>
    [Fact]
    public void HasTheVigilInsigniaBelowTheSouthRamp()
    {
        var map = Load(Colinas);
        var point = Assert.Single(map.Points, p => p.Type == ZonePointType.Gather && p.Id == "insignia-do-vigia");

        Assert.Equal(new ZonePoint(40, 100, ZonePointType.Gather, "insignia-do-vigia", RespawnSeconds: 30), point);
        Assert.False(map.Grid.IsBlocked(point.X, point.Y));
        Assert.False(point.X is >= 34 and <= 46 && point.Y is >= 68 and <= 80, "A insígnia está na torre.");
        Assert.All(map.Exits, e => Assert.True(ChebyshevToRect(point.X, point.Y, e) >= 1, "A insígnia está dentro de saída."));
        Assert.True(Reachable(map.Grid, 120, 155, (_, _) => false)[point.Y, point.X], "A insígnia fica fora de alcance.");
    }

    /// <summary>
    /// Pontos das missões principais do ato 3 (tarefa 8.4c, valores de
    /// <c>docs/design/2026-12-02-valores-provisorios-missoes-ato-3.md</c>): o
    /// <c>local</c> da torre e a <c>coleta</c> do sinal do culto, em tile livre,
    /// fora de saída, dentro da torre e alcançáveis da chegada do Vau.
    /// </summary>
    [Fact]
    public void HasTheAct3TowerLocalAndCultSign()
    {
        var map = Load(Colinas);
        var reachable = Reachable(map.Grid, 120, 155, (_, _) => false);
        var local = Assert.Single(map.Points, p => p.Type == ZonePointType.Local);
        var sign = Assert.Single(map.Points, p => p.Type == ZonePointType.Gather && p.Id == "sinal-do-culto");

        Assert.Equal(new ZonePoint(40, 74, ZonePointType.Local, "torre-de-vigia", Radius: 3), local);
        Assert.Equal(new ZonePoint(37, 71, ZonePointType.Gather, "sinal-do-culto", RespawnSeconds: 30), sign);
        Assert.Equal(TowerCenter, (local.X, local.Y));
        foreach (var point in new[] { local, sign })
        {
            Assert.False(map.Grid.IsBlocked(point.X, point.Y), $"Ponto '{point.Id}' em tile bloqueado.");
            Assert.True(InTowerInterior(point.X, point.Y), $"Ponto '{point.Id}' fora da torre.");
            Assert.All(map.Exits, e => Assert.True(ChebyshevToRect(point.X, point.Y, e) >= 1, $"Ponto '{point.Id}' dentro de saída."));
            Assert.True(reachable[point.Y, point.X], $"Ponto '{point.Id}' fora de alcance.");
        }

        // O WalkIntoLocal chega a raio + 1 tiles ao sul do ponto, ainda dentro da torre.
        Assert.True(InTowerInterior(local.X, local.Y + local.Radius + 1));
    }

    [Fact]
    public void MonsterPoints_FollowTheRegionLayout()
    {
        var points = Load(Colinas).Points.Where(p => p.Type == ZonePointType.Monster).ToArray();

        Assert.All(points, p =>
        {
            Assert.True(TestGameData.Real.TryGetMonster(p.Id, out var monster), $"Id '{p.Id}' fora de data/monsters.json.");
            Assert.NotNull(p.Level);
            Assert.InRange(p.Level!.Value, 5, 7);
            Assert.InRange(p.Level!.Value, monster.MinLevel, monster.MaxLevel);

            switch (p.Id)
            {
                case "lobo-das-colinas":
                    Assert.InRange(p.Quantity, 3, 4);
                    Assert.False(InElevation(p.X, p.Y), $"Lobos em ({p.X}, {p.Y}) em cima da elevação.");
                    break;
                case "acolito-do-culto":
                    Assert.Equal(7, p.Level!.Value);
                    Assert.True(
                        TileDistance.Chebyshev(p.X, p.Y, TowerCenter.X, TowerCenter.Y) <= 15,
                        $"Acólitos em ({p.X}, {p.Y}) longe da torre.");
                    Assert.True(p.X is >= 24 and <= 60 && p.Y is >= 58 and <= 94, $"Acólitos em ({p.X}, {p.Y}) fora da elevação.");
                    break;
                default:
                    Assert.Fail($"Monstro '{p.Id}' fora dos monstros das Colinas.");
                    break;
            }
        });
    }

    [Fact]
    public void MonsterPoints_WanderAreaIsFreeOutsideExitsTowerAndTheArrivalsInterest()
    {
        var map = Load(Colinas);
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
                    Assert.False(InTowerInterior(x, y), $"Tile ({x}, {y}) do ponto de '{point.Id}' fica dentro da torre.");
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
}
