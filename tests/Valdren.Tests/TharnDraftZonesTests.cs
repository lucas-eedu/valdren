using System.Text.Json;
using Valdren.Shared.Data;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Confere os rascunhos provisórios da Vila de Tharn e dos Pastos do Moinho
/// (gerados por <c>tools/gerar-zonas-rascunho.cs</c>), copiados de <c>data/</c>
/// para a saída dos testes.
/// </summary>
public class TharnDraftZonesTests
{
    private const string Vila = "vila-de-tharn";
    private const string Pastos = "pastos-do-moinho";
    private const string Vau = "vau-do-tharn";
    private const int ZoneSize = 160;

    private static readonly string ZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

    private static string ZonePath(string name) => Path.Combine(ZonesDir, name + ".tmj");

    private static ZoneMap Load(string name) => TmjZoneReader.ReadFile(ZonePath(name));

    private static ZoneExit ExitTo(ZoneMap map, string zone) =>
        Assert.Single(map.Exits, e => e.DestinationZone == zone);

    [Theory]
    [InlineData(Vila)]
    [InlineData(Pastos)]
    public void Zone_LoadsWith160x160Grid(string name)
    {
        var map = Load(name);

        Assert.Equal(ZoneSize, map.Grid.Width);
        Assert.Equal(ZoneSize, map.Grid.Height);
    }

    [Theory]
    [InlineData(Vila, true)]
    [InlineData(Pastos, false)]
    public void OnlyVila_IsSafeZone(string name, bool expected)
    {
        Assert.Equal(expected, Load(name).IsSafe);
    }

