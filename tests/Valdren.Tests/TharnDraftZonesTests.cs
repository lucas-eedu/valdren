using System.Text.Json;
using Valdren.Shared.Data;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Confere os rascunhos provisórios das seis zonas dos Campos de Tharn (Vila de
/// Tharn, Pastos do Moinho, Vau do Tharn, Colinas do Vigia, Granjas Queimadas e
/// Orla da Mata, gerados por <c>tools/gerar-zonas-rascunho.cs</c>), copiados de
/// <c>data/</c> para a saída dos testes. Os testes específicos do Vau, das Colinas,
/// das Granjas e da Orla ficam em <see cref="VauDoTharnZoneTests"/>,
/// <see cref="ColinasDoVigiaZoneTests"/>, <see cref="GranjasQueimadasZoneTests"/> e
/// <see cref="OrlaDaMataZoneTests"/>.
/// </summary>
public class TharnDraftZonesTests
{
    private const string Vila = "vila-de-tharn";
    private const string Pastos = "pastos-do-moinho";
    private const string Vau = "vau-do-tharn";
    private const string Colinas = "colinas-do-vigia";
    private const string Granjas = "granjas-queimadas";
    private const string Orla = "orla-da-mata";
    private const int ZoneSize = 160;

    private static readonly string ZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

    private static string ZonePath(string name) => Path.Combine(ZonesDir, name + ".tmj");

    private static ZoneMap Load(string name) => TmjZoneReader.ReadFile(ZonePath(name));

    private static ZoneExit ExitTo(ZoneMap map, string zone) =>
        Assert.Single(map.Exits, e => e.DestinationZone == zone);

    [Theory]
    [InlineData(Vila)]
    [InlineData(Pastos)]
    [InlineData(Vau)]
    [InlineData(Colinas)]
    [InlineData(Granjas)]
    [InlineData(Orla)]
    public void Zone_LoadsWith160x160Grid(string name)
    {
        var map = Load(name);

        Assert.Equal(ZoneSize, map.Grid.Width);
        Assert.Equal(ZoneSize, map.Grid.Height);
    }

    [Theory]
    [InlineData(Vila, true)]
    [InlineData(Pastos, false)]
    [InlineData(Vau, false)]
    [InlineData(Colinas, false)]
    [InlineData(Granjas, false)]
    [InlineData(Orla, false)]
    public void OnlyVila_IsSafeZone(string name, bool expected)
    {
        Assert.Equal(expected, Load(name).IsSafe);
    }

    [Theory]
    [InlineData(Vila)]
    [InlineData(Pastos)]
    [InlineData(Vau)]
    [InlineData(Colinas)]
    [InlineData(Granjas)]
    [InlineData(Orla)]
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
    [InlineData(Vau)]
    [InlineData(Colinas)]
    [InlineData(Granjas)]
    [InlineData(Orla)]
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
    [InlineData(Vau)]
    [InlineData(Colinas)]
    [InlineData(Granjas)]
    [InlineData(Orla)]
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
    public void TilesetPng_Is224x32()
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", "tilesets", "provisorio.png"));

        Assert.True(bytes.Length > 24);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, bytes[..8]);
        Assert.Equal("IHDR"u8.ToArray(), bytes[12..16]);
        Assert.Equal(224, ReadBigEndian(bytes, 16));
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
    public void Pastos_HasSouthExitToVilaAndNorthExitToVau()
    {
        var map = Load(Pastos);

        Assert.Equal(2, map.Exits.Count);

        var south = ExitTo(map, Vila);
        Assert.Equal(ZoneSize, south.Y + south.Height);

        var north = ExitTo(map, Vau);
        Assert.Equal(0, north.Y);
        Assert.Equal((80, 155), (north.DestinationX, north.DestinationY));
    }

    [Fact]
    public void Pastos_NoExitIsReservedAndVauFileExists()
    {
        var reserved = ReservedByDestination(Pastos);

        Assert.Equal(2, reserved.Count);
        Assert.Contains(Vau, reserved.Keys);
        Assert.All(reserved, pair => Assert.False(pair.Value, $"Saída dos Pastos para '{pair.Key}' marcada como reservada."));
        Assert.True(File.Exists(ZonePath(Vau)));
    }

    /// <summary>
    /// Destino de cada saída da zona e se ela tem a propriedade
    /// <c>reservada</c> = true, lidos direto do <c>.tmj</c>.
    /// </summary>
    internal static Dictionary<string, bool> ReservedByDestination(string name)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(ZonePath(name)));
        var saidas = Assert.Single(
            document.RootElement.GetProperty("layers").EnumerateArray(),
            l => l.GetProperty("name").GetString() == "saidas");

        var result = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var exit in saidas.GetProperty("objects").EnumerateArray())
        {
            var properties = exit.GetProperty("properties").EnumerateArray().ToList();
            var zone = properties.Single(p => p.GetProperty("name").GetString() == "destino_zona")
                .GetProperty("value").GetString()!;
            var reserved = properties.SingleOrDefault(p => p.GetProperty("name").GetString() == "reservada");
            result.Add(zone, reserved.ValueKind == JsonValueKind.Object
                && reserved.GetProperty("type").GetString() == "bool"
                && reserved.GetProperty("value").GetBoolean());
        }

        return result;
    }

    [Theory]
    [InlineData(Vila, Pastos)]
    [InlineData(Pastos, Vila)]
    [InlineData(Pastos, Vau)]
    [InlineData(Vau, Pastos)]
    [InlineData(Vau, Colinas)]
    [InlineData(Colinas, Vau)]
    [InlineData(Vau, Granjas)]
    [InlineData(Granjas, Vau)]
    [InlineData(Colinas, Granjas)]
    [InlineData(Granjas, Colinas)]
    [InlineData(Colinas, Orla)]
    [InlineData(Orla, Colinas)]
    [InlineData(Granjas, Orla)]
    [InlineData(Orla, Granjas)]
    public void ExitDestination_IsFreeInsideTargetAndInFrontOfReturnExit(string from, string to)
    {
        var exit = ExitTo(Load(from), to);
        var target = Load(to);

        Assert.InRange(exit.DestinationX, 0, target.Grid.Width - 1);
        Assert.InRange(exit.DestinationY, 0, target.Grid.Height - 1);
        Assert.False(target.Grid.IsBlocked(exit.DestinationX, exit.DestinationY));

        var back = ExitTo(target, from);
        if (back.Y == 0)
        {
            Assert.InRange(exit.DestinationX, back.X, back.X + back.Width - 1);
            Assert.True(exit.DestinationY > back.Y + back.Height - 1);
        }
        else if (back.Y + back.Height == target.Grid.Height)
        {
            Assert.InRange(exit.DestinationX, back.X, back.X + back.Width - 1);
            Assert.True(exit.DestinationY < back.Y);
        }
        else if (back.X == 0)
        {
            Assert.InRange(exit.DestinationY, back.Y, back.Y + back.Height - 1);
            Assert.True(exit.DestinationX > back.X + back.Width - 1);
        }
        else if (back.X + back.Width == target.Grid.Width)
        {
            Assert.InRange(exit.DestinationY, back.Y, back.Y + back.Height - 1);
            Assert.True(exit.DestinationX < back.X);
        }
        else
        {
            Assert.Fail($"A saída de '{to}' para '{from}' não fica em nenhuma borda.");
        }
    }

    [Theory]
    [InlineData(Vila, Pastos)]
    [InlineData(Pastos, Vila)]
    [InlineData(Pastos, Vau)]
    [InlineData(Vau, Pastos)]
    [InlineData(Vau, Colinas)]
    [InlineData(Colinas, Vau)]
    [InlineData(Vau, Granjas)]
    [InlineData(Granjas, Vau)]
    [InlineData(Colinas, Granjas)]
    [InlineData(Granjas, Colinas)]
    [InlineData(Colinas, Orla)]
    [InlineData(Orla, Colinas)]
    [InlineData(Granjas, Orla)]
    [InlineData(Orla, Granjas)]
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
    [InlineData(Vau)]
    [InlineData(Colinas)]
    [InlineData(Granjas)]
    [InlineData(Orla)]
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
        Assert.Equal(new ZonePoint(88, 65, ZonePointType.Npc, "mareth-ivenn"), npc);
        Assert.False(map.Grid.IsBlocked(npc.X, npc.Y));
        Assert.DoesNotContain(map.Exits, e => ChebyshevToRect(npc.X, npc.Y, e) == 0);
        Assert.True(TestGameData.Real.TryGetNpc(npc.Id, out var data), $"Id '{npc.Id}' fora de data/npcs.json.");
        Assert.Equal("Capitã Mareth Ivenn", data.Name);

        var zone = Valdren.Server.World.Zone.FromMap(
            Vila, map, new FakeClock(), new RecordingSessionControl(), gameData: TestGameData.Real);
        var entity = Assert.Single(zone.NpcEntityIds, id => zone.TryGetNpcId(id, out var npcId) && npcId == "mareth-ivenn");
        Assert.True(zone.TryGetEntityById(entity, out var info));
        Assert.Equal(
            ("Capitã Mareth Ivenn", 88, 65, Valdren.Shared.Messages.EntityKind.Npc),
            (info.Name, info.X, info.Y, info.Kind));
    }

    /// <summary>
    /// Os quatro mestres de classe na fileira 102 do pátio dos mestres (posições
    /// provisórias de
    /// <c>docs/design/2026-12-02-valores-provisorios-vila-e-pastos.md</c>).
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
                new ZonePoint(70, 102, ZonePointType.Npc, "mestre-bram"),
                new ZonePoint(75, 102, ZonePointType.Npc, "mestra-kaela"),
                new ZonePoint(84, 102, ZonePointType.Npc, "mestre-velmor"),
                new ZonePoint(89, 102, ZonePointType.Npc, "irma-ilsa"),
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
    /// Irmão Doran, Olna e o Velho Tobias na frente do templo, da forja e da casa
    /// (posições provisórias de
    /// <c>docs/design/2026-12-02-valores-provisorios-vila-e-pastos.md</c>).
    /// </summary>
    [Theory]
    [InlineData("irmao-doran", 67, 65, "Irmão Doran")]
    [InlineData("olna-ferreira", 95, 77, "Olna, a ferreira")]
    [InlineData("velho-tobias", 97, 99, "Velho Tobias")]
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
    /// O quadro de avisos na borda norte do terreiro (posição provisória de
    /// <c>docs/design/2026-12-02-valores-provisorios-vila-e-pastos.md</c>):
    /// na rede é um NPC como os outros.
    /// </summary>
    [Fact]
    public void Vila_HasTheNoticeBoardOnAFreeTileOutsideExits_ResolvedAgainstRealData()
    {
        var map = Load(Vila);

        var board = Assert.Single(map.Points, p => p.Type == ZonePointType.Npc && p.Id == "quadro-de-avisos-tharn");
        Assert.Equal(new ZonePoint(84, 71, ZonePointType.Npc, "quadro-de-avisos-tharn"), board);
        Assert.False(map.Grid.IsBlocked(board.X, board.Y));
        Assert.DoesNotContain(map.Exits, e => ChebyshevToRect(board.X, board.Y, e) == 0);
        Assert.True(TestGameData.Real.TryGetNpc(board.Id, out var data), $"Id '{board.Id}' fora de data/npcs.json.");
        Assert.Equal(("Quadro de avisos", NpcKind.NoticeBoard), (data.Name, data.Kind));

        var zone = Valdren.Server.World.Zone.FromMap(
            Vila, map, new FakeClock(), new RecordingSessionControl(), gameData: TestGameData.Real);
        var entity = Assert.Single(zone.NpcEntityIds, id => zone.TryGetNpcId(id, out var npcId) && npcId == board.Id);
        Assert.True(zone.TryGetEntityById(entity, out var info));
        Assert.Equal(
            ("Quadro de avisos", 84, 71, Valdren.Shared.Messages.EntityKind.Npc),
            (info.Name, info.X, info.Y, info.Kind));
    }

    [Fact]
    public void Pastos_HasNoNpcPoint()
    {
        Assert.DoesNotContain(Load(Pastos).Points, p => p.Type == ZonePointType.Npc);
    }

    /// <summary>
    /// Os 12 pontos de monstro da distribuição da tarefa 8.1e, na ordem dos ids
    /// de objeto (valores provisórios de
    /// <c>docs/design/2026-12-02-valores-provisorios-vila-e-pastos.md</c>).
    /// </summary>
    [Fact]
    public void Pastos_HasTheTwelveMonsterPoints()
    {
        var points = Load(Pastos).Points.Where(p => p.Type == ZonePointType.Monster).ToArray();

        Assert.Equal(
            new[]
            {
                new ZonePoint(110, 142, ZonePointType.Monster, "coelho-de-chifre", 3, 3, 1),
                new ZonePoint(30, 140, ZonePointType.Monster, "coelho-de-chifre", 3, 3, 1),
                new ZonePoint(130, 125, ZonePointType.Monster, "coelho-de-chifre", 3, 3, 2),
                new ZonePoint(20, 110, ZonePointType.Monster, "coelho-de-chifre", 2, 3, 2),
                new ZonePoint(40, 85, ZonePointType.Monster, "javali-do-campo", 2, 3, 2),
                new ZonePoint(60, 100, ZonePointType.Monster, "javali-do-campo", 2, 3, 2),
                new ZonePoint(125, 70, ZonePointType.Monster, "javali-do-campo", 2, 3, 3),
                new ZonePoint(140, 100, ZonePointType.Monster, "javali-do-campo", 2, 3, 3),
                new ZonePoint(30, 25, ZonePointType.Monster, "saqueador", 2, 2, 2),
                new ZonePoint(60, 20, ZonePointType.Monster, "saqueador", 3, 2, 2),
                new ZonePoint(110, 25, ZonePointType.Monster, "saqueador", 2, 2, 3),
                new ZonePoint(130, 40, ZonePointType.Monster, "saqueador", 3, 2, 3),
            },
            points);
    }

    [Fact]
    public void Pastos_MonsterPoints_FollowTheRegionLayout()
    {
        var points = Load(Pastos).Points.Where(p => p.Type == ZonePointType.Monster).ToArray();

        Assert.All(points, p =>
        {
            Assert.NotNull(p.Level);
            Assert.InRange(p.Level!.Value, 1, 3);
            switch (p.Id)
            {
                case "coelho-de-chifre":
                    Assert.True(p.Y >= 105, $"Coelhos em ({p.X}, {p.Y}) fora do sul dos Pastos.");
                    break;
                case "javali-do-campo":
                    Assert.True(p.Y is >= 60 and <= 110, $"Javalis em ({p.X}, {p.Y}) fora do meio dos Pastos.");
                    break;
                case "saqueador":
                    Assert.True(p.Y <= 45, $"Saqueadores em ({p.X}, {p.Y}) fora do norte dos Pastos.");
                    Assert.InRange(p.Quantity, 2, 3);
                    break;
                default:
                    Assert.Fail($"Monstro '{p.Id}' fora dos monstros dos Pastos.");
                    break;
            }
        });
    }

    /// <summary>
    /// Pontos das missões da região nos Pastos (tarefa 8.5, valores de
    /// <c>docs/design/2026-12-02-valores-provisorios-missoes-secundarias.md</c>):
    /// quatro ervas-de-cicatriz em volta do cercado do moinho, por fora, e o
    /// local do moinho dentro do cercado, em tiles livres, fora de saída e
    /// alcançáveis da chegada da Vila.
    /// </summary>
    [Fact]
    public void Pastos_HasTheHerbsAroundTheMillAndTheMillLocal()
    {
        var map = Load(Pastos);
        var points = map.Points
            .Where(p => p.Type is ZonePointType.Local or ZonePointType.Gather)
            .Where(p => p.Id is "erva-de-cicatriz" or "moinho-abandonado")
            .ToArray();

        Assert.Equal(
            new[]
            {
                new ZonePoint(90, 50, ZonePointType.Gather, "erva-de-cicatriz", RespawnSeconds: 45),
                new ZonePoint(115, 50, ZonePointType.Gather, "erva-de-cicatriz", RespawnSeconds: 45),
                new ZonePoint(90, 75, ZonePointType.Gather, "erva-de-cicatriz", RespawnSeconds: 45),
                new ZonePoint(115, 75, ZonePointType.Gather, "erva-de-cicatriz", RespawnSeconds: 45),
                new ZonePoint(102, 68, ZonePointType.Local, "moinho-abandonado", Radius: 3),
            },
            points);

        static bool InsidePen(int x, int y) => x is > 94 and < 111 && y is > 54 and < 71;
        Assert.All(points.Take(4), p => Assert.False(InsidePen(p.X, p.Y), $"Erva em ({p.X}, {p.Y}) dentro do cercado."));
        Assert.True(InsidePen(points[4].X, points[4].Y), "O local do moinho fora do cercado.");

        var reachable = Reachable(map.Grid, 79, 155);
        Assert.All(points, p =>
        {
            Assert.False(map.Grid.IsBlocked(p.X, p.Y), $"Ponto em ({p.X}, {p.Y}) bloqueado.");
            Assert.True(reachable[p.Y, p.X], $"Ponto em ({p.X}, {p.Y}) fora de alcance.");
            Assert.All(map.Exits, e => Assert.True(ChebyshevToRect(p.X, p.Y, e) >= 1, $"Ponto em ({p.X}, {p.Y}) dentro de saída."));
        });
    }

    /// <summary>
    /// Pontos das missões principais do ato 1 nos Pastos (tarefa 8.4a, valores
    /// de <c>docs/design/2026-12-02-valores-provisorios-missoes-ato-1.md</c>):
    /// a carroça roubada (bloco de madeira) a noroeste, o local dela e quatro
    /// pedras trabalhadas em volta, em tiles livres, fora de saída, alcançáveis
    /// da chegada da Vila e sem sobrepor nenhum outro ponto.
    /// </summary>
    [Fact]
    public void Pastos_HasTheStolenCartWithItsLocalAndTheWorkedStones()
    {
        var map = Load(Pastos);
        var points = map.Points.Where(p => p.Id is "carroca-roubada" or "pedra-trabalhada").ToArray();

        Assert.Equal(
            new[]
            {
                new ZonePoint(45, 30, ZonePointType.Local, "carroca-roubada", Radius: 3),
                new ZonePoint(42, 27, ZonePointType.Gather, "pedra-trabalhada", RespawnSeconds: 30),
                new ZonePoint(49, 27, ZonePointType.Gather, "pedra-trabalhada", RespawnSeconds: 30),
                new ZonePoint(42, 30, ZonePointType.Gather, "pedra-trabalhada", RespawnSeconds: 30),
                new ZonePoint(49, 30, ZonePointType.Gather, "pedra-trabalhada", RespawnSeconds: 30),
            },
            points);

        // A carroça: bloco de madeira de 4 × 2 tiles, ao norte da cerca caída da fileira 40.
        var gid = CollisionGids(Pastos);
        for (var x = 44; x <= 47; x++)
        {
            for (var y = 27; y <= 28; y++)
            {
                Assert.True(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) da carroça livre.");
                Assert.Equal(5u, gid[y, x]);
            }
        }

        var reachable = Reachable(map.Grid, 79, 155);
        Assert.All(points, p =>
        {
            Assert.False(map.Grid.IsBlocked(p.X, p.Y), $"Ponto em ({p.X}, {p.Y}) bloqueado.");
            Assert.True(reachable[p.Y, p.X], $"Ponto em ({p.X}, {p.Y}) fora de alcance.");
            Assert.All(map.Exits, e => Assert.True(ChebyshevToRect(p.X, p.Y, e) >= 1, $"Ponto em ({p.X}, {p.Y}) dentro de saída."));
            Assert.Single(map.Points, o => o.X == p.X && o.Y == p.Y);
        });
    }

    [Fact]
    public void Pastos_MillHasABrokenPenWithFourOpenings()
    {
        var gid = CollisionGids(Pastos);

        static bool IsOpening(int x, int y) =>
            (x is >= 100 and <= 103 && (y == 54 || y == 71))
            || (y is >= 61 and <= 64 && (x == 94 || x == 111));

        for (var i = 0; i <= 17; i++)
        {
            foreach (var (x, y) in new[] { (94 + i, 54), (94 + i, 71), (94, 54 + i), (111, 54 + i) })
            {
                Assert.True(
                    gid[y, x] == (IsOpening(x, y) ? 0u : 5u),
                    $"Tile ({x}, {y}) do cercado do moinho com gid {gid[y, x]}.");
            }
        }

        // Entre o cercado e o moinho fica um corredor livre.
        for (var x = 95; x <= 110; x++)
        {
            Assert.Equal(0u, gid[55, x]);
            Assert.Equal(0u, gid[70, x]);
        }
    }

    /// <summary>
    /// Cada NPC fica na frente da sua construção: o tile "atrás" dele, na
    /// direção da construção, é bloqueado.
    /// </summary>
    [Theory]
    [InlineData("mareth-ivenn", 88, 64)]
    [InlineData("irmao-doran", 67, 64)]
    [InlineData("olna-ferreira", 96, 77)]
    [InlineData("velho-tobias", 98, 99)]
    [InlineData("quadro-de-avisos-tharn", 84, 70)]
    [InlineData("mestre-bram", 70, 103)]
    [InlineData("mestra-kaela", 75, 103)]
    [InlineData("mestre-velmor", 84, 103)]
    [InlineData("irma-ilsa", 89, 103)]
    public void Vila_EachNpcStandsInFrontOfItsBuilding(string npcId, int behindX, int behindY)
    {
        var map = Load(Vila);

        var npc = Assert.Single(map.Points, p => p.Type == ZonePointType.Npc && p.Id == npcId);
        Assert.Equal(1, Math.Abs(npc.X - behindX) + Math.Abs(npc.Y - behindY));
        Assert.False(map.Grid.IsBlocked(npc.X, npc.Y), $"'{npcId}' em ({npc.X}, {npc.Y}) está num tile bloqueado.");
        Assert.True(map.Grid.IsBlocked(behindX, behindY), $"Atrás de '{npcId}', o tile ({behindX}, {behindY}) está livre.");
    }

    [Fact]
    public void Vila_RespawnIsNextToTheTemple()
    {
        var map = Load(Vila);

        var respawn = Assert.Single(map.Points, p => p.Type == ZonePointType.Respawn);
        Assert.Equal((69, 67), (respawn.X, respawn.Y));
        Assert.False(map.Grid.IsBlocked(respawn.X, respawn.Y));

        var doran = Assert.Single(map.Points, p => p.Type == ZonePointType.Npc && p.Id == "irmao-doran");
        Assert.InRange(TileDistance.Chebyshev(respawn.X, respawn.Y, doran.X, doran.Y), 0, 3);
    }

    [Fact]
    public void Vila_PositionsEveryNpcOfTheData()
    {
        var ids = Load(Vila).Points.Where(p => p.Type == ZonePointType.Npc).Select(p => p.Id!).ToArray();

        Assert.Equal(ids.Length, ids.Distinct().Count());
        Assert.Equal(
            TestGameData.Real.Npcs.Select(n => n.Id).Order(StringComparer.Ordinal),
            ids.Order(StringComparer.Ordinal));
        Assert.Equal(9, ids.Length);
    }

    [Fact]
    public void Vila_MasterYardHasOneOpeningFacingTheRoad()
    {
        var gid = CollisionGids(Vila);

        for (var x = 66; x <= 93; x++)
        {
            var opening = x is >= 78 and <= 81;
            Assert.True(gid[94, x] == (opening ? 0u : 5u), $"Tile ({x}, 94) da cerca do pátio com gid {gid[94, x]}.");
            Assert.Equal(5u, gid[108, x]);
        }

        for (var y = 94; y <= 108; y++)
        {
            Assert.Equal(5u, gid[y, 66]);
            Assert.Equal(5u, gid[y, 93]);
        }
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
