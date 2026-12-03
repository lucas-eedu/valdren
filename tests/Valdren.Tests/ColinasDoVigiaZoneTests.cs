using System.Text.Json;
using Valdren.Shared.World;
using Valdren.ZoneGen;

namespace Valdren.Tests;

/// <summary>
/// As Colinas do Vigia geradas pelo gerador v2 (issue #149), com a configuração
/// de <c>data/geracao/zonas/colinas-do-vigia.json</c> e os carimbos
/// <c>torre-ruina</c> e <c>rastros-culto</c> (os dois com <c>sobrePlato</c>) e
/// <c>toca-lobos</c> de <c>tools/carimbos/</c>. As posições são provisórias
/// (ver <c>docs/design/2026-12-03-valores-provisorios-colinas-do-vigia-v2.md</c>);
/// os testes conferem as regras e leem as posições da zona e da configuração.
/// </summary>
public class ColinasDoVigiaZoneTests
{
    private const string Colinas = "colinas-do-vigia";
    private const string Vau = "vau-do-tharn";
    private const string Granjas = "granjas-queimadas";
    private const string Orla = "orla-da-mata";

    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

    private static readonly Lazy<GeneratedZone> Generated = new(() =>
    {
        var repo = RepositoryRoot();
        var inputs = ZoneGenCli.Load(repo, ConfigPath(), Path.Combine(repo, "tools", "carimbos"));
        return TerrainGenerator.Generate(inputs);
    });

    private static ZoneMap Load() => VilaDeTharnZoneTests.LoadCombined(Colinas);

    private static string ConfigPath() => Path.Combine(RepositoryRoot(), "data", "geracao", "zonas", Colinas + ".json");

    private static JsonDocument Config() => JsonDocument.Parse(File.ReadAllText(ConfigPath()));

