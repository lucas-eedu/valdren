using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Integridade de todas as zonas de <c>data/zones/</c> copiadas para a saída
/// dos testes: carga, pontos e saídas em tiles livres, passagens com volta,
/// conteúdo resolvido contra os dados reais e alcance de tudo a partir de onde
/// o jogador aparece. Não assume quais zonas existem: cada zona nova entra
/// sozinha nos casos.
/// </summary>
public class ZoneContentTests
{
    private const string Vila = "vila-de-tharn";
    private const string Pastos = "pastos-do-moinho";

    private static readonly string ZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

    /// <summary>Ids de todas as zonas de <c>data/zones/</c>, em ordem.</summary>
    public static TheoryData<string> Zones
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var id in ZoneIds())
            {
                data.Add(id);
            }

            return data;
        }
    }

    private static string[] ZoneIds() => Directory.GetFiles(ZonesDir, "*.tmj")
        .Select(Path.GetFileNameWithoutExtension)
        .Select(id => id!)
        .Order(StringComparer.Ordinal)
        .ToArray();

    private static string ZonePath(string id) => Path.Combine(ZonesDir, id + ".tmj");

    private static ZoneMap Load(string id) => TmjZoneReader.ReadFile(ZonePath(id));

    private static bool Exists(string id) => File.Exists(ZonePath(id));

    [Fact]
    public void Zones_IncludeAtLeastVilaAndPastos()
    {
        var ids = ZoneIds();

        Assert.Contains(Vila, ids);
        Assert.Contains(Pastos, ids);
    }

    [Theory]
    [MemberData(nameof(Zones))]
    public void Zone_Loads(string id)
    {
        var map = Load(id);

        Assert.True(map.Grid.Width > 0 && map.Grid.Height > 0, $"Zona '{id}' sem grade.");
    }

    [Theory]
    [MemberData(nameof(Zones))]
    public void PointsAndExitTiles_AreInsideTheGridAndFree(string id)
    {
        var map = Load(id);

        foreach (var point in map.Points)
        {
            Assert.True(
                InGrid(map.Grid, point.X, point.Y),
                $"Ponto {point.Type} '{point.Id}' de '{id}' no tile ({point.X}, {point.Y}) fica fora da grade.");
            Assert.False(
                map.Grid.IsBlocked(point.X, point.Y),
                $"Ponto {point.Type} '{point.Id}' de '{id}' no tile ({point.X}, {point.Y}) está bloqueado.");
        }

        foreach (var exit in map.Exits)
        {
            foreach (var (x, y) in ExitTiles(exit))
            {
                Assert.True(
                    InGrid(map.Grid, x, y),
                    $"Tile ({x}, {y}) da saída de '{id}' para '{exit.DestinationZone}' fica fora da grade.");
                Assert.False(
                    map.Grid.IsBlocked(x, y),
                    $"Tile ({x}, {y}) da saída de '{id}' para '{exit.DestinationZone}' está bloqueado.");
            }
        }
    }

    /// <summary>
    /// Para toda saída cuja zona de destino existe: o destino é livre, dentro
    /// da grade, fora das saídas da zona de destino, e há uma saída de volta.
    /// Saída para zona que ainda não existe (reservada) é ignorada.
    /// </summary>
    [Theory]
    [MemberData(nameof(Zones))]
    public void ExitsToExistingZones_ArriveOnAFreeTileWithAWayBack(string id)
    {
        var map = Load(id);

        foreach (var exit in map.Exits.Where(e => Exists(e.DestinationZone)))
        {
            var target = Load(exit.DestinationZone);
            var (dx, dy) = (exit.DestinationX, exit.DestinationY);
            var where = $"Destino ({dx}, {dy}) em '{exit.DestinationZone}' da saída de '{id}'";

            Assert.True(InGrid(target.Grid, dx, dy), $"{where} fica fora da grade.");
            Assert.False(target.Grid.IsBlocked(dx, dy), $"{where} está bloqueado.");
            Assert.False(
                target.Exits.Any(e => InsideExit(e, dx, dy)),
                $"{where} fica dentro de uma saída da zona de destino.");
            Assert.True(
                target.Exits.Any(e => e.DestinationZone == id),
                $"'{exit.DestinationZone}' não tem saída de volta para '{id}'.");
        }
    }

    [Theory]
    [MemberData(nameof(Zones))]
    public void MonsterAndNpcPoints_ResolveAgainstRealData(string id)
    {
        var map = Load(id);

        foreach (var point in map.Points.Where(p => p.Type == ZonePointType.Monster))
        {
            var where = $"Ponto monstro '{point.Id}' de '{id}' no tile ({point.X}, {point.Y})";
            Assert.True(TestGameData.Real.TryGetMonster(point.Id, out var monster), $"{where}: id fora de data/monsters.json.");
            Assert.True(point.Level is not null, $"{where}: sem nível.");
            Assert.True(
                point.Level >= monster.MinLevel && point.Level <= monster.MaxLevel,
                $"{where}: nível {point.Level} fora da faixa {monster.MinLevel}–{monster.MaxLevel}.");
            if (monster is { MinGroupSize: { } minGroup, MaxGroupSize: { } maxGroup })
            {
                Assert.True(
                    point.Quantity >= minGroup && point.Quantity <= maxGroup,
                    $"{where}: quantidade {point.Quantity} fora do tamanho de grupo {minGroup}–{maxGroup}.");
            }
        }

        foreach (var point in map.Points.Where(p => p.Type == ZonePointType.Npc))
        {
            Assert.True(
                TestGameData.Real.TryGetNpc(point.Id, out _),
                $"Ponto npc '{point.Id}' de '{id}' no tile ({point.X}, {point.Y}): id fora de data/npcs.json.");
        }
    }

    /// <summary>
    /// Todo ponto e pelo menos um tile de toda saída são alcançáveis andando em
    /// 8 direções, com a regra de canto da tarefa 0.4
    /// (<see cref="TilePathfinder.CanStep"/>), a partir dos pontos
    /// <c>entrada</c> da zona e das chegadas nela (destinos das saídas das
    /// outras zonas que existem e apontam para ela). Uma zona feita antes das
    /// vizinhas, sem entrada nem chegada, parte dos tiles livres das próprias
    /// saídas.
    /// </summary>
    [Theory]
    [MemberData(nameof(Zones))]
    public void PointsAndExits_AreReachableFromWherePlayersAppear(string id)
    {
        var map = Load(id);

        var starts = map.Points
            .Where(p => p.Type == ZonePointType.Entry)
            .Select(p => (p.X, p.Y))
            .ToList();
        foreach (var other in ZoneIds().Where(o => o != id))
        {
            starts.AddRange(Load(other).Exits
                .Where(e => e.DestinationZone == id)
                .Select(e => (e.DestinationX, e.DestinationY)));
        }

        if (starts.Count == 0)
        {
            starts.AddRange(map.Exits.SelectMany(ExitTiles).Where(t => !map.Grid.IsBlocked(t.X, t.Y)));
        }

        Assert.True(starts.Count > 0, $"Zona '{id}' sem entrada, chegada nem saída para partir.");
        var reachable = Reachable(map.Grid, starts);

        foreach (var point in map.Points)
        {
            Assert.True(
                reachable[point.Y, point.X],
                $"Ponto {point.Type} '{point.Id}' de '{id}' no tile ({point.X}, {point.Y}) não é alcançável.");
        }

        foreach (var exit in map.Exits)
        {
            Assert.True(
                ExitTiles(exit).Any(t => reachable[t.Y, t.X]),
                $"Nenhum tile da saída de '{id}' para '{exit.DestinationZone}' em ({exit.X}, {exit.Y}) é alcançável.");
        }
    }

    private static bool InGrid(ZoneGrid grid, int x, int y) => x >= 0 && y >= 0 && x < grid.Width && y < grid.Height;

    private static bool InsideExit(ZoneExit exit, int x, int y) =>
        x >= exit.X && x < exit.X + exit.Width && y >= exit.Y && y < exit.Y + exit.Height;

    private static IEnumerable<(int X, int Y)> ExitTiles(ZoneExit exit)
    {
        for (var y = exit.Y; y < exit.Y + exit.Height; y++)
        {
            for (var x = exit.X; x < exit.X + exit.Width; x++)
            {
                yield return (x, y);
            }
        }
    }

    /// <summary>Busca em largura em 8 direções, com a regra de canto do servidor.</summary>
    private static bool[,] Reachable(ZoneGrid grid, IEnumerable<(int X, int Y)> starts)
    {
        bool IsPassable(int x, int y) => InGrid(grid, x, y) && !grid.IsBlocked(x, y);

        var seen = new bool[grid.Height, grid.Width];
        var queue = new Queue<(int X, int Y)>();
        foreach (var (x, y) in starts)
        {
            if (IsPassable(x, y) && !seen[y, x])
            {
                seen[y, x] = true;
                queue.Enqueue((x, y));
            }
        }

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
}
