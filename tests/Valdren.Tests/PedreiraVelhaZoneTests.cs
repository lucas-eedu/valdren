using System.Globalization;
using System.Text.Json;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// A Pedreira Velha (issue #239), top spot solo dos níveis 20 a 27, gerada
/// pelo gerador v2 a partir de <c>data/geracao/zonas/pedreira-velha.json</c>:
/// ligada à Orla da Mata pela borda oeste e à Guarnição Caída pela borda
/// norte, só com cavadores e capatazes mortos, muitos e de reaparecimento
/// rápido. Posições, níveis e quantidades são provisórios (ver
/// <c>docs/design/2026-12-04-valores-provisorios-pontos-de-caca.md</c>); os
/// testes conferem as regras.
/// </summary>
public class PedreiraVelhaZoneTests
{
    private const string Pedreira = "pedreira-velha";
    private const string Orla = "orla-da-mata";
    private const string Guarnicao = "guarnicao-caida";
    private const string Cavador = "cavador-morto";
    private const string Capataz = "capataz-morto";

    private static ZoneMap Load() => VilaDeTharnZoneTests.LoadCombined(Pedreira);

    [Fact]
    public void Pedreira_Has96x96Tiles_ComesFromGeneratorV2_IsProvisional_NotSafe_WithoutPartyBonus()
    {
        var map = Load();
        Assert.Equal((96, 96), (map.Grid.Width, map.Grid.Height));
        Assert.False(map.IsSafe);
        Assert.Equal(default, map.PartyBonus);

        using var document = HuntingZoneChecks.ZoneJson(Pedreira);
        using var config = HuntingZoneChecks.Config(Pedreira);
        var root = document.RootElement;
        Assert.Equal("v2", HuntingZoneChecks.Property(root, "gerador"));
        Assert.Equal("True", HuntingZoneChecks.Property(root, "provisorio"));
        Assert.Equal(
            config.RootElement.GetProperty("semente").GetInt32().ToString(CultureInfo.InvariantCulture),
            HuntingZoneChecks.Property(root, "semente"));
        Assert.Null(HuntingZoneChecks.Property(root, "segura"));
        Assert.Null(HuntingZoneChecks.Property(root, "ajustada_a_mao"));
        Assert.Null(HuntingZoneChecks.Property(root, TmjZoneReader.PartyBonusExperienceProperty));
        Assert.Null(HuntingZoneChecks.Property(root, TmjZoneReader.PartyBonusLootProperty));

        Assert.True(config.RootElement.GetProperty("provisorio").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(config.RootElement.GetProperty("nota").GetString()));
        Assert.False(config.RootElement.TryGetProperty("segura", out _));
        Assert.False(config.RootElement.TryGetProperty("bonusGrupo", out _));
    }

    [Fact]
    public void HasTheTwoExits_WestToTheOrla_NorthToTheGuarnicao_NoneReserved()
    {
        var map = Load();
        Assert.Equal(
            new[] { (0, 44, 2, 8, Orla, 91, 80), (44, 0, 8, 2, Guarnicao, 48, 91) },
            map.Exits.Select(e => (e.X, e.Y, e.Width, e.Height, e.DestinationZone, e.DestinationX, e.DestinationY)).ToArray());
        Assert.Equal(new[] { "saida_orla", "saida_guarnicao" }, HuntingZoneChecks.ExitNames(Pedreira));

        Assert.Equal(
            new[] { (Orla, false), (Guarnicao, false) },
            TharnDraftZonesTests.ReservedByDestination(Pedreira).Select(p => (p.Key, p.Value)).ToArray());
    }

    [Fact]
    public void Arrivals_FromTheOrlaAndTheGuarnicao_AreFree_InFrontOfTheWayBack_AndReachEveryExit()
    {
        var map = Load();
        var arrivals = Arrivals();
        Assert.Equal(new[] { (4, 48), (48, 4) }, arrivals);

        HuntingZoneChecks.AssertArrivals(map, arrivals, [Orla, Guarnicao]);
    }

    [Fact]
    public void Points_AreFreeOutsideExits_AndReachableFromEveryArrival()
    {
        HuntingZoneChecks.AssertPointsReachable(Load(), Arrivals());
    }

