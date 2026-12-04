using System.Globalization;
using System.Text.Json;
using Valdren.Shared.World;
using Valdren.ZoneGen;

namespace Valdren.Tests;

/// <summary>
/// A Orla da Mata gerada pelo gerador v2 (issue #151), com a configuração de
/// <c>data/geracao/zonas/orla-da-mata.json</c> e o carimbo
/// <c>santuario-arauto</c> de <c>tools/carimbos/</c>: chão de mata escura,
/// mata fechando de sul para norte, trilhas, santuário do Arauto numa clareira
/// da mata do noroeste, luz ambiente escura e os braseiros acesos. As posições
/// são provisórias (ver
/// <c>docs/design/2026-12-03-valores-provisorios-orla-da-mata-v2.md</c>); os
/// testes conferem as regras e leem as posições da zona e da configuração.
/// </summary>
public class OrlaDaMataZoneTests
{
    private const string Orla = "orla-da-mata";
    private const string Colinas = "colinas-do-vigia";
    private const string Granjas = "granjas-queimadas";
    private const string Bosque = "bosque-de-ysmer";
    private const string Pedreira = "pedreira-velha";
    private const string Shrine = "santuario-arauto";

    /// <summary>Borda deixada de fora na conta da vegetação por faixa.</summary>
    private const int Border = 6;

    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

    private static readonly Lazy<(GeneratedZone Zone, ZoneGenInputs Inputs)> Generated = new(() =>
    {
        var repo = RepositoryRoot();
        var inputs = ZoneGenCli.Load(repo, ConfigPath(), Path.Combine(repo, "tools", "carimbos"));
        return (TerrainGenerator.Generate(inputs), inputs);
    });

    private static ZoneMap Load() => VilaDeTharnZoneTests.LoadCombined(Orla);

    private static string ConfigPath() => Path.Combine(RepositoryRoot(), "data", "geracao", "zonas", Orla + ".json");

    private static JsonDocument Config() => JsonDocument.Parse(File.ReadAllText(ConfigPath()));

