using System.Text.Json;
using Valdren.Shared.World;
using Valdren.ZoneGen;

namespace Valdren.Tests;

/// <summary>
/// O Vau do Tharn gerado pelo gerador v2 (issue #148), com a configuração de
/// <c>data/geracao/zonas/vau-do-tharn.json</c> e os carimbos
/// <c>ponte-quebrada</c> (sobre a água) e <c>acampamento-brask</c> de
/// <c>tools/carimbos/</c>. As posições são provisórias (ver
/// <c>docs/design/2026-12-03-valores-provisorios-vau-do-tharn-v2.md</c>); os
/// testes conferem as regras e leem as posições da configuração.
/// </summary>
public class VauDoTharnZoneTests
{
    private const string Vau = "vau-do-tharn";
    private const string Pastos = "pastos-do-moinho";
    private const string Colinas = "colinas-do-vigia";
    private const string Granjas = "granjas-queimadas";

    /// <summary>Distância até a linha do rio abaixo da qual o leito é sempre água (fora das travessias).</summary>
    private const double RiverCore = 3.0;

    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

    private static readonly Lazy<GeneratedZone> Generated = new(() =>
    {
        var repo = RepositoryRoot();
        var inputs = ZoneGenCli.Load(repo, ConfigPath(), Path.Combine(repo, "tools", "carimbos"));
        return TerrainGenerator.Generate(inputs);
    });

    private static ZoneMap Load() => VilaDeTharnZoneTests.LoadCombined(Vau);

    private static string ConfigPath() => Path.Combine(RepositoryRoot(), "data", "geracao", "zonas", Vau + ".json");

    private static JsonDocument Config() => JsonDocument.Parse(File.ReadAllText(ConfigPath()));