    [Fact]
    public void MonsterPoints_SpawnAreasDoNotOverlap_WanderAreaIsFreeInsideOutsideExitsAndTheArrivalsInterest()
    {
        HuntingZoneChecks.AssertMonsterAreas(Load(), Arrivals());
    }

    /// <summary>Só cavadores (20 a 24) e capatazes (23 a 27): pelo menos 50 monstros, reaparecimento de no máximo 15 s.</summary>
    [Fact]
    public void Monsters_AreOnlyDiggersAndForemen_ManyAndFastRespawning()
    {
        var points = Load().Points.Where(p => p.Type == ZonePointType.Monster).ToArray();
        Assert.All(points, p => Assert.Contains(p.Id, new[] { Cavador, Capataz }));
        Assert.All(points.Where(p => p.Id == Cavador), p => Assert.InRange(p.Level!.Value, 20, 24));
        Assert.All(points.Where(p => p.Id == Capataz), p => Assert.InRange(p.Level!.Value, 23, 27));
        Assert.Equal(10, points.Count(p => p.Id == Cavador));
        Assert.Equal(5, points.Count(p => p.Id == Capataz));

        var total = points.Sum(p => p.Quantity);
        Assert.True(total >= 50, $"Só {total} monstros na Pedreira.");

        foreach (var id in new[] { Cavador, Capataz })
        {
            Assert.True(TestGameData.Real.TryGetMonster(id, out var monster));
            Assert.True(monster.RespawnMs <= 15000, $"'{id}' reaparece em {monster.RespawnMs} ms.");
        }
    }

    /// <summary>
    /// Os níveis sobem com a distância da chegada da Orla: em cada monstro e
    /// na zona toda, a distância média dos pontos de nível mais baixo é menor
    /// que a dos de nível mais alto.
    /// </summary>
    [Fact]
    public void Levels_RiseWithTheDistanceFromTheOrlaArrival()
    {
        var (ax, ay) = Arrivals()[0];
        var points = Load().Points.Where(p => p.Type == ZonePointType.Monster).ToArray();

        static double Mean(IEnumerable<ZonePoint> list, int ax, int ay) =>
            list.Average(p => Math.Sqrt(((p.X - ax) * (p.X - ax)) + ((p.Y - ay) * (p.Y - ay))));

        foreach (var group in new[] { points, points.Where(p => p.Id == Cavador).ToArray(), points.Where(p => p.Id == Capataz).ToArray() })
        {
            var low = group.Min(p => p.Level!.Value);
            var high = group.Max(p => p.Level!.Value);
            Assert.True(low < high);
            var near = Mean(group.Where(p => p.Level == low), ax, ay);
            var far = Mean(group.Where(p => p.Level == high), ax, ay);
            Assert.True(near < far, $"Nível {low} a {near:F1} tiles da chegada, nível {high} a {far:F1}.");
        }
    }

    /// <summary>As chegadas na Pedreira: da Orla e da Guarnição, lidas das saídas delas.</summary>
    private static (int X, int Y)[] Arrivals() =>
        new[] { Orla, Guarnicao }
            .Select(z => Assert.Single(VilaDeTharnZoneTests.LoadCombined(z).Exits, e => e.DestinationZone == Pedreira))
            .Select(e => (e.DestinationX, e.DestinationY))
            .ToArray();
}

