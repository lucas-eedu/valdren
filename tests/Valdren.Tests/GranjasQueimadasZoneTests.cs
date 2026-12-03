using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Confere o rascunho provisório das Granjas Queimadas (gerado por
/// <c>tools/gerar-zonas-rascunho.cs</c>, valores de
/// <c>docs/design/2026-12-02-valores-provisorios-granjas-queimadas.md</c>): casas,
/// celeiros, cemitério, cercas caídas, campos queimados, saídas e pontos de monstro.
/// </summary>
public class GranjasQueimadasZoneTests
{
    private const string Granjas = "granjas-queimadas";
    private const string Vau = "vau-do-tharn";
    private const string Colinas = "colinas-do-vigia";
    private const int ZoneSize = 160;

    private static readonly string ZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

    /// <summary>Chegadas nas Granjas: vinda do Vau, das Colinas e da Orla (tabela de passagens).</summary>
    private static readonly (int X, int Y)[] Arrivals = [(40, 155), (4, 80), (40, 4)];

    /// <summary>Retângulo de tiles, inclusivo.</summary>
    private readonly record struct Box(int X0, int Y0, int X1, int Y1)
    {
        public bool Contains(int x, int y) => x >= X0 && x <= X1 && y >= Y0 && y <= Y1;
    }

    /// <summary>Casa com o contorno de paredes, a porta e o centro do interior.</summary>
    private sealed record House(Box Walls, Box Door, (int X, int Y) Center)
    {
        public Box Interior => new(Walls.X0 + 1, Walls.Y0 + 1, Walls.X1 - 1, Walls.Y1 - 1);
    }

    private static readonly Dictionary<string, House> Houses = new(StringComparer.Ordinal)
    {
        ["casa-1"] = new(new Box(52, 38, 64, 48), new Box(57, 48, 59, 48), (58, 43)),
        ["casa-2"] = new(new Box(132, 50, 144, 60), new Box(132, 54, 132, 56), (138, 55)),
        ["casa-3"] = new(new Box(84, 100, 96, 110), new Box(89, 100, 91, 100), (90, 105)),
    };

    private static readonly Box Barn2 = new(130, 96, 148, 110);
    private static readonly Box Barn2Interior = new(131, 97, 147, 109);
    private static readonly Box Barn2Door = new(138, 96, 140, 96);
    private static readonly Box Barn2Breach = new(148, 102, 148, 104);

    private static readonly Box Cemetery = new(128, 8, 152, 26);
    private static readonly Box CemeteryInterior = new(129, 9, 151, 25);
    private static readonly Box CemeteryGate = new(138, 26, 141, 26);
    private static readonly Box CemeteryBreach = new(128, 15, 128, 18);
    private static readonly (int X, int Y) CemeteryCenter = (140, 17);
    private static readonly int[] TombColumns = [131, 134, 137, 143, 146, 149];

    private static readonly Box NorthField = new(88, 36, 114, 74);
    private static readonly Box SouthField = new(64, 86, 80, 124);
    private static readonly Box EastField = new(126, 66, 156, 90);

    private static readonly Box[] CasaInteriors =
        [.. Houses.Values.Select(h => h.Interior), Barn2Interior];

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
    public void Zone_DrawsOnlyGrassDirtStoneAndWood()
    {
        var map = Load(Granjas);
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
        Assert.Equal(new uint[] { 1, 2, 4, 5 }, drawn.Order().ToArray());
    }

    [Theory]
    [InlineData("casa-1")]
    [InlineData("casa-2")]
    [InlineData("casa-3")]
    public void House_WallsAreBlockedExceptDoor_InteriorIsReachable_AndClosingTheDoorCutsIt(string name)
    {
        var map = Load(Granjas);
        var house = Houses[name];

        foreach (var (x, y) in OutlineOf(house.Walls))
        {
            var door = house.Door.Contains(x, y);
            Assert.True(map.Grid.IsBlocked(x, y) == !door, $"Tile ({x}, {y}) da parede de {name}: bloqueado = {map.Grid.IsBlocked(x, y)}.");
        }

        var reachable = Reachable(map.Grid, 40, 155, (_, _) => false);
        for (var y = house.Interior.Y0; y <= house.Interior.Y1; y++)
        {
            for (var x = house.Interior.X0; x <= house.Interior.X1; x++)
            {
                Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do interior de {name} está bloqueado.");
                Assert.True(reachable[y, x], $"Tile ({x}, {y}) do interior de {name} não é alcançável.");
            }
        }

        var closed = Reachable(map.Grid, 40, 155, house.Door.Contains);
        Assert.False(closed[house.Center.Y, house.Center.X], $"Com a porta fechada, o interior de {name} ainda é alcançável.");
    }

    [Fact]
    public void Barn2_WallsAreBlockedExceptDoorAndBreach_AndInteriorNeedsOneOfThem()
    {
        var map = Load(Granjas);

        foreach (var (x, y) in OutlineOf(Barn2))
        {
            var opening = Barn2Door.Contains(x, y) || Barn2Breach.Contains(x, y);
            Assert.True(map.Grid.IsBlocked(x, y) == !opening, $"Tile ({x}, {y}) da parede do celeiro 2: bloqueado = {map.Grid.IsBlocked(x, y)}.");
        }

        var open = Reachable(map.Grid, 40, 155, (_, _) => false);
        for (var y = Barn2Interior.Y0; y <= Barn2Interior.Y1; y++)
        {
            for (var x = Barn2Interior.X0; x <= Barn2Interior.X1; x++)
            {
                Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do interior do celeiro 2 está bloqueado.");
                Assert.True(open[y, x], $"Tile ({x}, {y}) do interior do celeiro 2 não é alcançável.");
            }
        }

        var center = (X: 139, Y: 103);
        Assert.True(Reachable(map.Grid, 40, 155, Barn2Door.Contains)[center.Y, center.X], "Só com a parede caída, o celeiro 2 fica fora de alcance.");
        Assert.True(Reachable(map.Grid, 40, 155, Barn2Breach.Contains)[center.Y, center.X], "Só com a porta, o celeiro 2 fica fora de alcance.");
        Assert.False(
            Reachable(map.Grid, 40, 155, (x, y) => Barn2Door.Contains(x, y) || Barn2Breach.Contains(x, y))[center.Y, center.X],
            "Com a porta e a parede caída fechadas, o celeiro 2 ainda é alcançável.");
    }

    [Theory]
    [InlineData(72, 36, 82, 44)]
    [InlineData(100, 112, 108, 120)]
    public void CollapsedBarns_AreWholeBlockedBlocks(int x0, int y0, int x1, int y1)
    {
        var map = Load(Granjas);

        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                Assert.True(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do celeiro desabado está livre.");
            }
        }
    }

    [Fact]
    public void Cemetery_WallAndTombsAreBlocked_AndInsideNeedsTheGateOrTheBreach()
    {
        var map = Load(Granjas);

        foreach (var (x, y) in OutlineOf(Cemetery))
        {
            var opening = CemeteryGate.Contains(x, y) || CemeteryBreach.Contains(x, y);
            Assert.True(map.Grid.IsBlocked(x, y) == !opening, $"Tile ({x}, {y}) do muro do cemitério: bloqueado = {map.Grid.IsBlocked(x, y)}.");
        }

        var tombs = 0;
        foreach (var column in TombColumns)
        {
            foreach (var row in new[] { 10, 24 })
            {
                Assert.True(map.Grid.IsBlocked(column, row), $"Lápide ({column}, {row}) está livre.");
                tombs++;
            }
        }

        Assert.Equal(12, tombs);

        var (cx, cy) = CemeteryCenter;
        Assert.True(Reachable(map.Grid, 40, 155, CemeteryGate.Contains)[cy, cx], "Só com a brecha, o cemitério fica fora de alcance.");
        Assert.True(Reachable(map.Grid, 40, 155, CemeteryBreach.Contains)[cy, cx], "Só com o portão, o cemitério fica fora de alcance.");
        Assert.False(
            Reachable(map.Grid, 40, 155, (x, y) => CemeteryGate.Contains(x, y) || CemeteryBreach.Contains(x, y))[cy, cx],
            "Com o portão e a brecha fechados, o cemitério ainda é alcançável.");
    }

    public static TheoryData<string> FencedFields => ["norte", "sul"];

    private static (Box Fence, Box[] Openings, (int X, int Y) Center) FencedField(string name) => name switch
    {
        "norte" => (
            new Box(86, 34, 116, 76),
            [new Box(100, 34, 103, 34), new Box(86, 44, 86, 47), new Box(116, 54, 116, 57), new Box(98, 76, 101, 76)],
            (100, 55)),
        "sul" => (
            new Box(62, 84, 82, 126),
            [new Box(70, 84, 73, 84), new Box(62, 100, 62, 103), new Box(82, 112, 82, 115), new Box(70, 126, 73, 126)],
            (72, 105)),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [MemberData(nameof(FencedFields))]
    public void FieldFence_IsBlockedExceptFourOpenings_AndAnyOneOpeningIsEnough(string name)
    {
        var map = Load(Granjas);
        var (fence, openings, (cx, cy)) = FencedField(name);

        foreach (var (x, y) in OutlineOf(fence))
        {
            var opening = openings.Any(o => o.Contains(x, y));
            Assert.True(map.Grid.IsBlocked(x, y) == !opening, $"Tile ({x}, {y}) da cerca do campo {name}: bloqueado = {map.Grid.IsBlocked(x, y)}.");
        }

        foreach (var closed in openings)
        {
            Assert.True(
                Reachable(map.Grid, 40, 155, closed.Contains)[cy, cx],
                $"Com a abertura em ({closed.X0}, {closed.Y0}) fechada, o centro do campo {name} fica fora de alcance.");
        }

        Assert.False(
            Reachable(map.Grid, 40, 155, (x, y) => openings.Any(o => o.Contains(x, y)))[cy, cx],
            $"Com as quatro aberturas fechadas, o centro do campo {name} ainda é alcançável.");
    }

    [Fact]
    public void EastFieldFences_AreBlockedExceptTheirOpenings()
    {
        var map = Load(Granjas);

        for (var x = 124; x <= 158; x++)
        {
            var north = x is (>= 130 and <= 133) or (>= 148 and <= 151);
            Assert.True(map.Grid.IsBlocked(x, 64) == !north, $"Tile ({x}, 64) da cerca norte do campo leste: bloqueado = {map.Grid.IsBlocked(x, 64)}.");

            var south = x is (>= 138 and <= 141) or (>= 152 and <= 155);
            Assert.True(map.Grid.IsBlocked(x, 92) == !south, $"Tile ({x}, 92) da cerca sul do campo leste: bloqueado = {map.Grid.IsBlocked(x, 92)}.");
        }
    }

    [Fact]
    public void BurnedFields_GroundIsDirt()
    {
        var map = Load(Granjas);

        foreach (var field in new[] { NorthField, SouthField, EastField })
        {
            for (var y = field.Y0; y <= field.Y1; y++)
            {
                for (var x = field.X0; x <= field.X1; x++)
                {
                    Assert.True(map.Ground.GetGid(x, y) == 2u, $"Tile ({x}, {y}) do campo queimado não é terra.");
                }
            }
        }
    }

    [Fact]
    public void HasTheThreeExitsOfThePassageTable()
    {
        var map = Load(Granjas);
        var reserved = TharnDraftZonesTests.ReservedByDestination(Granjas);

        Assert.Equal(
            new[]
            {
                (36, 158, 8, 2, Vau, 79, 4, false),
                (0, 76, 2, 8, Colinas, 91, 47, false),
                (36, 0, 8, 2, "orla-da-mata", 120, 155, false),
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
    [InlineData(4, 80)]
    public void Exits_AreReachableFromEachArrival(int startX, int startY)
    {
        var map = Load(Granjas);
        var reachable = Reachable(map.Grid, startX, startY, (_, _) => false);

        foreach (var exit in map.Exits)
        {
            Assert.True(TouchesExit(reachable, exit), $"Da chegada ({startX}, {startY}), a saída para '{exit.DestinationZone}' fica fora de alcance.");
        }
    }

    [Fact]
    public void ArrivalsFromAndToNeighbours_AreFreeOutsideAndAwayFromExits()
    {
        var granjas = Load(Granjas);
        // O Vau vem do gerador v2 desde a #148: a água bloqueia pelo 'colide' do tileset.
        var vau = VilaDeTharnZoneTests.LoadCombined(Vau);
        // As Colinas vêm do gerador v2 desde a #149 (96×96).
        var colinas = VilaDeTharnZoneTests.LoadCombined(Colinas);

        var fromVau = Assert.Single(vau.Exits, e => e.DestinationZone == Granjas);
        Assert.Equal((76, 0, 40, 155), (fromVau.X, fromVau.Y, fromVau.DestinationX, fromVau.DestinationY));
        Assert.False(TharnDraftZonesTests.ReservedByDestination(Vau)[Granjas]);

        var fromColinas = Assert.Single(colinas.Exits, e => e.DestinationZone == Granjas);
        Assert.Equal((94, 44, 4, 80), (fromColinas.X, fromColinas.Y, fromColinas.DestinationX, fromColinas.DestinationY));
        Assert.False(TharnDraftZonesTests.ReservedByDestination(Colinas)[Granjas]);
        Assert.False(TharnDraftZonesTests.ReservedByDestination(Colinas)["orla-da-mata"]);

        foreach (var (ax, ay) in Arrivals)
        {
            Assert.False(granjas.Grid.IsBlocked(ax, ay), $"Chegada ({ax}, {ay}) bloqueada.");
            Assert.All(granjas.Exits, e => Assert.True(
                ChebyshevToRect(ax, ay, e) >= 2,
                $"Chegada ({ax}, {ay}) perto da saída para '{e.DestinationZone}'."));
        }

        foreach (var (target, x, y) in new[] { (vau, 79, 4), (colinas, 91, 47) })
        {
            Assert.False(target.Grid.IsBlocked(x, y), $"Chegada ({x}, {y}) bloqueada.");
            Assert.All(target.Exits, e => Assert.True(
                ChebyshevToRect(x, y, e) >= 2,
                $"Chegada ({x}, {y}) perto da saída para '{e.DestinationZone}'."));
        }
    }

    [Fact]
    public void HasTheSixteenMonsterPoints()
    {
        var points = Load(Granjas).Points.Where(p => p.Type == ZonePointType.Monster).ToArray();

        Assert.Equal(
            new[]
            {
                new ZonePoint(70, 104, ZonePointType.Monster, "morto-das-granjas", 3, 3, 6),
                new ZonePoint(72, 118, ZonePointType.Monster, "morto-das-granjas", 3, 3, 6),
                new ZonePoint(96, 46, ZonePointType.Monster, "morto-das-granjas", 3, 3, 7),
                new ZonePoint(106, 66, ZonePointType.Monster, "morto-das-granjas", 3, 3, 7),
                new ZonePoint(140, 78, ZonePointType.Monster, "morto-das-granjas", 3, 3, 7),
                new ZonePoint(135, 17, ZonePointType.Monster, "morto-das-granjas", 2, 1, 8),
                new ZonePoint(145, 17, ZonePointType.Monster, "morto-das-granjas", 2, 1, 8),
                new ZonePoint(100, 140, ZonePointType.Monster, "saqueador", 2, 2, 6),
                new ZonePoint(90, 116, ZonePointType.Monster, "saqueador", 3, 2, 6),
                new ZonePoint(58, 60, ZonePointType.Monster, "saqueador", 3, 2, 7),
                new ZonePoint(126, 55, ZonePointType.Monster, "saqueador", 2, 2, 7),
                new ZonePoint(139, 116, ZonePointType.Monster, "saqueador", 3, 2, 7),
                new ZonePoint(58, 43, ZonePointType.Monster, "saqueador-arqueiro", 1, 0, 7),
                new ZonePoint(138, 55, ZonePointType.Monster, "saqueador-arqueiro", 1, 0, 7),
                new ZonePoint(90, 105, ZonePointType.Monster, "saqueador-arqueiro", 1, 0, 6),
                new ZonePoint(139, 103, ZonePointType.Monster, "saqueador-arqueiro", 2, 1, 7),
            },
            points);
    }

    /// <summary>
    /// Pontos das missões da região (tarefa 8.5, valores de
    /// <c>docs/design/2026-12-02-valores-provisorios-missoes-secundarias.md</c>):
    /// o local e a caixa de cartas no interior da casa 1 (Granja do Norte) e as
    /// espigas no campo sul, em tiles livres, fora de saída e alcançáveis da
    /// chegada do Vau.
    /// </summary>
    [Fact]
    public void HasTheQuestPointsOfTheNorthFarmAndTheSouthField()
    {
        var map = Load(Granjas);
        var points = map.Points.Where(p => p.Type is ZonePointType.Local or ZonePointType.Gather).ToArray();

        Assert.Equal(
            new[]
            {
                new ZonePoint(58, 45, ZonePointType.Local, "casa-da-granja-norte", Radius: 3),
                new ZonePoint(54, 40, ZonePointType.Gather, "caixa-de-cartas", RespawnSeconds: 30),
                new ZonePoint(66, 90, ZonePointType.Gather, "espiga-das-granjas", RespawnSeconds: 30),
                new ZonePoint(78, 92, ZonePointType.Gather, "espiga-das-granjas", RespawnSeconds: 30),
                new ZonePoint(66, 120, ZonePointType.Gather, "espiga-das-granjas", RespawnSeconds: 30),
                new ZonePoint(78, 122, ZonePointType.Gather, "espiga-das-granjas", RespawnSeconds: 30),
                new ZonePoint(140, 20, ZonePointType.Local, "cemiterio-das-granjas", Radius: 3),
            },
            points);

        var northHouseInside = new Box(53, 39, 63, 47);
        var southField = new Box(63, 85, 81, 125);
        Assert.True(northHouseInside.Contains(points[0].X, points[0].Y), "O local fora da casa 1.");
        Assert.True(northHouseInside.Contains(points[1].X, points[1].Y), "A caixa fora da casa 1.");
        Assert.All(points.Skip(2).Take(4), p => Assert.True(southField.Contains(p.X, p.Y), $"Espiga em ({p.X}, {p.Y}) fora do campo sul."));

        var reachable = Reachable(map.Grid, 40, 155, (_, _) => false);
        Assert.All(points, p =>
        {
            Assert.False(map.Grid.IsBlocked(p.X, p.Y), $"Ponto em ({p.X}, {p.Y}) bloqueado.");
            Assert.True(reachable[p.Y, p.X], $"Ponto em ({p.X}, {p.Y}) fora de alcance.");
            Assert.All(map.Exits, e => Assert.True(ChebyshevToRect(p.X, p.Y, e) >= 1, $"Ponto em ({p.X}, {p.Y}) dentro de saída."));
        });
    }

    /// <summary>
    /// Ponto das missões principais do ato 3 (tarefa 8.4c, valores de
    /// <c>docs/design/2026-12-02-valores-provisorios-missoes-ato-3.md</c>): o
    /// <c>local</c> do cemitério no interior, fora das lápides, em tile livre,
    /// fora de saída e alcançável da chegada do Vau, com o tile de chegada do
    /// percurso (<c>raio + 1</c> ao sul) também livre e dentro do cemitério.
    /// </summary>
    [Fact]
    public void HasTheAct3CemeteryLocal()
    {
        var map = Load(Granjas);
        var local = Assert.Single(map.Points, p => p.Type == ZonePointType.Local && p.Id == "cemiterio-das-granjas");

        Assert.Equal(new ZonePoint(140, 20, ZonePointType.Local, "cemiterio-das-granjas", Radius: 3), local);
        Assert.False(map.Grid.IsBlocked(local.X, local.Y), "O local do cemitério está bloqueado.");
        Assert.True(CemeteryInterior.Contains(local.X, local.Y), "O local fora do cemitério.");
        Assert.DoesNotContain(local.X, TombColumns);
        Assert.All(map.Exits, e => Assert.True(ChebyshevToRect(local.X, local.Y, e) >= 1, "O local do cemitério está dentro de saída."));

        var reachable = Reachable(map.Grid, 40, 155, (_, _) => false);
        Assert.True(reachable[local.Y, local.X], "O local do cemitério fica fora de alcance.");

        var (sx, sy) = (local.X, local.Y + local.Radius + 1);
        Assert.True(CemeteryInterior.Contains(sx, sy), "A chegada do percurso fora do cemitério.");
        Assert.False(map.Grid.IsBlocked(sx, sy), "A chegada do percurso está bloqueada.");
    }

    [Fact]
    public void MonsterPoints_FollowTheRegionLayout()
    {
        var points = Load(Granjas).Points.Where(p => p.Type == ZonePointType.Monster).ToArray();

        Assert.All(points, p =>
        {
            Assert.True(TestGameData.Real.TryGetMonster(p.Id, out var monster), $"Id '{p.Id}' fora de data/monsters.json.");
            Assert.NotNull(p.Level);
            Assert.InRange(p.Level!.Value, 6, 8);
            Assert.InRange(p.Level!.Value, monster.MinLevel, monster.MaxLevel);

            switch (p.Id)
            {
                case "morto-das-granjas":
                    Assert.True(
                        NorthField.Contains(p.X, p.Y) || SouthField.Contains(p.X, p.Y) || EastField.Contains(p.X, p.Y)
                            || CemeteryInterior.Contains(p.X, p.Y),
                        $"Mortos em ({p.X}, {p.Y}) fora dos campos e do cemitério.");
                    break;
                case "saqueador":
                    Assert.InRange(p.Level!.Value, 6, 7);
                    Assert.InRange(p.Quantity, 2, 3);
                    break;
                case "saqueador-arqueiro":
                    Assert.InRange(p.Level!.Value, 6, 7);
                    Assert.True(CasaInteriors.Any(b => b.Contains(p.X, p.Y)), $"Arqueiros em ({p.X}, {p.Y}) fora das casas e do celeiro 2.");
                    break;
                default:
                    Assert.Fail($"Monstro '{p.Id}' fora dos monstros das Granjas.");
                    break;
            }
        });

        var dead = points.Where(p => p.Id == "morto-das-granjas").ToArray();
        Assert.Contains(dead, p => NorthField.Contains(p.X, p.Y) || SouthField.Contains(p.X, p.Y) || EastField.Contains(p.X, p.Y));
        Assert.Contains(dead, p => CemeteryInterior.Contains(p.X, p.Y));
    }

    [Fact]
    public void MonsterPoints_WanderAreaIsFreeOutsideExitsAndTheArrivalsInterest()
    {
        var map = Load(Granjas);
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