    private static JsonDocument ColinasJson() => JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir, "zones", Colinas + ".tmj")));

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

    /// <summary>Retângulo de um carimbo citado na configuração (canto e tamanho lido do arquivo do carimbo).</summary>
    private static (int X, int Y, int Width, int Height) StampRect(string name)
    {
        using var config = Config();
        var item = config.RootElement.GetProperty("carimbos").EnumerateArray()
            .Single(c => c.GetProperty("arquivo").GetString() == name);
        using var stamp = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "tools", "carimbos", name + ".tmj")));
        return (
            item.GetProperty("x").GetInt32(),
            item.GetProperty("y").GetInt32(),
            stamp.RootElement.GetProperty("width").GetInt32(),
            stamp.RootElement.GetProperty("height").GetInt32());
    }

    private static (int X, int Y, int Width, int Height) Tower() => StampRect("torre-ruina");

    private static (int X, int Y, int Width, int Height) Tracks() => StampRect("rastros-culto");

    private static (int X, int Y, int Width, int Height) Den() => StampRect("toca-lobos");

    /// <summary>Retângulos nominais dos platôs da configuração, na ordem do arquivo.</summary>
    private static (int X, int Y, int Width, int Height)[] PlateauRects()
    {
        using var config = Config();
        return config.RootElement.GetProperty("platos").EnumerateArray()
            .Select(p => p.GetProperty("retangulo"))
            .Select(r => (
                r.GetProperty("x").GetInt32(),
                r.GetProperty("y").GetInt32(),
                r.GetProperty("largura").GetInt32(),
                r.GetProperty("altura").GetInt32()))
            .ToArray();
    }

    private static bool InRect((int X, int Y, int Width, int Height) r, int x, int y, int margin = 0) =>
        x >= r.X - margin && x < r.X + r.Width + margin && y >= r.Y - margin && y < r.Y + r.Height + margin;

    private static int ChebyshevToRect(int x, int y, int rx, int ry, int rw, int rh)
    {
        var dx = Math.Max(Math.Max(rx - x, 0), x - (rx + rw - 1));
        var dy = Math.Max(Math.Max(ry - y, 0), y - (ry + rh - 1));
        return Math.Max(dx, dy);
    }

    private static int ChebyshevToExit(int x, int y, ZoneExit e) => ChebyshevToRect(x, y, e.X, e.Y, e.Width, e.Height);

    private static int ChebyshevBetween((int X, int Y, int Width, int Height) a, (int X, int Y, int Width, int Height) b)
    {
        var dx = Math.Max(Math.Max(b.X - (a.X + a.Width - 1), 0), a.X - (b.X + b.Width - 1));
        var dy = Math.Max(Math.Max(b.Y - (a.Y + a.Height - 1), 0), a.Y - (b.Y + b.Height - 1));
        return Math.Max(dx, dy);
    }

    /// <summary>As três chegadas nas Colinas: do Vau, das Granjas e da Orla, lidas das saídas das zonas vizinhas.</summary>
    private static (int X, int Y)[] Arrivals() =>
        new[] { Vau, Granjas, Orla }
            .Select(z => Assert.Single(VilaDeTharnZoneTests.LoadCombined(z).Exits, e => e.DestinationZone == Colinas))
            .Select(e => (e.DestinationX, e.DestinationY))
            .ToArray();

    /// <summary>Células do platô ligadas (vizinhança de 8) à célula dada: o platô inteiro em que ela está.</summary>
    private static bool[,] PlateauComponent(GeneratedZone zone, int sx, int sy)
    {
        Assert.True(zone.Plateau[sx, sy], $"Tile ({sx}, {sy}) fora do platô.");
        var seen = new bool[zone.Height, zone.Width];
        var queue = new Queue<(int X, int Y)>();
        seen[sy, sx] = true;
        queue.Enqueue((sx, sy));
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    var nx = x + dx;
                    var ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= zone.Width || ny >= zone.Height || seen[ny, nx] || !zone.Plateau[nx, ny])
                    {
                        continue;
                    }

                    seen[ny, nx] = true;
                    queue.Enqueue((nx, ny));
                }
            }
        }

        return seen;
    }

    /// <summary>Topo do platô da torre: o componente do platô que contém o local da torre, fora da borda.</summary>
    private static Func<int, int, bool> TowerPlateauTop()
    {
        var zone = Generated.Value;
        var tower = Tower();
        var component = PlateauComponent(zone, tower.X + 4, tower.Y + 4);
        return (x, y) => x >= 0 && y >= 0 && x < zone.Width && y < zone.Height && component[y, x] && !zone.PlateauRing[x, y];
    }

    /// <summary>
    /// Tiles alcançáveis a partir de um tile livre, andando em 8 direções com a
    /// regra de canto do servidor (<see cref="TilePathfinder.CanStep"/>); os tiles
    /// em que <paramref name="extraBlocked"/> é verdadeiro contam como bloqueados.
    /// </summary>
    private static bool[,] Reachable(ZoneGrid grid, int startX, int startY, Func<int, int, bool>? extraBlocked = null)
    {
        Assert.False(grid.IsBlocked(startX, startY), $"Origem ({startX}, {startY}) bloqueada.");

        bool IsPassable(int x, int y) =>
            x >= 0 && y >= 0 && x < grid.Width && y < grid.Height && !grid.IsBlocked(x, y) && !(extraBlocked?.Invoke(x, y) ?? false);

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

    [Fact]
    public void Colinas_Has96x96Tiles_IsNotSafe_AndComesFromGeneratorV2()
    {
        var map = Load();
        Assert.Equal((96, 96), (map.Grid.Width, map.Grid.Height));
        Assert.False(map.IsSafe);

        using var document = ColinasJson();
        using var config = Config();
        var root = document.RootElement;
        Assert.Equal("v2", Property(root, "gerador"));
        Assert.Equal("True", Property(root, "provisorio"));
        Assert.Equal(config.RootElement.GetProperty("semente").GetInt32().ToString(System.Globalization.CultureInfo.InvariantCulture), Property(root, "semente"));
        Assert.Null(Property(root, "segura"));
        Assert.Null(Property(root, "ajustada_a_mao"));
        Assert.DoesNotContain("lpc-fazenda", root.GetProperty("tilesets").ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Config_IsProvisional_NotSafe_WithoutRivers_AndCitesTheThreeStampsWithoutFarmTileset()
    {
        using var config = Config();
        var root = config.RootElement;
        Assert.True(root.GetProperty("provisorio").GetBoolean());
        Assert.False(root.TryGetProperty("segura", out _));
        Assert.False(root.TryGetProperty("rios", out _));

        var stamps = root.GetProperty("carimbos").EnumerateArray().ToArray();
        Assert.Equal(
            new[] { "torre-ruina", "rastros-culto", "toca-lobos" },
            stamps.Select(s => s.GetProperty("arquivo").GetString()).ToArray());
        Assert.True(stamps[0].GetProperty("sobrePlato").GetBoolean());
        Assert.True(stamps[1].GetProperty("sobrePlato").GetBoolean());
        Assert.False(stamps[2].TryGetProperty("sobrePlato", out _));

        foreach (var stamp in stamps)
        {
            var file = Path.Combine(RepositoryRoot(), "tools", "carimbos", stamp.GetProperty("arquivo").GetString() + ".tmj");
            Assert.DoesNotContain("lpc-fazenda", File.ReadAllText(file), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Relief_HasAtLeastFourPlateaus_WithBlockedEdgeAndARampEach()
    {
        var map = Load();
        var zone = Generated.Value;
        var rects = PlateauRects();
        Assert.True(rects.Length >= 4, $"Só {rects.Length} platôs na configuração.");

        // A borda fora das rampas é bloqueada na zona carregada.
        var blockedEdge = 0;
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                if (zone.PlateauRing[x, y] && !zone.Ramps[x, y])
                {
                    Assert.True(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) da borda do platô livre.");
                    blockedEdge++;
                }
            }
        }

        Assert.True(blockedEdge > 0, "Nenhuma borda de platô bloqueada.");

        // Cada platô tem topo e pelo menos uma rampa encostada nele.
        foreach (var rect in rects)
        {
            Assert.Contains(
                Enumerable.Range(rect.Y, rect.Height).SelectMany(y => Enumerable.Range(rect.X, rect.Width).Select(x => (x, y))),
                c => zone.Plateau[c.x, c.y] && !zone.PlateauRing[c.x, c.y]);
            Assert.Contains(
                Enumerable.Range(rect.Y - 3, rect.Height + 6).SelectMany(y => Enumerable.Range(rect.X - 3, rect.Width + 6).Select(x => (x, y))),
                c => c.x >= 0 && c.y >= 0 && c.x < zone.Width && c.y < zone.Height && zone.Ramps[c.x, c.y] && zone.PlateauRing[c.x, c.y]);
        }
    }

    [Fact]
    public void Tower_SitsWholeOnTopOfTheMainPlateau_WithTheAct3PointsInside_AndTheMarkedStonesBlocked()
    {
        var map = Load();
        var zone = Generated.Value;
        var tower = Tower();
        Assert.Equal((10, 9), (tower.Width, tower.Height));

        // Retângulo mais 1 tile: tudo topo de platô, nenhuma célula na borda.
        for (var y = tower.Y - 1; y <= tower.Y + tower.Height; y++)
        {
            for (var x = tower.X - 1; x <= tower.X + tower.Width; x++)
            {
                Assert.True(zone.Plateau[x, y], $"Tile ({x}, {y}) da torre fora do platô.");
                Assert.False(zone.PlateauRing[x, y], $"Tile ({x}, {y}) da torre na borda do platô.");
            }
        }

        // O platô principal é o primeiro da configuração.
        Assert.True(InRect(PlateauRects()[0], tower.X, tower.Y) && InRect(PlateauRects()[0], tower.X + tower.Width - 1, tower.Y + tower.Height - 1));

        var local = Assert.Single(map.Points, p => p.Type == ZonePointType.Local && p.Id == "torre-de-vigia");
        var sign = Assert.Single(map.Points, p => p.Type == ZonePointType.Gather && p.Id == "sinal-do-culto");
        foreach (var point in new[] { local, sign })
        {
            Assert.True(InRect(tower, point.X, point.Y), $"Ponto '{point.Id}' fora do carimbo da torre.");
            Assert.False(map.Grid.IsBlocked(point.X, point.Y), $"Ponto '{point.Id}' em tile bloqueado.");
        }

        // As pedras marcadas do carimbo, nas células (3, 7) e (6, 7), bloqueiam.
        Assert.True(map.Grid.IsBlocked(tower.X + 3, tower.Y + 7), "Pedra marcada (3, 7) livre.");
        Assert.True(map.Grid.IsBlocked(tower.X + 6, tower.Y + 7), "Pedra marcada (6, 7) livre.");
    }

    [Fact]
    public void Tower_IsReachableFromTheVauArrival_OnlyThroughTheRampsOfTheMainPlateau()
    {
        var map = Load();
        var zone = Generated.Value;
        var main = PlateauRects()[0];
        var local = Assert.Single(map.Points, p => p.Type == ZonePointType.Local && p.Id == "torre-de-vigia");
        var (vx, vy) = Arrivals()[0];

        bool MainRamp(int x, int y) => InRect(main, x, y, margin: 3) && zone.Ramps[x, y];

        var withRamps = Reachable(map.Grid, vx, vy);
        Assert.True(withRamps[local.Y, local.X], "Com as rampas, o local da torre fica fora de alcance.");

        var withoutRamps = Reachable(map.Grid, vx, vy, MainRamp);
        Assert.False(withoutRamps[local.Y, local.X], "Sem as rampas do platô principal, o local da torre ainda é alcançável.");
    }

    [Fact]
    public void CultTracks_AreOnTheTowerPlateau_NearTheTower_WithTheAcolytesOnTop()
    {
        var map = Load();
        var zone = Generated.Value;
        var tower = Tower();
        var tracks = Tracks();
        Assert.InRange(ChebyshevBetween(tower, tracks), 0, 12);

        var top = TowerPlateauTop();
        for (var y = tracks.Y - 1; y <= tracks.Y + tracks.Height; y++)
        {
            for (var x = tracks.X - 1; x <= tracks.X + tracks.Width; x++)
            {
                Assert.True(top(x, y), $"Tile ({x}, {y}) dos rastros fora do topo do platô da torre.");
            }
        }

        var acolytes = map.Points.Where(p => p.Type == ZonePointType.Monster && p.Id == "acolito-do-culto").ToArray();
        Assert.Equal(3, acolytes.Length);
        Assert.All(acolytes, p => Assert.True(top(p.X, p.Y), $"Acólitos em ({p.X}, {p.Y}) fora do topo do platô da torre."));
        Assert.True(zone.Plateau[tracks.X, tracks.Y]);
    }

    [Fact]
    public void WolfDen_IsOffThePlateaus_BetweenTwoOfThem_WithWolvesNearby()
    {
        var map = Load();
        var zone = Generated.Value;
        var den = Den();

        for (var y = den.Y - 1; y <= den.Y + den.Height; y++)
        {
            for (var x = den.X - 1; x <= den.X + den.Width; x++)
            {
                Assert.False(zone.Plateau[x, y], $"Tile ({x}, {y}) da toca em cima de platô.");
            }
        }

        // Borda de platô a até 6 tiles em pelo menos dois lados (opostos ou em canto).
        var sides = new HashSet<string>();
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                if (!zone.PlateauRing[x, y] || ChebyshevToRect(x, y, den.X, den.Y, den.Width, den.Height) > 6)
                {
                    continue;
                }

                if (x < den.X)
                {
                    sides.Add("oeste");
                }

                if (x >= den.X + den.Width)
                {
                    sides.Add("leste");
                }

                if (y < den.Y)
                {
                    sides.Add("norte");
                }

                if (y >= den.Y + den.Height)
                {
                    sides.Add("sul");
                }
            }
        }

        Assert.True(sides.Count >= 2, $"Borda de platô perto da toca só em: {string.Join(", ", sides)}.");

        Assert.Contains(
            map.Points,
            p => p.Type == ZonePointType.Monster && p.Id == "lobo-das-colinas"
                && ChebyshevToRect(p.X, p.Y, den.X, den.Y, den.Width, den.Height) <= 10);
    }

    [Fact]
    public void KeepsTheThreeExitsWithTheirNamesAndDestinations_NoneReserved()
    {
        using var document = ColinasJson();
        var exits = document.RootElement.GetProperty("layers").EnumerateArray()
            .Single(l => l.GetProperty("name").GetString() == TmjZoneReader.ExitsLayer)
            .GetProperty("objects").EnumerateArray()
            .Select(o => (o.GetProperty("name").GetString(), Property(o, "destino_zona")))
            .ToArray();

        Assert.Equal(
            new (string?, string?)[] { ("saida_sul", Vau), ("saida_granjas", Granjas), ("saida_orla", Orla) },
            exits);
        Assert.All(TharnDraftZonesTests.ReservedByDestination(Colinas), pair => Assert.False(pair.Value, pair.Key));

        // As saídas chegam no Vau e nas Granjas nos mesmos tiles de antes da #149;
        // a da Orla, na chegada da Orla do gerador v2 (#151), lida da configuração.
        var map = Load();
        using var config = Config();
        var toOrla = config.RootElement.GetProperty("saidas").EnumerateArray()
            .Single(s => s.GetProperty("nome").GetString() == "saida_orla");
        Assert.Equal(
            new[] { (Vau, 15, 4), (Granjas, 4, 80), (Orla, toOrla.GetProperty("destino_x").GetInt32(), toOrla.GetProperty("destino_y").GetInt32()) },
            map.Exits.Select(e => (e.DestinationZone, e.DestinationX, e.DestinationY)).ToArray());

        foreach (var exit in map.Exits)
        {
            Assert.True(
                exit.X == 0 || exit.Y == 0 || exit.X + exit.Width == map.Grid.Width || exit.Y + exit.Height == map.Grid.Height,
                $"Saída para '{exit.DestinationZone}' fora da borda.");
        }
    }

    [Fact]
    public void HasTheElevenMonsterPoints_WithTheSameNamesIdsQuantitiesRadiiAndLevels()
    {
        using var document = ColinasJson();
        var names = document.RootElement.GetProperty("layers").EnumerateArray()
            .Single(l => l.GetProperty("name").GetString() == TmjZoneReader.PointsLayer)
            .GetProperty("objects").EnumerateArray()
            .Where(o => Property(o, "tipo") == "monstro")
            .Select(o => o.GetProperty("name").GetString())
            .ToArray();
        var points = Load().Points.Where(p => p.Type == ZonePointType.Monster)
            .Select(p => (p.Id, p.Quantity, p.Radius, p.Level))
            .ToArray();

        Assert.Equal(
            new[]
            {
                "lobos_sul_oeste", "lobos_sul_centro", "lobos_sudeste", "lobos_meio_norte", "lobos_meio_leste",
                "lobos_norte_oeste", "lobos_norte_centro", "lobos_nordeste", "acolitos_torre_leste", "acolitos_torre_sul",
                "acolito_torre_norte",
            },
            names);
        Assert.Equal(
            new (string?, int, int, int?)[]
            {
                ("lobo-das-colinas", 3, 3, 5),
                ("lobo-das-colinas", 3, 3, 5),
                ("lobo-das-colinas", 3, 3, 6),
                ("lobo-das-colinas", 4, 3, 6),
                ("lobo-das-colinas", 4, 3, 6),
                ("lobo-das-colinas", 4, 3, 7),
                ("lobo-das-colinas", 3, 3, 7),
                ("lobo-das-colinas", 3, 3, 7),
                ("acolito-do-culto", 2, 2, 7),
                ("acolito-do-culto", 2, 2, 7),
                ("acolito-do-culto", 1, 1, 7),
            },
            points);
    }

    [Fact]
    public void HasTheQuestPoints_AndNoEntryRespawnOrNpc()
    {
        using var document = ColinasJson();
        var names = document.RootElement.GetProperty("layers").EnumerateArray()
            .Single(l => l.GetProperty("name").GetString() == TmjZoneReader.PointsLayer)
            .GetProperty("objects").EnumerateArray()
            .Where(o => Property(o, "tipo") != "monstro")
            .Select(o => o.GetProperty("name").GetString())
            .ToArray();
        Assert.Equal(new[] { "insignia_rampa_sul", "local_torre", "sinal_torre" }, names);

        var map = Load();
        Assert.Equal(
            new (ZonePointType, string?, int, int)[]
            {
                (ZonePointType.Gather, "insignia-do-vigia", 0, 30),
                (ZonePointType.Local, "torre-de-vigia", 3, 0),
                (ZonePointType.Gather, "sinal-do-culto", 0, 30),
            },
            map.Points.Where(p => p.Type is ZonePointType.Local or ZonePointType.Gather)
                .Select(p => (p.Type, p.Id, p.Radius, p.RespawnSeconds)).ToArray());
        Assert.DoesNotContain(map.Points, p => p.Type is ZonePointType.Entry or ZonePointType.Respawn or ZonePointType.Npc);
    }

    [Fact]
    public void Points_AreFreeOutsideExits_AndReachableFromEveryArrival()
    {
        var map = Load();
        var arrivals = Arrivals();
        var reachables = arrivals.Select(a => Reachable(map.Grid, a.X, a.Y)).ToArray();

        foreach (var p in map.Points)
        {
            Assert.False(map.Grid.IsBlocked(p.X, p.Y), $"Ponto '{p.Id}' em ({p.X}, {p.Y}) bloqueado.");
            Assert.All(map.Exits, e => Assert.True(ChebyshevToExit(p.X, p.Y, e) >= 1, $"Ponto '{p.Id}' em ({p.X}, {p.Y}) dentro de saída."));
            for (var i = 0; i < arrivals.Length; i++)
            {
                Assert.True(reachables[i][p.Y, p.X], $"Ponto '{p.Id}' em ({p.X}, {p.Y}) fora de alcance da chegada {arrivals[i]}.");
            }
        }
    }

    [Fact]
    public void MonsterPoints_SpawnAreaIsFree_WanderAreaStaysInsideOutsideExitsAndTheArrivalsInterest()
    {
        var map = Load();
        var wanderExtra = new Valdren.Server.World.MonsterAiOptions().WanderExtraRadiusTiles;
        var sectors = new Valdren.Server.World.SectorGrid(map.Grid.Width, map.Grid.Height, Valdren.Server.World.ZoneOptions.DefaultSectorSize);
        var arrivals = Arrivals();

        foreach (var point in map.Points.Where(p => p.Type == ZonePointType.Monster))
        {
            for (var y = point.Y - point.Radius; y <= point.Y + point.Radius; y++)
            {
                for (var x = point.X - point.Radius; x <= point.X + point.Radius; x++)
                {
                    Assert.InRange(x, 0, map.Grid.Width - 1);
                    Assert.InRange(y, 0, map.Grid.Height - 1);
                    Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do surgimento de '{point.Id}' em ({point.X}, {point.Y}) bloqueado.");
                }
            }

            var reach = point.Radius + wanderExtra;
            for (var y = point.Y - reach; y <= point.Y + reach; y++)
            {
                for (var x = point.X - reach; x <= point.X + reach; x++)
                {
                    Assert.InRange(x, 0, map.Grid.Width - 1);
                    Assert.InRange(y, 0, map.Grid.Height - 1);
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

    [Fact]
    public void MonsterPoints_FollowTheRegionLayout()
    {
        var map = Load();
        var top = TowerPlateauTop();

        Assert.All(map.Points.Where(p => p.Type == ZonePointType.Monster), p =>
        {
            Assert.True(TestGameData.Real.TryGetMonster(p.Id, out var monster), $"Id '{p.Id}' fora de data/monsters.json.");
            Assert.NotNull(p.Level);
            Assert.InRange(p.Level!.Value, 5, 7);
            Assert.InRange(p.Level!.Value, monster.MinLevel, monster.MaxLevel);

            switch (p.Id)
            {
                case "lobo-das-colinas":
                    Assert.False(top(p.X, p.Y), $"Lobos em ({p.X}, {p.Y}) no topo do platô da torre.");
                    break;
                case "acolito-do-culto":
                    Assert.Equal(7, p.Level!.Value);
                    break;
                default:
                    Assert.Fail($"Monstro '{p.Id}' fora dos monstros das Colinas.");
                    break;
            }
        });
    }

    /// <summary>
    /// O <c>QuestWalkthrough.WalkIntoLocal</c> chega a raio + 1 tiles ao sul do
    /// <c>local</c> da torre e anda para o norte pela coluna dele; a coleta do
    /// sinal e a da insígnia têm um vizinho livre para o personagem parar.
    /// </summary>
    [Fact]
    public void Act3Route_ColumnSouthOfTheTowerLocalIsFree_AndGatherPointsHaveAFreeNeighbour()
    {
        var map = Load();
        var local = Assert.Single(map.Points, p => p.Type == ZonePointType.Local && p.Id == "torre-de-vigia");
        for (var y = local.Y; y <= local.Y + local.Radius + 1; y++)
        {
            Assert.False(map.Grid.IsBlocked(local.X, y), $"Tile ({local.X}, {y}) da coluna do local da torre bloqueado.");
        }

        foreach (var id in new[] { "sinal-do-culto", "insignia-do-vigia" })
        {
            var point = Assert.Single(map.Points, p => p.Type == ZonePointType.Gather && p.Id == id);
            Assert.Contains(
                new[] { (1, 0), (-1, 0), (0, 1), (0, -1) },
                d => !map.Grid.IsBlocked(point.X + d.Item1, point.Y + d.Item2));
        }
    }

    [Fact]
    public void Arrivals_AreFreeTilesAtLeastTwoTilesFromEveryExit_InFrontOfTheWayBack()
    {
        var map = Load();
        var backs = new[] { Vau, Granjas, Orla };
        var arrivals = Arrivals();

        for (var i = 0; i < arrivals.Length; i++)
        {
            var (x, y) = arrivals[i];
            Assert.False(map.Grid.IsBlocked(x, y), $"Chegada ({x}, {y}) bloqueada.");
            Assert.All(map.Exits, e => Assert.True(ChebyshevToExit(x, y, e) >= 2, $"Chegada ({x}, {y}) perto da saída para '{e.DestinationZone}'."));

            var back = Assert.Single(map.Exits, e => e.DestinationZone == backs[i]);
            Assert.InRange(ChebyshevToExit(x, y, back), 2, 4);
            Assert.True(TouchesExit(Reachable(map.Grid, x, y), back), $"Da chegada ({x}, {y}) não se volta pela saída para '{backs[i]}'.");
        }
    }
}