/// <summary>Conferências comuns às zonas dos pontos de caça (#239).</summary>
internal static class HuntingZoneChecks
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

    /// <summary>O <c>.tmj</c> da zona, copiado para a saída dos testes.</summary>
    internal static JsonDocument ZoneJson(string id) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir, "zones", id + ".tmj")));

    /// <summary>A configuração do gerador da zona, em <c>data/geracao/zonas/</c> do repositório.</summary>
    internal static JsonDocument Config(string id) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "data", "geracao", "zonas", id + ".json")));

    /// <summary>Nomes das saídas do <c>.tmj</c>, na ordem do arquivo.</summary>
    internal static string?[] ExitNames(string id)
    {
        using var document = ZoneJson(id);
        return document.RootElement.GetProperty("layers").EnumerateArray()
            .Single(l => l.GetProperty("name").GetString() == TmjZoneReader.ExitsLayer)
            .GetProperty("objects").EnumerateArray()
            .Select(o => o.GetProperty("name").GetString())
            .ToArray();
    }

    /// <summary>Valor (como texto) de uma propriedade do objeto; <c>null</c> sem ela.</summary>
    internal static string? Property(JsonElement obj, string name) =>
        obj.GetProperty("properties").EnumerateArray()
            .Where(p => p.GetProperty("name").GetString() == name)
            .Select(p => p.GetProperty("value").ToString())
            .SingleOrDefault();

    /// <summary>Tipo de uma propriedade do objeto; <c>null</c> sem ela.</summary>
    internal static string? PropertyType(JsonElement obj, string name) =>
        obj.GetProperty("properties").EnumerateArray()
            .Where(p => p.GetProperty("name").GetString() == name)
            .Select(p => p.GetProperty("type").GetString())
            .SingleOrDefault();

    /// <summary>
    /// Cada chegada é livre, fica a pelo menos 2 tiles de toda saída, de 2 a
    /// 4 tiles da saída de volta e alcança todas as saídas.
    /// </summary>
    internal static void AssertArrivals(ZoneMap map, (int X, int Y)[] arrivals, string[] backs)
    {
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

    /// <summary>Todo ponto é livre, fora de saída e alcançável de todas as chegadas.</summary>
    internal static void AssertPointsReachable(ZoneMap map, (int X, int Y)[] arrivals)
    {
        var reachables = arrivals.Select(a => Reachable(map.Grid, a.X, a.Y)).ToArray();
        Assert.NotEmpty(map.Points);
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
    /// Áreas de surgimento sem sobreposição e livres; área de vagar (raio +
    /// <c>WanderExtraRadiusTiles</c>) dentro da grade, livre, fora das saídas
    /// e fora da área de interesse (setores vizinhos) de cada chegada.
    /// </summary>
    internal static void AssertMonsterAreas(ZoneMap map, (int X, int Y)[] arrivals)
    {
        var wanderExtra = new Valdren.Server.World.MonsterAiOptions().WanderExtraRadiusTiles;
        var sectors = new Valdren.Server.World.SectorGrid(map.Grid.Width, map.Grid.Height, Valdren.Server.World.ZoneOptions.DefaultSectorSize);
        var monsters = map.Points.Where(p => p.Type == ZonePointType.Monster).ToArray();
        Assert.NotEmpty(monsters);

        for (var i = 0; i < monsters.Length; i++)
        {
            for (var j = i + 1; j < monsters.Length; j++)
            {
                var (a, b) = (monsters[i], monsters[j]);
                var apart = Math.Abs(a.X - b.X) > a.Radius + b.Radius || Math.Abs(a.Y - b.Y) > a.Radius + b.Radius;
                Assert.True(apart, $"Surgimento de '{a.Id}' em ({a.X}, {a.Y}) cruza o de '{b.Id}' em ({b.X}, {b.Y}).");
            }
        }

        foreach (var point in monsters)
        {
            var reach = point.Radius + wanderExtra;
            for (var y = point.Y - reach; y <= point.Y + reach; y++)
            {
                for (var x = point.X - reach; x <= point.X + reach; x++)
                {
                    Assert.InRange(x, 0, map.Grid.Width - 1);
                    Assert.InRange(y, 0, map.Grid.Height - 1);
                    Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do vagar de '{point.Id}' em ({point.X}, {point.Y}) bloqueado.");
                    Assert.DoesNotContain(map.Exits, e => ChebyshevToExit(x, y, e) == 0);
                    foreach (var (ax, ay) in arrivals)
                    {
                        Assert.False(
                            sectors.IsInRange(ax, ay, x, y),
                            $"Tile ({x}, {y}) do ponto de '{point.Id}' em ({point.X}, {point.Y}) fica na área de interesse da chegada ({ax}, {ay}).");
                    }
                }
            }
        }
    }

    private static int ChebyshevToExit(int x, int y, ZoneExit e)
    {
        var dx = Math.Max(Math.Max(e.X - x, 0), x - (e.X + e.Width - 1));
        var dy = Math.Max(Math.Max(e.Y - y, 0), y - (e.Y + e.Height - 1));
        return Math.Max(dx, dy);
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

    /// <summary>Tiles alcançáveis a partir de um tile livre, em 8 direções, com a regra de canto do servidor.</summary>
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
}