    private static JsonDocument OrlaJson() => JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir, "zones", Orla + ".tmj")));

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

    private static string? PropertyType(JsonElement obj, string name) =>
        obj.GetProperty("properties").EnumerateArray()
            .Where(p => p.GetProperty("name").GetString() == name)
            .Select(p => p.GetProperty("type").GetString())
            .SingleOrDefault();

    /// <summary>Retângulo do santuário (canto da configuração e tamanho lido do arquivo do carimbo).</summary>
    private static (int X, int Y, int Width, int Height) ShrineRect()
    {
        using var config = Config();
        var item = config.RootElement.GetProperty("carimbos").EnumerateArray()
            .Single(c => c.GetProperty("arquivo").GetString() == Shrine);
        using var stamp = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "tools", "carimbos", Shrine + ".tmj")));
        return (
            item.GetProperty("x").GetInt32(),
            item.GetProperty("y").GetInt32(),
            stamp.RootElement.GetProperty("width").GetInt32(),
            stamp.RootElement.GetProperty("height").GetInt32());
    }

    private static bool InRect((int X, int Y, int Width, int Height) r, int x, int y, int margin = 0) =>
        x >= r.X - margin && x < r.X + r.Width + margin && y >= r.Y - margin && y < r.Y + r.Height + margin;

    private static int ChebyshevToRect(int x, int y, int rx, int ry, int rw, int rh)
    {
        var dx = Math.Max(Math.Max(rx - x, 0), x - (rx + rw - 1));
        var dy = Math.Max(Math.Max(ry - y, 0), y - (ry + rh - 1));
        return Math.Max(dx, dy);
    }

    private static int ChebyshevToRect(int x, int y, (int X, int Y, int Width, int Height) r) => ChebyshevToRect(x, y, r.X, r.Y, r.Width, r.Height);

    private static int ChebyshevToExit(int x, int y, ZoneExit e) => ChebyshevToRect(x, y, e.X, e.Y, e.Width, e.Height);

    /// <summary>As duas chegadas do sul na Orla: vinda das Colinas e das Granjas, lidas das saídas delas.</summary>
    private static (int X, int Y)[] SouthArrivals() =>
        new[] { Colinas, Granjas }
            .Select(z => Assert.Single(VilaDeTharnZoneTests.LoadCombined(z).Exits, e => e.DestinationZone == Orla))
            .Select(e => (e.DestinationX, e.DestinationY))
            .ToArray();

    /// <summary>
    /// Chegada futura do Bosque: o tile 3 tiles para dentro, no meio da saída
    /// para o Bosque (ainda reservada).
    /// </summary>
    private static (int X, int Y) BosqueArrival(ZoneMap map)
    {
        var exit = Assert.Single(map.Exits, e => e.DestinationZone == Bosque);
        Assert.Equal(0, exit.Y);
        return (exit.X + (exit.Width / 2) - 1, exit.Y + exit.Height + 2);
    }

    /// <summary>A chegada da Pedreira Velha na borda leste (#239), lida da saída dela.</summary>
    private static (int X, int Y) PedreiraArrival()
    {
        var exit = Assert.Single(VilaDeTharnZoneTests.LoadCombined(Pedreira).Exits, e => e.DestinationZone == Orla);
        return (exit.DestinationX, exit.DestinationY);
    }

    /// <summary>As chegadas que existem: das Colinas, das Granjas e da Pedreira Velha.</summary>
    private static (int X, int Y)[] PlayerArrivals() => [.. SouthArrivals(), PedreiraArrival()];

    /// <summary>As quatro chegadas: das Colinas, das Granjas, da Pedreira Velha e a futura, do Bosque.</summary>
    private static (int X, int Y)[] AllArrivals(ZoneMap map) => [.. PlayerArrivals(), BosqueArrival(map)];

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

    [Fact]
    public void Orla_Has96x96Tiles_IsNotSafe_IsDark_AndComesFromGeneratorV2()
    {
        var map = Load();
        Assert.Equal((96, 96), (map.Grid.Width, map.Grid.Height));
        Assert.False(map.IsSafe);

        using var document = OrlaJson();
        using var config = Config();
        var root = document.RootElement;
        Assert.Equal("v2", Property(root, "gerador"));
        Assert.Equal("True", Property(root, "provisorio"));
        Assert.Equal(config.RootElement.GetProperty("semente").GetInt32().ToString(CultureInfo.InvariantCulture), Property(root, "semente"));
        Assert.Null(Property(root, "segura"));
        Assert.Null(Property(root, "ajustada_a_mao"));
        Assert.Equal("color", PropertyType(root, "luz_ambiente"));
        Assert.Equal(config.RootElement.GetProperty("luzAmbiente").GetString(), Property(root, "luz_ambiente"));
        Assert.DoesNotContain("lpc-fazenda", root.GetProperty("tilesets").ToString(), StringComparison.Ordinal);

        Assert.NotNull(map.AmbientLight);
        Assert.True(ZoneLights.IsDark(map.AmbientLight), $"Luz ambiente {map.AmbientLight} não é escura.");
    }

    [Fact]
    public void Config_IsProvisional_NotSafe_WithoutRiversOrPlateaus_WithDarkForestGround_AndCitesTheShrineStamp()
    {
        using var config = Config();
        var root = config.RootElement;
        Assert.True(root.GetProperty("provisorio").GetBoolean());
        Assert.False(root.TryGetProperty("segura", out _));
        Assert.False(root.TryGetProperty("rios", out _));
        Assert.False(root.TryGetProperty("platos", out _));
        Assert.True(root.TryGetProperty("luzAmbiente", out _));
        Assert.Contains(
            root.GetProperty("manchas").EnumerateArray(),
            m => m.GetProperty("bloco").GetString() == "mata_escura");

        var stamp = Assert.Single(root.GetProperty("carimbos").EnumerateArray());
        Assert.Equal(Shrine, stamp.GetProperty("arquivo").GetString());
        var file = Path.Combine(RepositoryRoot(), "tools", "carimbos", Shrine + ".tmj");
        Assert.DoesNotContain("lpc-fazenda", File.ReadAllText(file), StringComparison.Ordinal);
    }

    [Fact]
    public void Ground_HasDarkForestPatchesInChao2()
    {
        var (zone, inputs) = Generated.Value;
        var block = inputs.Blocks.Find("mata_escura")!;
        var tiles = block.Roles.Values.ToHashSet();
        tiles.UnionWith(block.Variations);
        var shrine = ShrineRect();

        var total = 0;
        var dark = 0;
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                if (InRect(shrine, x, y))
                {
                    continue;
                }

                total++;
                var gid = zone.Ground2[(y * zone.Width) + x];
                if (gid != 0 && tiles.Contains((int)gid - 1))
                {
                    dark++;
                }
            }
        }

        var fraction = (double)dark / total;
        Assert.True(fraction >= 0.15, $"Só {fraction:P1} das células fora do santuário têm mata escura no chao_2.");
    }

    [Fact]
    public void Forest_ClosesFromSouthToNorth_WithStumpsAndBushes()
    {
        var map = Load();
        var (zone, _) = Generated.Value;
        var shrine = ShrineRect();

        double BlockedFraction(int y0, int y1)
        {
            var cells = 0;
            var blocked = 0;
            for (var y = y0; y <= y1; y++)
            {
                for (var x = Border; x < map.Grid.Width - Border; x++)
                {
                    if (InRect(shrine, x, y) || map.Exits.Any(e => ChebyshevToExit(x, y, e) == 0))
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

            return (double)blocked / cells;
        }

        var south = BlockedFraction(64, 89);
        var middle = BlockedFraction(32, 63);
        var north = BlockedFraction(6, 31);

        Assert.True(south > 0, "Sem vegetação nas fileiras 64 a 89.");
        Assert.True(south < middle, $"Fração bloqueada no sul ({south:F3}) não é menor que no meio ({middle:F3}).");
        Assert.True(middle < north, $"Fração bloqueada no meio ({middle:F3}) não é menor que no norte ({north:F3}).");

        Assert.Contains(zone.PlacedObjects, o => o.Name == "tronco_cortado");
        Assert.Contains(zone.PlacedObjects, o => o.Name == "arbusto_grande_2");
    }

    [Fact]
    public void Shrine_IsHiddenInTheNorthernForest_AwayFromExits_WithBlockedBraziersAndAFreeReachableCourtyard()
    {
        var map = Load();
        var shrine = ShrineRect();
        Assert.Equal((12, 11), (shrine.Width, shrine.Height));
        Assert.True(shrine.Y + shrine.Height - 1 <= 31, "O santuário fora do terço norte.");

        using (var config = Config())
        {
            var forests = config.RootElement.GetProperty("florestas").EnumerateArray()
                .Where(f => f.TryGetProperty("retangulo", out _))
                .Select(f => f.GetProperty("retangulo"))
                .Select(r => (X: r.GetProperty("x").GetInt32(), Y: r.GetProperty("y").GetInt32(), Width: r.GetProperty("largura").GetInt32(), Height: r.GetProperty("altura").GetInt32()))
                .ToArray();
            Assert.Contains(
                forests,
                f => InRect(f, shrine.X, shrine.Y) && InRect(f, shrine.X + shrine.Width - 1, shrine.Y + shrine.Height - 1));
        }

        foreach (var exit in map.Exits)
        {
            for (var y = shrine.Y; y < shrine.Y + shrine.Height; y++)
            {
                for (var x = shrine.X; x < shrine.X + shrine.Width; x++)
                {
                    Assert.True(ChebyshevToExit(x, y, exit) >= 10, $"Tile ({x}, {y}) do santuário a menos de 10 tiles da saída para '{exit.DestinationZone}'.");
                }
            }
        }

        // Braseiros nas células (3, 3) e (8, 3) do carimbo.
        Assert.True(map.Grid.IsBlocked(shrine.X + 3, shrine.Y + 3), "Braseiro (3, 3) livre.");
        Assert.True(map.Grid.IsBlocked(shrine.X + 8, shrine.Y + 3), "Braseiro (8, 3) livre.");

        // Pátio: fileiras 6 e 7 do carimbo, livres e alcançáveis das duas chegadas do sul.
        foreach (var (ax, ay) in SouthArrivals())
        {
            var reachable = Reachable(map.Grid, ax, ay);
            for (var y = shrine.Y + 6; y <= shrine.Y + 7; y++)
            {
                for (var x = shrine.X; x < shrine.X + shrine.Width; x++)
                {
                    Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do pátio bloqueado.");
                    Assert.True(reachable[y, x], $"Tile ({x}, {y}) do pátio fora de alcance da chegada ({ax}, {ay}).");
                }
            }
        }
    }

    [Fact]
    public void Shrine_BraziersAreLights()
    {
        var shrine = ShrineRect();
        var mapPath = ZoneAssets.ZoneResourcePath(Orla);
        var raw = TmjZoneReader.ReadFile(Path.Combine(DataDir, "zones", Orla + ".tmj"));
        var tilesets = ZoneTilesetLoader.LoadAll(
            raw,
            mapPath,
            logical => File.ReadAllText(Path.Combine([DataDir, .. logical.Split('/').Skip(1)])));
        var lights = ZoneLights.Collect(raw, tilesets, mapPath);
        var inShrine = lights.Count(l => InRect(shrine, (int)(l.X / TmjZoneReader.TileSize), (int)(l.Y / TmjZoneReader.TileSize)));
        Assert.True(inShrine >= 2, $"Só {inShrine} luz(es) dentro do santuário.");
    }

    [Fact]
    public void Herald_IsTheOnlyMonsterInsideTheShrine_OnAFreeCourtyardTile()
    {
        var map = Load();
        var shrine = ShrineRect();
        var herald = Assert.Single(map.Points, p => p.Type == ZonePointType.Monster && p.Id == "arauto-cinzento");
        Assert.Equal((1, 0, 10), (herald.Quantity, herald.Radius, herald.Level!.Value));
        Assert.True(InRect(shrine, herald.X, herald.Y), "O Arauto fora do santuário.");
        Assert.InRange(herald.Y - shrine.Y, 6, 7);
        Assert.False(map.Grid.IsBlocked(herald.X, herald.Y));
        Assert.Equal(herald, Assert.Single(map.Points, p => p.Type == ZonePointType.Monster && InRect(shrine, p.X, p.Y)));
    }

    /// <summary>
    /// O <c>local</c> do santuário fica logo ao sul do carimbo, fora da reserva,
    /// com a coluna que o <c>QuestWalkthrough.WalkIntoLocal</c> percorre livre e
    /// terra de caminho por perto.
    /// </summary>
    [Fact]
    public void ShrineLocal_IsJustSouthOfTheStamp_OnAFreeColumn_NextToThePath()
    {
        var map = Load();
        var (zone, _) = Generated.Value;
        var shrine = ShrineRect();
        var local = Assert.Single(map.Points, p => p.Type == ZonePointType.Local);
        Assert.Equal(("santuario-da-orla", 2), (local.Id, local.Radius));

        Assert.False(InRect(shrine, local.X, local.Y, margin: 1), "O local dentro da reserva do santuário.");
        Assert.InRange(ChebyshevToRect(local.X, local.Y, shrine.X - 1, shrine.Y - 1, shrine.Width + 2, shrine.Height + 2), 1, 4);
        Assert.True(local.Y > shrine.Y + shrine.Height - 1, "O local não fica ao sul do santuário.");

        for (var y = local.Y; y <= local.Y + local.Radius + 1; y++)
        {
            Assert.False(map.Grid.IsBlocked(local.X, y), $"Tile ({local.X}, {y}) da coluna do local bloqueado.");
        }

        Assert.Contains(
            Enumerable.Range(local.Y - 2, 5).SelectMany(y => Enumerable.Range(local.X - 2, 5).Select(x => (x, y))),
            c => zone.PathMask[c.x, c.y]);
    }

    [Fact]
    public void Guardians_SurroundTheShrine_TwoInFrontOfTheEntrance()
    {
        var map = Load();
        var shrine = ShrineRect();
        var local = Assert.Single(map.Points, p => p.Type == ZonePointType.Local);
        var guardians = map.Points.Where(p => p.Type == ZonePointType.Monster && p.Id == "guardiao-de-pedra").ToArray();
        Assert.Equal(6, guardians.Length);

        Assert.All(guardians, g =>
        {
            Assert.False(InRect(shrine, g.X, g.Y), $"Guardião em ({g.X}, {g.Y}) dentro do santuário.");
            Assert.True(ChebyshevToRect(g.X, g.Y, shrine) <= 8, $"Guardião em ({g.X}, {g.Y}) longe do santuário.");
        });

        var atEntrance = guardians.Count(g => TileDistance.Chebyshev(g.X, g.Y, local.X, local.Y) <= 6);
        Assert.True(atEntrance >= 2, $"Só {atEntrance} guardião(ões) perto do local do santuário.");
    }

    [Fact]
    public void Acolytes_LevelRisesFromSouthToNorth()
    {
        var acolytes = Load().Points.Where(p => p.Type == ZonePointType.Monster && p.Id == "acolito-do-culto").ToArray();
        Assert.Equal(6, acolytes.Length);

        var level8 = acolytes.Where(p => p.Level == 8).ToArray();
        var level9 = acolytes.Where(p => p.Level == 9).ToArray();
        var level10 = acolytes.Where(p => p.Level == 10).ToArray();
        Assert.Equal((3, 2, 1), (level8.Length, level9.Length, level10.Length));
        Assert.True(level8.Min(p => p.Y) > level9.Max(p => p.Y), "Acólitos de nível 8 não ficam ao sul dos de nível 9.");
        Assert.True(level9.Min(p => p.Y) > level10.Max(p => p.Y), "Acólitos de nível 9 não ficam ao sul dos de nível 10.");
    }

    [Fact]
    public void BosqueExit_IsReservedOnTheNorthEdge_WithAPathReachingIt()
    {
        var map = Load();
        var (zone, _) = Generated.Value;
        var exit = Assert.Single(map.Exits, e => e.DestinationZone == Bosque);
        Assert.Equal(0, exit.Y);
        Assert.True(TharnDraftZonesTests.ReservedByDestination(Orla)[Bosque]);

        Assert.Contains(
            Enumerable.Range(exit.Y, exit.Height + 2).SelectMany(y => Enumerable.Range(exit.X - 2, exit.Width + 4).Select(x => (x, y))),
            c => c.x >= 0 && c.x < zone.Width && zone.PathMask[c.x, c.y]);

        foreach (var (ax, ay) in SouthArrivals())
        {
            Assert.True(TouchesExit(Reachable(map.Grid, ax, ay), exit), $"Da chegada ({ax}, {ay}) não se chega à saída do Bosque.");
        }
    }

    [Fact]
    public void KeepsTheFourExitsWithTheirNamesAndDestinations_OnlyTheBosqueReserved()
    {
        using var document = OrlaJson();
        var exits = document.RootElement.GetProperty("layers").EnumerateArray()
            .Single(l => l.GetProperty("name").GetString() == TmjZoneReader.ExitsLayer)
            .GetProperty("objects").EnumerateArray()
            .Select(o => (o.GetProperty("name").GetString(), Property(o, "destino_zona")))
            .ToArray();

        Assert.Equal(
            new (string?, string?)[]
            {
                ("saida_colinas", Colinas), ("saida_granjas", Granjas), ("saida_bosque", Bosque), ("saida_pedreira", Pedreira),
            },
            exits);

        var reserved = TharnDraftZonesTests.ReservedByDestination(Orla);
        Assert.Equal(
            new[] { (Colinas, false), (Granjas, false), (Bosque, true), (Pedreira, false) },
            reserved.Select(p => (p.Key, p.Value)).ToArray());

        // As saídas do sul chegam nas Colinas e nas Granjas nos mesmos tiles de
        // antes; a da Pedreira (#239), na borda leste, chega em (4, 48).
        var map = Load();
        Assert.Equal(
            new[] { (Colinas, 87, 4), (Granjas, 40, 4), (Pedreira, 4, 48) },
            map.Exits.Where(e => e.DestinationZone != Bosque).Select(e => (e.DestinationZone, e.DestinationX, e.DestinationY)).ToArray());

        var pedreira = Assert.Single(map.Exits, e => e.DestinationZone == Pedreira);
        Assert.Equal((94, 76, 2, 8), (pedreira.X, pedreira.Y, pedreira.Width, pedreira.Height));

        foreach (var exit in map.Exits)
        {
            Assert.True(
                exit.X == 0 || exit.Y == 0 || exit.X + exit.Width == map.Grid.Width || exit.Y + exit.Height == map.Grid.Height,
                $"Saída para '{exit.DestinationZone}' fora da borda.");
        }
    }

    [Fact]
    public void HasTheThirteenMonsterPoints_WithTheSameNamesIdsQuantitiesRadiiAndLevels()
    {
        using var document = OrlaJson();
        var names = document.RootElement.GetProperty("layers").EnumerateArray()
            .Single(l => l.GetProperty("name").GetString() == TmjZoneReader.PointsLayer)
            .GetProperty("objects").EnumerateArray()
            .Select(o => o.GetProperty("name").GetString())
            .ToArray();
        Assert.Equal(
            new[]
            {
                "acolitos_trilha_oeste", "acolitos_trilha_leste", "acolitos_travessa_sul", "acolitos_travessa_oeste",
                "acolitos_travessa_leste", "acolitos_trilha_norte", "guardiao_entrada_oeste", "guardiao_entrada_leste",
                "guardiao_anel_oeste", "guardiao_anel_leste", "guardiao_anel_sudoeste", "guardiao_anel_sudeste",
                "arauto_cinzento", "local_santuario",
            },
            names);

        var map = Load();
        Assert.Equal(
            new (ZonePointType, string?, int, int, int?)[]
            {
                (ZonePointType.Monster, "acolito-do-culto", 2, 1, 8),
                (ZonePointType.Monster, "acolito-do-culto", 2, 1, 8),
                (ZonePointType.Monster, "acolito-do-culto", 2, 1, 8),
                (ZonePointType.Monster, "acolito-do-culto", 2, 1, 9),
                (ZonePointType.Monster, "acolito-do-culto", 2, 1, 9),
                (ZonePointType.Monster, "acolito-do-culto", 2, 1, 10),
                (ZonePointType.Monster, "guardiao-de-pedra", 1, 0, 10),
                (ZonePointType.Monster, "guardiao-de-pedra", 1, 0, 10),
                (ZonePointType.Monster, "guardiao-de-pedra", 1, 0, 9),
                (ZonePointType.Monster, "guardiao-de-pedra", 1, 0, 9),
                (ZonePointType.Monster, "guardiao-de-pedra", 1, 0, 8),
                (ZonePointType.Monster, "guardiao-de-pedra", 1, 0, 8),
                (ZonePointType.Monster, "arauto-cinzento", 1, 0, 10),
                (ZonePointType.Local, "santuario-da-orla", 1, 2, null),
            },
            map.Points.Select(p => (p.Type, p.Id, p.Quantity, p.Radius, p.Level)).ToArray());
        Assert.DoesNotContain(map.Points, p => p.Type is ZonePointType.Entry or ZonePointType.Respawn or ZonePointType.Npc or ZonePointType.Gather);
    }

    [Fact]
    public void Points_AreFreeOutsideExits_AndReachableFromEveryArrival()
    {
        var map = Load();
        var arrivals = PlayerArrivals();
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

    /// <summary>
    /// Surgimento livre; vagar dentro da grade, fora das saídas e da área de
    /// interesse das quatro chegadas, e livre fora do santuário (dentro dele o
    /// Arauto vaga entre as estátuas e a pedra do carimbo).
    /// </summary>
    [Fact]
    public void MonsterPoints_SpawnAreaIsFree_WanderAreaStaysInsideOutsideExitsAndTheArrivalsInterest()
    {
        var map = Load();
        var shrine = ShrineRect();
        var wanderExtra = new Valdren.Server.World.MonsterAiOptions().WanderExtraRadiusTiles;
        var sectors = new Valdren.Server.World.SectorGrid(map.Grid.Width, map.Grid.Height, Valdren.Server.World.ZoneOptions.DefaultSectorSize);
        var arrivals = AllArrivals(map);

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

            var inShrine = InRect(shrine, point.X, point.Y);
            var reach = point.Radius + wanderExtra;
            for (var y = point.Y - reach; y <= point.Y + reach; y++)
            {
                for (var x = point.X - reach; x <= point.X + reach; x++)
                {
                    Assert.InRange(x, 0, map.Grid.Width - 1);
                    Assert.InRange(y, 0, map.Grid.Height - 1);
                    if (!inShrine)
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

    [Fact]
    public void MonsterPoints_LevelsAreWithinTheZoneAndTheMonsterRange()
    {
        Assert.All(Load().Points.Where(p => p.Type == ZonePointType.Monster), p =>
        {
            Assert.True(TestGameData.Real.TryGetMonster(p.Id, out var monster), $"Id '{p.Id}' fora de data/monsters.json.");
            Assert.NotNull(p.Level);
            Assert.InRange(p.Level!.Value, 8, 10);
            Assert.InRange(p.Level!.Value, monster.MinLevel, monster.MaxLevel);
            Assert.Contains(p.Id, new[] { "acolito-do-culto", "guardiao-de-pedra", "arauto-cinzento" });
        });
    }

    [Fact]
    public void Arrivals_AreFreeTilesAtLeastTwoTilesFromEveryExit_InFrontOfTheWayBack()
    {
        var map = Load();
        var backs = new[] { Colinas, Granjas, Pedreira };
        var arrivals = PlayerArrivals();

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

        var (bx, by) = BosqueArrival(map);
        Assert.False(map.Grid.IsBlocked(bx, by), $"Chegada futura do Bosque ({bx}, {by}) bloqueada.");
    }
}