    private static JsonDocument VauJson() => JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir, "zones", Vau + ".tmj")));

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

    private static (int X, int Y, int Width, int Height) Bridge() => StampRect("ponte-quebrada");

    private static (int X, int Y, int Width, int Height) Camp() => StampRect("acampamento-brask");

    private static bool InRect((int X, int Y, int Width, int Height) r, int x, int y, int margin = 0) =>
        x >= r.X - margin && x < r.X + r.Width + margin && y >= r.Y - margin && y < r.Y + r.Height + margin;

    private static int ChebyshevToRect(int x, int y, int rx, int ry, int rw, int rh)
    {
        var dx = Math.Max(Math.Max(rx - x, 0), x - (rx + rw - 1));
        var dy = Math.Max(Math.Max(ry - y, 0), y - (ry + rh - 1));
        return Math.Max(dx, dy);
    }

    private static int ChebyshevToExit(int x, int y, ZoneExit e) => ChebyshevToRect(x, y, e.X, e.Y, e.Width, e.Height);

    /// <summary>Linha do rio e as duas travessias (o vau raso e o baixio), lidos da configuração.</summary>
    private static (List<(double X, double Y)> Line, (int X, int Y) Ford, (int X, int Y) Shallows) River()
    {
        using var config = Config();
        var river = Assert.Single(config.RootElement.GetProperty("rios").EnumerateArray());
        var line = river.GetProperty("pontos").EnumerateArray()
            .Select(p => (p[0].GetDouble(), p[1].GetDouble()))
            .ToList();
        var crossings = river.GetProperty("travessias").EnumerateArray()
            .Select(c => ((int)c.GetProperty("ponto")[0].GetDouble(), (int)c.GetProperty("ponto")[1].GetDouble()))
            .ToArray();
        Assert.Equal(2, crossings.Length);
        return (line, crossings[0], crossings[1]);
    }

    private static double DistanceToLine(List<(double X, double Y)> line, int x, int y)
    {
        var px = x + 0.5;
        var py = y + 0.5;
        var best = double.MaxValue;
        for (var i = 1; i < line.Count; i++)
        {
            var (ax, ay) = line[i - 1];
            var dx = line[i].X - ax;
            var dy = line[i].Y - ay;
            var lengthSq = (dx * dx) + (dy * dy);
            var t = lengthSq <= 0 ? 0 : Math.Clamp((((px - ax) * dx) + ((py - ay) * dy)) / lengthSq, 0, 1);
            var qx = ax + (t * dx) - px;
            var qy = ay + (t * dy) - py;
            best = Math.Min(best, Math.Sqrt((qx * qx) + (qy * qy)));
        }

        return best;
    }

    /// <summary>
    /// Tiles livres do leito do rio (a menos de <see cref="RiverCore"/> da
    /// linha) a até <paramref name="box"/> tiles da travessia: fechar esses
    /// tiles fecha a travessia.
    /// </summary>
    private static Func<int, int, bool> CrossingCells(ZoneMap map, (int X, int Y) crossing, int box)
    {
        var (line, _, _) = River();
        var cells = new HashSet<(int, int)>();
        for (var y = crossing.Y - box; y <= crossing.Y + box; y++)
        {
            for (var x = crossing.X - box; x <= crossing.X + box; x++)
            {
                if (x >= 0 && y >= 0 && x < map.Grid.Width && y < map.Grid.Height
                    && !map.Grid.IsBlocked(x, y) && DistanceToLine(line, x, y) < RiverCore)
                {
                    cells.Add((x, y));
                }
            }
        }

        return (x, y) => cells.Contains((x, y));
    }

    private static Func<int, int, bool> Ford(ZoneMap map) => CrossingCells(map, River().Ford, 9);

    private static Func<int, int, bool> Shallows(ZoneMap map) => CrossingCells(map, River().Shallows, 6);

    private static (int X, int Y) PastosArrival()
    {
        var exit = Assert.Single(VilaDeTharnZoneTests.LoadCombined(Pastos).Exits, e => e.DestinationZone == Vau);
        return (exit.DestinationX, exit.DestinationY);
    }

    /// <summary>As três chegadas no Vau: dos Pastos, das Colinas e das Granjas.</summary>
    private static (int X, int Y)[] Arrivals() =>
        new[] { Pastos, Colinas, Granjas }
            .Select(z => Assert.Single(VilaDeTharnZoneTests.LoadCombined(z).Exits, e => e.DestinationZone == Vau))
            .Select(e => (e.DestinationX, e.DestinationY))
            .ToArray();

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
    public void Vau_Has96x96Tiles_IsNotSafe_AndComesFromGeneratorV2()
    {
        var map = Load();
        Assert.Equal((96, 96), (map.Grid.Width, map.Grid.Height));
        Assert.False(map.IsSafe);

        using var document = VauJson();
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
    public void Config_IsProvisional_NotSafe_AndCitesTheTwoStampsWithoutFarmTileset()
    {
        using var config = Config();
        var root = config.RootElement;
        Assert.True(root.GetProperty("provisorio").GetBoolean());
        Assert.False(root.TryGetProperty("segura", out _));

        var stamps = root.GetProperty("carimbos").EnumerateArray().ToArray();
        Assert.Equal(
            new[] { "ponte-quebrada", "acampamento-brask" },
            stamps.Select(s => s.GetProperty("arquivo").GetString()).ToArray());
        Assert.True(stamps[0].GetProperty("sobreAgua").GetBoolean());
        Assert.False(stamps[1].TryGetProperty("sobreAgua", out _));

        foreach (var stamp in stamps)
        {
            var file = Path.Combine(RepositoryRoot(), "tools", "carimbos", stamp.GetProperty("arquivo").GetString() + ".tmj");
            Assert.DoesNotContain("lpc-fazenda", File.ReadAllText(file), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void River_SeparatesTheArrivalFromTheNorthExits_ExceptThroughTheFordOrTheShallows()
    {
        var map = Load();
        var (ax, ay) = PastosArrival();
        var ford = Ford(map);
        var shallows = Shallows(map);
        var north = map.Exits.Where(e => e.Y == 0).ToArray();
        Assert.Equal(2, north.Length);

        var neither = Reachable(map.Grid, ax, ay, (x, y) => ford(x, y) || shallows(x, y));
        var onlyFord = Reachable(map.Grid, ax, ay, shallows);
        var onlyShallows = Reachable(map.Grid, ax, ay, ford);

        foreach (var exit in north)
        {
            Assert.False(TouchesExit(neither, exit), $"Sem o vau e o baixio, a saída para '{exit.DestinationZone}' ainda é alcançável.");
            Assert.True(TouchesExit(onlyFord, exit), $"Só com o vau, a saída para '{exit.DestinationZone}' fica fora de alcance.");
            Assert.True(TouchesExit(onlyShallows, exit), $"Só com o baixio, a saída para '{exit.DestinationZone}' fica fora de alcance.");
        }

        // O rio vai de borda a borda: há água na primeira e na última coluna.
        var zone = Generated.Value;
        Assert.Contains(Enumerable.Range(0, zone.Height), y => zone.Water[0, y]);
        Assert.Contains(Enumerable.Range(0, zone.Height), y => zone.Water[zone.Width - 1, y]);
    }

    [Fact]
    public void Ford_IsSandWiderThanTheShallows_AndCarriesThePathFromSouthToColinas()
    {
        var map = Load();
        var zone = Generated.Value;
        var (_, fordPoint, shallowsPoint) = River();
        var ford = Ford(map);
        var shallows = Shallows(map);

        int Count(Func<int, int, bool> cells) =>
            Enumerable.Range(0, 96).SelectMany(y => Enumerable.Range(0, 96).Select(x => (x, y))).Count(c => cells(c.x, c.y));

        Assert.True(Count(ford) > Count(shallows), $"O vau ({Count(ford)} tiles) não é mais largo que o baixio ({Count(shallows)}).");
        Assert.Contains(
            Enumerable.Range(fordPoint.Y - 9, 19).SelectMany(y => Enumerable.Range(fordPoint.X - 9, 19).Select(x => (x, y))),
            c => ford(c.x, c.y) && zone.Sand[c.x, c.y]);
        Assert.Contains(
            Enumerable.Range(shallowsPoint.Y - 6, 13).SelectMany(y => Enumerable.Range(shallowsPoint.X - 6, 13).Select(x => (x, y))),
            c => shallows(c.x, c.y) && zone.Sand[c.x, c.y]);

        // O primeiro traçado da rede liga a saída das Colinas à saída sul (a semente da rede).
        using var config = Config();
        Assert.Equal("saida_sul", config.RootElement.GetProperty("saidas")[0].GetProperty("nome").GetString());
        Assert.Equal("saida_colinas", config.RootElement.GetProperty("saidas")[1].GetProperty("nome").GetString());
        Assert.Contains(zone.PathLines[0], c => ford(c.X, c.Y));
    }

    [Fact]
    public void BrokenBridge_SitsOverTheRiver_HasABlockedGap_AndOneReachableHead()
    {
        var map = Load();
        var zone = Generated.Value;
        var bridge = Bridge();
        Assert.Equal((8, 5), (bridge.Width, bridge.Height));

        // Água no anel de 1 tile, ao norte e ao sul, nas colunas do rio.
        var columns = Enumerable.Range(bridge.X, bridge.Width).ToArray();
        Assert.Contains(columns, x => zone.Water[x, bridge.Y - 1]);
        Assert.Contains(columns, x => zone.Water[x, bridge.Y + bridge.Height]);
        Assert.Contains(columns, x => zone.Water[x, bridge.Y + 2] || map.Grid.IsBlocked(x, bridge.Y + 2));

        // O vão do meio (colunas 3 e 4, fileiras 1 a 3) bloqueia.
        for (var y = bridge.Y + 1; y <= bridge.Y + 3; y++)
        {
            Assert.True(map.Grid.IsBlocked(bridge.X + 3, y), $"Tile ({bridge.X + 3}, {y}) do vão livre.");
            Assert.True(map.Grid.IsBlocked(bridge.X + 4, y), $"Tile ({bridge.X + 4}, {y}) do vão livre.");
        }

        var (ax, ay) = PastosArrival();
        var reachable = Reachable(map.Grid, ax, ay);
        var deck = new List<(int X, int Y)>();
        for (var y = bridge.Y + 1; y <= bridge.Y + 3; y++)
        {
            foreach (var dx in new[] { 0, 1, 2, 5, 6, 7 })
            {
                deck.Add((bridge.X + dx, y));
            }
        }

        Assert.Contains(deck, c => !map.Grid.IsBlocked(c.X, c.Y) && reachable[c.Y, c.X]);
    }

    [Fact]
    public void Camp_IsNorthOfTheRiver_GateOpensSouthNearThePath_AndBothFiresLight()
    {
        var map = Load();
        var zone = Generated.Value;
        var camp = Camp();
        Assert.Equal((16, 13), (camp.Width, camp.Height));

        // Margem norte: alcançável da chegada das Colinas sem nenhuma travessia.
        var ford = Ford(map);
        var shallows = Shallows(map);
        var colinasArrival = Arrivals()[1];
        var north = Reachable(map.Grid, colinasArrival.X, colinasArrival.Y, (x, y) => ford(x, y) || shallows(x, y));
        var brask = Assert.Single(map.Points, p => p.Id == "brask-o-meio-nome");
        Assert.True(north[brask.Y, brask.X], "O Brask não fica na margem norte.");

        // Portão sul (colunas 6 a 9 da última fileira) livre, com o tile de fora livre.
        var gate = Enumerable.Range(camp.X + 6, 4).ToArray();
        Assert.All(gate, x => Assert.False(map.Grid.IsBlocked(x, camp.Y + camp.Height - 1), $"Tile ({x}) do portão bloqueado."));
        Assert.Contains(gate, x => !map.Grid.IsBlocked(x, camp.Y + camp.Height));
        var gateX = camp.X + 7;
        var gateY = camp.Y + camp.Height;

        // Ao sul do portão, a até 10 tiles, passa o caminho que leva ao local do acampamento.
        Assert.Contains(
            Enumerable.Range(gateY, 11).SelectMany(y => Enumerable.Range(gateX - 10, 21).Select(x => (x, y))),
            c => zone.PathMask[c.x, c.y]);

        // As duas fogueiras viram luz.
        var mapPath = ZoneAssets.ZoneResourcePath(Vau);
        var raw = TmjZoneReader.ReadFile(Path.Combine(DataDir, "zones", Vau + ".tmj"));
        var tilesets = ZoneTilesetLoader.LoadAll(
            raw,
            mapPath,
            logical => File.ReadAllText(Path.Combine([DataDir, .. logical.Split('/').Skip(1)])));
        var lights = ZoneLights.Collect(raw, tilesets, mapPath);
        var inCamp = lights.Count(l => InRect(camp, (int)(l.X / TmjZoneReader.TileSize), (int)(l.Y / TmjZoneReader.TileSize)));
        Assert.True(inCamp >= 2, $"Só {inCamp} luz(es) dentro do acampamento.");
    }

    [Fact]
    public void Brask_IsInTheCampOnAFreeTile_AndHisChaseSquareStaysInsideTheCamp()
    {
        var map = Load();
        var camp = Camp();
        var brask = Assert.Single(map.Points, p => p.Id == "brask-o-meio-nome");
        Assert.Equal((1, 0, 5), (brask.Quantity, brask.Radius, brask.Level!.Value));
        Assert.True(InRect(camp, brask.X, brask.Y), "O Brask fora do acampamento.");
        Assert.False(map.Grid.IsBlocked(brask.X, brask.Y));

        Assert.True(TestGameData.Real.TryGetMonster("brask-o-meio-nome", out var data));
        var chase = data.ChaseRadiusTiles;
        var square = Reachable(
            map.Grid,
            brask.X,
            brask.Y,
            (x, y) => TileDistance.Chebyshev(x, y, brask.X, brask.Y) > chase);

        for (var y = 0; y < map.Grid.Height; y++)
        {
            for (var x = 0; x < map.Grid.Width; x++)
            {
                if (square[y, x])
                {
                    Assert.True(InRect(camp, x, y), $"Tile ({x}, {y}) da perseguição do Brask fora do acampamento.");
                }
            }
        }
    }

    [Fact]
    public void KeepsTheThreeExitsWithTheirNamesAndDestinations_NoneReserved()
    {
        using var document = VauJson();
        var exits = document.RootElement.GetProperty("layers").EnumerateArray()
            .Single(l => l.GetProperty("name").GetString() == TmjZoneReader.ExitsLayer)
            .GetProperty("objects").EnumerateArray()
            .Select(o => (o.GetProperty("name").GetString(), Property(o, "destino_zona")))
            .ToArray();

        Assert.Equal(
            new (string?, string?)[] { ("saida_sul", Pastos), ("saida_colinas", Colinas), ("saida_granjas", Granjas) },
            exits);
        Assert.All(TharnDraftZonesTests.ReservedByDestination(Vau), pair => Assert.False(pair.Value, pair.Key));

        var map = Load();
        var toPastos = Assert.Single(map.Exits, e => e.DestinationZone == Pastos);
        Assert.Equal((79, 4), (toPastos.DestinationX, toPastos.DestinationY));
    }

    [Fact]
    public void HasTheFourteenMonsterPoints_WithTheSameIdsQuantitiesRadiiAndLevels()
    {
        using var document = VauJson();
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
                "javalis_vau_sul", "javalis_ponte_sul", "javalis_vau_norte", "javalis_ponte_norte", "saqueadores_portao",
                "arqueiro_portao", "saqueadores_oeste", "saqueadores_leste", "saqueadores_norte", "arqueiros_norte",
                "arqueiros_dentro_oeste", "arqueiros_dentro_leste", "saqueadores_dentro", "brask",
            },
            names);
        Assert.Equal(
            new (string?, int, int, int?)[]
            {
                ("javali-do-campo", 2, 3, 3),
                ("javali-do-campo", 2, 3, 3),
                ("javali-do-campo", 2, 3, 4),
                ("javali-do-campo", 2, 3, 4),
                ("saqueador", 3, 2, 4),
                ("saqueador-arqueiro", 1, 1, 4),
                ("saqueador", 2, 2, 4),
                ("saqueador", 3, 2, 5),
                ("saqueador", 2, 2, 5),
                ("saqueador-arqueiro", 2, 2, 5),
                ("saqueador-arqueiro", 2, 2, 5),
                ("saqueador-arqueiro", 2, 2, 5),
                ("saqueador", 3, 2, 5),
                ("brask-o-meio-nome", 1, 0, 5),
            },
            points);
    }

    [Fact]
    public void HasTheQuestPoints_AndNoEntryRespawnOrNpc()
    {
        var map = Load();
        var points = map.Points.Where(p => p.Type is ZonePointType.Local or ZonePointType.Gather).ToArray();

        Assert.Equal(
            new (ZonePointType, string?, int, int)[]
            {
                (ZonePointType.Local, "ponte-do-tharn", 2, 0),
                (ZonePointType.Gather, "junco-do-vau", 0, 30),
                (ZonePointType.Gather, "junco-do-vau", 0, 30),
                (ZonePointType.Gather, "junco-do-vau", 0, 30),
                (ZonePointType.Gather, "junco-do-vau", 0, 30),
                (ZonePointType.Local, "acampamento-do-vau", 3, 0),
            },
            points.Select(p => (p.Type, p.Id, p.Radius, p.RespawnSeconds)).ToArray());
        Assert.DoesNotContain(map.Points, p => p.Type is ZonePointType.Entry or ZonePointType.Respawn or ZonePointType.Npc);
    }

    [Fact]
    public void Points_AreFreeReachableOutsideExits_AndFollowTheLayout()
    {
        var map = Load();
        var zone = Generated.Value;
        var camp = Camp();
        var bridge = Bridge();
        var (ax, ay) = PastosArrival();
        var reachable = Reachable(map.Grid, ax, ay);

        foreach (var p in map.Points)
        {
            Assert.False(map.Grid.IsBlocked(p.X, p.Y), $"Ponto '{p.Id}' em ({p.X}, {p.Y}) bloqueado.");
            Assert.True(reachable[p.Y, p.X], $"Ponto '{p.Id}' em ({p.X}, {p.Y}) fora de alcance da chegada dos Pastos.");
            Assert.All(map.Exits, e => Assert.True(ChebyshevToExit(p.X, p.Y, e) >= 1, $"Ponto '{p.Id}' em ({p.X}, {p.Y}) dentro de saída."));
        }

        // Monstros fora do acampamento: área de surgimento toda livre.
        foreach (var p in map.Points.Where(p => p.Type == ZonePointType.Monster && !InRect(camp, p.X, p.Y)))
        {
            for (var y = p.Y - p.Radius; y <= p.Y + p.Radius; y++)
            {
                for (var x = p.X - p.Radius; x <= p.X + p.Radius; x++)
                {
                    Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do surgimento de '{p.Id}' em ({p.X}, {p.Y}) bloqueado.");
                }
            }
        }

        foreach (var id in new[] { "saqueador", "saqueador-arqueiro" })
        {
            Assert.Contains(map.Points, p => p.Id == id && InRect(camp, p.X, p.Y));
            Assert.Contains(map.Points, p => p.Id == id && !InRect(camp, p.X, p.Y));
        }

        Assert.All(
            map.Points.Where(p => p.Type == ZonePointType.Monster),
            p => Assert.True(TestGameData.Real.TryGetMonster(p.Id, out var m) && p.Level is { } l && l >= m.MinLevel && l <= m.MaxLevel, p.Id));

        // O local da ponte: a até 4 tiles dela e fora da reserva (retângulo mais 1 tile).
        var local = Assert.Single(map.Points, p => p.Id == "ponte-do-tharn");
        Assert.InRange(ChebyshevToRect(local.X, local.Y, bridge.X, bridge.Y, bridge.Width, bridge.Height), 2, 4);

        // Os juncos: a até 2 tiles da areia do vau.
        var ford = Ford(map);
        var fordSand = new List<(int X, int Y)>();
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                if (ford(x, y) && zone.Sand[x, y])
                {
                    fordSand.Add((x, y));
                }
            }
        }

        Assert.All(
            map.Points.Where(p => p.Id == "junco-do-vau"),
            p => Assert.Contains(fordSand, c => TileDistance.Chebyshev(c.X, c.Y, p.X, p.Y) <= 2));

        // O local do acampamento: fora da paliçada e da reserva, a até 5 tiles dela.
        var campLocal = Assert.Single(map.Points, p => p.Id == "acampamento-do-vau");
        Assert.InRange(ChebyshevToRect(campLocal.X, campLocal.Y, camp.X, camp.Y, camp.Width, camp.Height), 2, 5);
    }

    [Fact]
    public void MonsterPoints_WanderAreaStaysOutsideTheArrivalsInterest()
    {
        var map = Load();
        var wanderExtra = new Valdren.Server.World.MonsterAiOptions().WanderExtraRadiusTiles;
        var sectors = new Valdren.Server.World.SectorGrid(map.Grid.Width, map.Grid.Height, Valdren.Server.World.ZoneOptions.DefaultSectorSize);
        var arrivals = Arrivals();

        foreach (var point in map.Points.Where(p => p.Type == ZonePointType.Monster))
        {
            var reach = point.Radius + wanderExtra;
            for (var y = Math.Max(0, point.Y - reach); y <= Math.Min(map.Grid.Height - 1, point.Y + reach); y++)
            {
                for (var x = Math.Max(0, point.X - reach); x <= Math.Min(map.Grid.Width - 1, point.X + reach); x++)
                {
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
    public void Arrivals_AreFreeTilesAtLeastTwoTilesFromEveryExit()
    {
        var map = Load();

        foreach (var (x, y) in Arrivals())
        {
            Assert.False(map.Grid.IsBlocked(x, y), $"Chegada ({x}, {y}) bloqueada.");
            Assert.All(map.Exits, e => Assert.True(ChebyshevToExit(x, y, e) >= 2, $"Chegada ({x}, {y}) perto da saída para '{e.DestinationZone}'."));
        }
    }
}