    [Theory]
    [InlineData(Vila)]
    [InlineData(Pastos)]
    public void Zone_UsesProvisionalTilesetAndIsMarkedProvisional(string name)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(ZonePath(name)));
        var root = document.RootElement;

        var tileset = Assert.Single(root.GetProperty("tilesets").EnumerateArray());
        Assert.Equal(1, tileset.GetProperty("firstgid").GetInt32());
        Assert.Equal("../tilesets/provisorio.tsj", tileset.GetProperty("source").GetString());

        var provisional = Assert.Single(
            root.GetProperty("properties").EnumerateArray(),
            p => p.GetProperty("name").GetString() == "provisorio");
        Assert.Equal("bool", provisional.GetProperty("type").GetString());
        Assert.True(provisional.GetProperty("value").GetBoolean());

        foreach (var layer in root.GetProperty("layers").EnumerateArray())
        {
            Assert.False(layer.TryGetProperty("encoding", out _));
            Assert.False(layer.TryGetProperty("compression", out _));
        }
    }

    [Theory]
    [InlineData(Vila)]
    [InlineData(Pastos)]
    public void DrawnGids_AllExistInProvisionalTileset(string name)
    {
        var mapPath = $"data/zones/{name}.tmj";
        var map = Load(name);
        var tileset = Assert.Single(map.Tilesets);
        var tilesetPath = ZoneAssets.ResolveRelativePath(mapPath, tileset.Source);
        Assert.Equal("data/tilesets/provisorio.tsj", tilesetPath);
        var provisional = TsjTilesetReader.ReadFile(Path.Combine(AppContext.BaseDirectory, tilesetPath));
        Assert.Equal("data/tilesets/provisorio.png", ZoneAssets.ResolveRelativePath(tilesetPath, provisional.Image));

        foreach (var layer in new[] { map.Ground, map.Decoration })
        {
            for (var y = 0; y < layer.Height; y++)
            {
                for (var x = 0; x < layer.Width; x++)
                {
                    var tile = ZoneAssets.SplitGid(layer.GetGid(x, y), map.Tilesets, mapPath);
                    if (tile is { } found)
                    {
                        Assert.True(
                            provisional.Contains(found.LocalId),
                            $"Tile ({x}, {y}) de '{name}' usa o id local {found.LocalId}, fora do tileset provisório.");
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(Vila)]
    [InlineData(Pastos)]
    public void BlockedTiles_AllHaveSomethingDrawn(string name)
    {
        var map = Load(name);

        for (var y = 0; y < map.Grid.Height; y++)
        {
            for (var x = 0; x < map.Grid.Width; x++)
            {
                if (map.Grid.IsBlocked(x, y))
                {
                    Assert.True(
                        map.Ground.GetGid(x, y) != 0 || map.Decoration.GetGid(x, y) != 0,
                        $"Tile ({x}, {y}) de '{name}' bloqueia, mas não tem nada desenhado em 'chao' nem em 'decoracao'.");
                }
            }
        }
    }

    [Fact]
    public void TilesetPng_Is160x32()
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", "tilesets", "provisorio.png"));

        Assert.True(bytes.Length > 24);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, bytes[..8]);
        Assert.Equal("IHDR"u8.ToArray(), bytes[12..16]);
        Assert.Equal(160, ReadBigEndian(bytes, 16));
        Assert.Equal(32, ReadBigEndian(bytes, 20));
    }

    [Fact]
    public void Vila_HasOneEntryAndOneRespawn_FreeAndInsidePalisade()
    {
        var map = Load(Vila);

        var entry = Assert.Single(map.Points, p => p.Type == ZonePointType.Entry);
        var respawn = Assert.Single(map.Points, p => p.Type == ZonePointType.Respawn);

        foreach (var point in new[] { entry, respawn })
        {
            Assert.False(map.Grid.IsBlocked(point.X, point.Y));
            Assert.InRange(point.X, 41, 118);
            Assert.InRange(point.Y, 41, 118);
        }
    }

    [Fact]
    public void Vila_PalisadeSurroundsVillageWithNorthGate()
    {
        var map = Load(Vila);
        var gid = CollisionGids(Vila);

        for (var i = 40; i <= 119; i++)
        {
            var inGate = i >= 78 && i <= 81;
            Assert.Equal(inGate ? 0u : 5u, gid[40, i]);
            Assert.Equal(5u, gid[119, i]);
            Assert.Equal(5u, gid[i, 40]);
            Assert.Equal(5u, gid[i, 119]);
        }

        for (var x = 78; x <= 81; x++)
        {
            Assert.False(map.Grid.IsBlocked(x, 40));
        }
    }

    [Fact]
    public void Vila_HasRiverOnWestSide()
    {
        var gid = CollisionGids(Vila);

        for (var y = 0; y < ZoneSize; y++)
        {
            for (var x = 0; x <= 11; x++)
            {
                Assert.Equal(3u, gid[y, x]);
            }
        }
    }

    [Fact]
    public void Vila_HasNorthExitToPastos()
    {
        var map = Load(Vila);

        var exit = Assert.Single(map.Exits);
        Assert.Equal(Pastos, exit.DestinationZone);
        Assert.Equal(0, exit.Y);
    }

    [Fact]
    public void Pastos_HasMillAndFencesWithCollision()
    {
        var gid = CollisionGids(Pastos);

        for (var y = 60; y <= 65; y++)
        {
            for (var x = 100; x <= 105; x++)
            {
                Assert.Equal(4u, gid[y, x]);
            }
        }

        Assert.Equal(5u, gid[40, 20]);
        Assert.Equal(0u, gid[40, 39]);
        Assert.Equal(5u, gid[90, 120]);
        Assert.Equal(0u, gid[109, 120]);
        Assert.Equal(5u, gid[120, 70]);
        Assert.Equal(0u, gid[120, 49]);
    }

    [Fact]
    public void Pastos_HasSouthExitToVilaAndReservedNorthExitToVau()
    {
        var map = Load(Pastos);

        Assert.Equal(2, map.Exits.Count);

        var south = ExitTo(map, Vila);
        Assert.Equal(ZoneSize, south.Y + south.Height);

        var north = ExitTo(map, Vau);
        Assert.Equal(0, north.Y);
    }

    [Fact]
    public void Pastos_NorthExitIsReservedAndVauFileDoesNotExist()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(ZonePath(Pastos)));
        var saidas = Assert.Single(
            document.RootElement.GetProperty("layers").EnumerateArray(),
            l => l.GetProperty("name").GetString() == "saidas");

        foreach (var exit in saidas.GetProperty("objects").EnumerateArray())
        {
            var properties = exit.GetProperty("properties").EnumerateArray().ToList();
            var zone = properties.Single(p => p.GetProperty("name").GetString() == "destino_zona")
                .GetProperty("value").GetString();
            var reserved = properties.SingleOrDefault(p => p.GetProperty("name").GetString() == "reservada");
            var isReserved = reserved.ValueKind == JsonValueKind.Object
                && reserved.GetProperty("type").GetString() == "bool"
                && reserved.GetProperty("value").GetBoolean();

            Assert.Equal(zone == Vau, isReserved);
        }

        Assert.False(File.Exists(ZonePath(Vau)));
    }

    [Theory]
    [InlineData(Vila, Pastos)]
    [InlineData(Pastos, Vila)]
    public void ExitDestination_IsFreeInsideTargetAndInFrontOfReturnExit(string from, string to)
    {
        var exit = ExitTo(Load(from), to);
        var target = Load(to);

        Assert.InRange(exit.DestinationX, 0, target.Grid.Width - 1);
        Assert.InRange(exit.DestinationY, 0, target.Grid.Height - 1);
        Assert.False(target.Grid.IsBlocked(exit.DestinationX, exit.DestinationY));

        var back = ExitTo(target, from);
        Assert.InRange(exit.DestinationX, back.X, back.X + back.Width - 1);
        if (back.Y == 0)
        {
            Assert.True(exit.DestinationY > back.Y + back.Height - 1);
        }
        else
        {
            Assert.Equal(target.Grid.Height, back.Y + back.Height);
            Assert.True(exit.DestinationY < back.Y);
        }
    }

    [Theory]
    [InlineData(Vila, Pastos)]
    [InlineData(Pastos, Vila)]
    public void ExitDestination_IsAtLeastTwoTilesFromEveryTargetExit(string from, string to)
    {
        var exit = ExitTo(Load(from), to);
        var target = Load(to);

        foreach (var other in target.Exits)
        {
            Assert.True(
                ChebyshevToRect(exit.DestinationX, exit.DestinationY, other) >= 2,
                $"Destino ({exit.DestinationX}, {exit.DestinationY}) em '{to}' está a menos de 2 tiles da saída para '{other.DestinationZone}'.");
        }
    }

    [Theory]
    [InlineData(Vila)]
    [InlineData(Pastos)]
    public void ExitTiles_AreFree(string name)
    {
        var map = Load(name);

        foreach (var exit in map.Exits)
        {
            for (var y = exit.Y; y < exit.Y + exit.Height; y++)
            {
                for (var x = exit.X; x < exit.X + exit.Width; x++)
                {
                    Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) da saída para '{exit.DestinationZone}' está bloqueado.");
                }
            }
        }
    }

    [Fact]
    public void Vila_EntryArrivalAndExitConnectToEachOtherAndToRespawn()
    {
        var vila = Load(Vila);
        var pastos = Load(Pastos);

        var entry = vila.Points.Single(p => p.Type == ZonePointType.Entry);
        var respawn = vila.Points.Single(p => p.Type == ZonePointType.Respawn);
        var exit = ExitTo(vila, Pastos);
        var arrival = ExitTo(pastos, Vila);

        var fromEntry = Reachable(vila.Grid, entry.X, entry.Y);
        Assert.True(TouchesExit(fromEntry, exit), "Sem caminho livre da entrada até a saída norte da Vila.");

        var fromRespawn = Reachable(vila.Grid, respawn.X, respawn.Y);
        Assert.True(TouchesExit(fromRespawn, exit), "Sem caminho livre do renascimento até a saída norte da Vila.");
        Assert.True(fromRespawn[arrival.DestinationY, arrival.DestinationX], "Sem caminho livre do ponto de chegada na Vila até o renascimento.");
    }

    [Fact]
    public void Pastos_ArrivalConnectsToBothExits()
    {
        var pastos = Load(Pastos);
        var arrival = ExitTo(Load(Vila), Pastos);

        var reachable = Reachable(pastos.Grid, arrival.DestinationX, arrival.DestinationY);

        foreach (var exit in pastos.Exits)
        {
            Assert.True(TouchesExit(reachable, exit), $"Sem caminho livre da chegada até a saída para '{exit.DestinationZone}'.");
        }
    }

    [Fact]
    public void Vila_HasNoMonsterPoint()
    {
        Assert.DoesNotContain(Load(Vila).Points, p => p.Type == ZonePointType.Monster);
    }

    [Fact]
    public void Vila_HasCaptainMarethOnAFreeTileOutsideExits_ResolvedAgainstRealData()
    {
        var map = Load(Vila);

        var npc = Assert.Single(map.Points, p => p.Type == ZonePointType.Npc && p.Id == "mareth-ivenn");
        Assert.Equal(new ZonePoint(84, 76, ZonePointType.Npc, "mareth-ivenn"), npc);
        Assert.False(map.Grid.IsBlocked(npc.X, npc.Y));
        Assert.DoesNotContain(map.Exits, e => ChebyshevToRect(npc.X, npc.Y, e) == 0);
        Assert.True(TestGameData.Real.TryGetNpc(npc.Id, out var data), $"Id '{npc.Id}' fora de data/npcs.json.");
        Assert.Equal("Capitã Mareth Ivenn", data.Name);

        var zone = Valdren.Server.World.Zone.FromMap(
            Vila, map, new FakeClock(), new RecordingSessionControl(), gameData: TestGameData.Real);
        var entity = Assert.Single(zone.NpcEntityIds, id => zone.TryGetNpcId(id, out var npcId) && npcId == "mareth-ivenn");
        Assert.True(zone.TryGetEntityById(entity, out var info));
        Assert.Equal(
            ("Capitã Mareth Ivenn", 84, 76, Valdren.Shared.Messages.EntityKind.Npc),
            (info.Name, info.X, info.Y, info.Kind));
    }

    /// <summary>
    /// Os quatro mestres de classe na fileira 86 do terreiro (posições
    /// provisórias de
    /// <c>docs/design/2026-12-02-valores-provisorios-mestres-e-barra-de-skills.md</c>).
    /// </summary>
    [Fact]
    public void Vila_HasTheFourClassMastersOnFreeTilesOutsideExits()
    {
        var map = Load(Vila);

        string[] others = ["mareth-ivenn", "quadro-de-avisos-tharn", "irmao-doran", "olna-ferreira", "velho-tobias"];
        var masters = map.Points
            .Where(p => p.Type == ZonePointType.Npc && !others.Contains(p.Id))
            .ToArray();
        Assert.Equal(
            new[]
            {
                new ZonePoint(74, 86, ZonePointType.Npc, "mestre-bram"),
                new ZonePoint(77, 86, ZonePointType.Npc, "mestra-kaela"),
                new ZonePoint(83, 86, ZonePointType.Npc, "mestre-velmor"),
                new ZonePoint(86, 86, ZonePointType.Npc, "irma-ilsa"),
            },
            masters);
        Assert.All(masters, p =>
        {
            Assert.False(map.Grid.IsBlocked(p.X, p.Y), p.Id);
            Assert.DoesNotContain(map.Exits, e => ChebyshevToRect(p.X, p.Y, e) == 0);
            Assert.True(TestGameData.Real.TryGetNpc(p.Id, out _), $"Id '{p.Id}' fora de data/npcs.json.");
        });

        var zone = Valdren.Server.World.Zone.FromMap(
            Vila, map, new FakeClock(), new RecordingSessionControl(), gameData: TestGameData.Real);
        Assert.Equal(9, zone.NpcEntityIds.Count);
    }

    /// <summary>
    /// Irmão Doran, Olna e o Velho Tobias no terreiro (posições provisórias de
    /// <c>docs/design/2026-12-02-valores-provisorios-npcs-da-vila.md</c>).
    /// </summary>
    [Theory]
    [InlineData("irmao-doran", 74, 72, "Irmão Doran")]
    [InlineData("olna-ferreira", 88, 80, "Olna, a ferreira")]
    [InlineData("velho-tobias", 86, 72, "Velho Tobias")]
    public void Vila_HasTheVillageFolkOnFreeTilesOutsideExits_ResolvedAgainstRealData(
        string npcId, int x, int y, string name)
    {
        var map = Load(Vila);

        var point = Assert.Single(map.Points, p => p.Type == ZonePointType.Npc && p.Id == npcId);
        Assert.Equal(new ZonePoint(x, y, ZonePointType.Npc, npcId), point);
        Assert.False(map.Grid.IsBlocked(x, y));
        Assert.DoesNotContain(map.Exits, e => ChebyshevToRect(x, y, e) == 0);
        Assert.True(TestGameData.Real.TryGetNpc(npcId, out var data), $"Id '{npcId}' fora de data/npcs.json.");
        Assert.Equal(name, data.Name);

        var zone = Valdren.Server.World.Zone.FromMap(
            Vila, map, new FakeClock(), new RecordingSessionControl(), gameData: TestGameData.Real);
        var entity = Assert.Single(zone.NpcEntityIds, id => zone.TryGetNpcId(id, out var found) && found == npcId);
        Assert.True(zone.TryGetEntityById(entity, out var info));
        Assert.Equal((name, x, y, Valdren.Shared.Messages.EntityKind.Npc), (info.Name, info.X, info.Y, info.Kind));
    }

    /// <summary>
    /// O quadro de avisos no terreiro (posição provisória de
    /// <c>docs/design/2026-12-02-valores-provisorios-quadro-de-avisos.md</c>):
    /// na rede é um NPC como os outros.
    /// </summary>
    [Fact]
    public void Vila_HasTheNoticeBoardOnAFreeTileOutsideExits_ResolvedAgainstRealData()
    {
        var map = Load(Vila);

        var board = Assert.Single(map.Points, p => p.Type == ZonePointType.Npc && p.Id == "quadro-de-avisos-tharn");
        Assert.Equal(new ZonePoint(76, 76, ZonePointType.Npc, "quadro-de-avisos-tharn"), board);
        Assert.False(map.Grid.IsBlocked(board.X, board.Y));
        Assert.DoesNotContain(map.Exits, e => ChebyshevToRect(board.X, board.Y, e) == 0);
        Assert.True(TestGameData.Real.TryGetNpc(board.Id, out var data), $"Id '{board.Id}' fora de data/npcs.json.");
        Assert.Equal(("Quadro de avisos", NpcKind.NoticeBoard), (data.Name, data.Kind));

        var zone = Valdren.Server.World.Zone.FromMap(
            Vila, map, new FakeClock(), new RecordingSessionControl(), gameData: TestGameData.Real);
        var entity = Assert.Single(zone.NpcEntityIds, id => zone.TryGetNpcId(id, out var npcId) && npcId == board.Id);
        Assert.True(zone.TryGetEntityById(entity, out var info));
        Assert.Equal(
            ("Quadro de avisos", 76, 76, Valdren.Shared.Messages.EntityKind.Npc),
            (info.Name, info.X, info.Y, info.Kind));
    }

    [Fact]
    public void Pastos_HasNoNpcPoint()
    {
        Assert.DoesNotContain(Load(Pastos).Points, p => p.Type == ZonePointType.Npc);
    }

    [Fact]
    public void Pastos_HasTheSixProvisionalMonsterPoints()
    {
        var points = Load(Pastos).Points.Where(p => p.Type == ZonePointType.Monster).ToArray();

        Assert.Equal(
            new[]
            {
                new ZonePoint(110, 140, ZonePointType.Monster, "coelho-de-chifre", 3, 3, 1),
                new ZonePoint(30, 138, ZonePointType.Monster, "coelho-de-chifre", 2, 3, 2),
                new ZonePoint(40, 85, ZonePointType.Monster, "javali-do-campo", 2, 3, 2),
                new ZonePoint(125, 70, ZonePointType.Monster, "javali-do-campo", 2, 3, 3),
                new ZonePoint(60, 20, ZonePointType.Monster, "saqueador", 3, 2, 2),
                new ZonePoint(110, 25, ZonePointType.Monster, "saqueador", 2, 2, 3),
            },
            points);
    }

    [Fact]
    public void Pastos_MonsterPoints_MatchDataAndHaveFreeTilesInRadius()
    {
        var map = Load(Pastos);
        var wanderExtra = new Valdren.Server.World.MonsterAiOptions().WanderExtraRadiusTiles;

        foreach (var point in map.Points.Where(p => p.Type == ZonePointType.Monster))
        {
            Assert.True(TestGameData.Real.TryGetMonster(point.Id, out var monster), $"Id '{point.Id}' fora de data/monsters.json.");
            Assert.NotNull(point.Level);
            Assert.InRange(point.Level!.Value, monster.MinLevel, monster.MaxLevel);

            // Todo o raio de vagar é livre e fora das saídas.
            var reach = point.Radius + wanderExtra;
            for (var y = point.Y - reach; y <= point.Y + reach; y++)
            {
                for (var x = point.X - reach; x <= point.X + reach; x++)
                {
                    Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) do ponto de '{point.Id}' está bloqueado.");
                    Assert.DoesNotContain(map.Exits, e => ChebyshevToRect(x, y, e) == 0);
                }
            }
        }
    }

    [Fact]
    public void Pastos_SaqueadoresComeInGroupsOfTwoOrThree()
    {
        var groups = Load(Pastos).Points.Where(p => p.Type == ZonePointType.Monster && p.Id == "saqueador").ToArray();

        Assert.NotEmpty(groups);
        Assert.All(groups, p => Assert.InRange(p.Quantity, 2, 3));
    }

    [Fact]
    public void Pastos_MonsterPoints_AreOutsideTheAreaOfInterestOfTheArrival()
    {
        var map = Load(Pastos);
        var arrival = ExitTo(Load(Vila), Pastos);
        var sectors = new Valdren.Server.World.SectorGrid(map.Grid.Width, map.Grid.Height, Valdren.Server.World.ZoneOptions.DefaultSectorSize);
        var wanderExtra = new Valdren.Server.World.MonsterAiOptions().WanderExtraRadiusTiles;

        foreach (var point in map.Points.Where(p => p.Type == ZonePointType.Monster))
        {
            var reach = point.Radius + wanderExtra;
            for (var y = point.Y - reach; y <= point.Y + reach; y++)
            {
                for (var x = point.X - reach; x <= point.X + reach; x++)
                {
                    Assert.False(
                        sectors.IsInRange(arrival.DestinationX, arrival.DestinationY, x, y),
                        $"Tile ({x}, {y}) do ponto de '{point.Id}' fica na área de interesse da chegada.");
                }
            }
        }
    }

    private static int ReadBigEndian(byte[] bytes, int offset) =>
        (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];

    private static int ChebyshevToRect(int x, int y, ZoneExit rect)
    {
        var dx = Math.Max(Math.Max(rect.X - x, 0), x - (rect.X + rect.Width - 1));
        var dy = Math.Max(Math.Max(rect.Y - y, 0), y - (rect.Y + rect.Height - 1));
        return Math.Max(dx, dy);
    }

    /// <summary>Tiles alcançáveis a partir de um tile livre, andando em 4 direções.</summary>
    private static bool[,] Reachable(ZoneGrid grid, int startX, int startY)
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
                if (nx < 0 || ny < 0 || nx >= grid.Width || ny >= grid.Height || seen[ny, nx] || grid.IsBlocked(nx, ny))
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

    /// <summary>GIDs da camada <c>colisao</c>, indexados por [fileira, coluna].</summary>
    private static uint[,] CollisionGids(string name)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(ZonePath(name)));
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
}
