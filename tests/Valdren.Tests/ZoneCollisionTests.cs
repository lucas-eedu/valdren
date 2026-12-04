using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Grade combinada pelo <see cref="ZoneCollision"/>: camada <c>colisao</c>
/// somada aos tiles com <c>colide</c> dos tilesets nas camadas de desenho.
/// </summary>
public class ZoneCollisionTests
{
    private const string MapPath = "data/zones/teste.tmj";
    private const int Width = 3;
    private const int Height = 2;

    /// <summary>Bit de espelhamento horizontal do Tiled.</summary>
    private const uint FlipH = 0x80000000;

    /// <summary>Tileset de 4 tiles; os ids informados têm <c>colide</c>.</summary>
    private static ZoneTileset Tileset(params int[] colliding) =>
        new ZoneTileset("a.png", 64, 64, 2, 4, 32, 32, 0, 0) { CollidingTiles = new HashSet<int>(colliding) };

    private static ZoneTileLayer Layer(params uint[] gids) => ZoneTileLayer.FromGids(Width, Height, gids);

    private static ZoneTileLayer Empty() => Layer(new uint[Width * Height]);

    /// <summary>Camada com um único GID no tile (x, y).</summary>
    private static ZoneTileLayer One(int x, int y, uint gid)
    {
        var gids = new uint[Width * Height];
        gids[(y * Width) + x] = gid;
        return Layer(gids);
    }

    private static ZoneMap Map(
        ZoneTileLayer? ground = null,
        ZoneTileLayer? decoration = null,
        ZoneTileLayer? ground2 = null,
        ZoneTileLayer? objects = null,
        ZoneTileLayer? above = null,
        bool[]? collision = null,
        ZoneTilesetRef[]? tilesets = null) =>
        new(
            ZoneGrid.FromBlocked(Width, Height, collision ?? new bool[Width * Height]),
            [],
            [],
            ground ?? Empty(),
            decoration ?? Empty(),
            tilesets ?? [new ZoneTilesetRef(1, "../tilesets/a.tsj")],
            false,
            ground2,
            objects,
            above);

    /// <summary>Tiles bloqueados, em ordem de linha (y) e coluna (x).</summary>
    private static (int, int)[] Blocked(ZoneGrid grid)
    {
        var blocked = new List<(int, int)>();
        for (var y = 0; y < grid.Height; y++)
        {
            for (var x = 0; x < grid.Width; x++)
            {
                if (grid.IsBlocked(x, y))
                {
                    blocked.Add((x, y));
                }
            }
        }

        return blocked.ToArray();
    }

    [Theory]
    [InlineData("chao")]
    [InlineData("chao_2")]
    [InlineData("decoracao")]
    [InlineData("objetos")]
    [InlineData("acima")]
    public void CollidingTile_BlocksInEachDrawLayer(string layerName)
    {
        // GID 3 = id local 2, com 'colide'; GID 2 = id local 1, sem.
        var layer = Layer(0, 3, 0, 2, 0, 0);
        var map = layerName switch
        {
            "chao" => Map(ground: layer),
            "chao_2" => Map(ground2: layer),
            "decoracao" => Map(decoration: layer),
            "objetos" => Map(objects: layer),
            _ => Map(above: layer),
        };

        var result = ZoneCollision.Apply(map, [Tileset(2)], MapPath);

        Assert.Equal(new[] { (1, 0) }, Blocked(result.Grid));
    }

    [Fact]
    public void CollisionLayer_StillBlocksAlone()
    {
        var collision = new[] { false, false, true, false, false, false };

        var result = ZoneCollision.Apply(Map(ground: Layer(1, 1, 1, 1, 1, 1), collision: collision), [Tileset()], MapPath);

        Assert.Equal(new[] { (2, 0) }, Blocked(result.Grid));
    }

    [Fact]
    public void BothSources_AreAdded()
    {
        var collision = new[] { true, false, false, false, false, false };

        var result = ZoneCollision.Apply(
            Map(objects: One(2, 1, 4), collision: collision),
            [Tileset(3)],
            MapPath);

        Assert.Equal(new[] { (0, 0), (2, 1) }, Blocked(result.Grid));
    }

    [Fact]
    public void FlippedGidOfCollidingTile_AlsoBlocks()
    {
        var result = ZoneCollision.Apply(Map(decoration: One(1, 1, FlipH | 2)), [Tileset(1)], MapPath);

        Assert.Equal(new[] { (1, 1) }, Blocked(result.Grid));
    }

    [Fact]
    public void SeveralTilesets_UseTheRightTilesetForEachGid()
    {
        // Primeiro tileset: GIDs 1–4 (nenhum colide). Segundo: GIDs 5–8, o id local 1 (GID 6) colide.
        var tilesets = new[] { new ZoneTilesetRef(1, "../tilesets/a.tsj"), new ZoneTilesetRef(5, "../tilesets/b.tsj") };
        var objects = Layer(2, 6, 0, 0, 5, 0);

        var result = ZoneCollision.Apply(Map(objects: objects, tilesets: tilesets), [Tileset(), Tileset(1)], MapPath);

        Assert.Equal(new[] { (1, 0) }, Blocked(result.Grid));
    }

    [Fact]
    public void FirstTilesetColliding_DoesNotBlockGidsOfTheSecond()
    {
        var tilesets = new[] { new ZoneTilesetRef(1, "../tilesets/a.tsj"), new ZoneTilesetRef(5, "../tilesets/b.tsj") };

        // O id local 1 colide só no primeiro tileset: o GID 2 bloqueia, o GID 6 (id local 1 do segundo) não.
        var result = ZoneCollision.Apply(
            Map(ground: Layer(2, 6, 0, 0, 0, 0), tilesets: tilesets),
            [Tileset(1), Tileset()],
            MapPath);

        Assert.Equal(new[] { (0, 0) }, Blocked(result.Grid));
    }

    [Fact]
    public void GidWithoutTileset_IsRejected()
    {
        var map = Map(objects: One(2, 1, 3), tilesets: [new ZoneTilesetRef(5, "../tilesets/a.tsj")]);

        var ex = Assert.Throws<ZoneFormatException>(() => ZoneCollision.Apply(map, [Tileset()], MapPath));

        Assert.Equal(MapPath, ex.SourceName);
        Assert.Contains("'objetos'", ex.Message);
        Assert.Contains("(2, 1)", ex.Message);
        Assert.Contains("GID 3", ex.Message);
    }

    [Fact]
    public void LocalIdOutsideTileset_IsRejected()
    {
        var map = Map(above: One(0, 1, 9));

        var ex = Assert.Throws<ZoneFormatException>(() => ZoneCollision.Apply(map, [Tileset()], MapPath));

        Assert.Equal(MapPath, ex.SourceName);
        Assert.Contains("'acima'", ex.Message);
        Assert.Contains("(0, 1)", ex.Message);
        Assert.Contains("id local 8", ex.Message);
    }

    [Fact]
    public void TilesetCountDifferentFromMap_IsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => ZoneCollision.Apply(Map(), [], MapPath));
        Assert.Throws<ArgumentException>(() => ZoneCollision.Apply(Map(), [Tileset(), Tileset()], MapPath));
    }

    [Fact]
    public void OldMapWithoutCollidingTiles_KeepsTheSameGrid()
    {
        var collision = new[] { false, true, false, true, false, false };
        var map = Map(ground: Layer(1, 2, 3, 4, 1, 2), decoration: Layer(0, 4, 0, 0, 3, 0), collision: collision);

        var result = ZoneCollision.Apply(map, [Tileset()], MapPath);

        Assert.Equal(Blocked(map.Grid), Blocked(result.Grid));
        Assert.Same(map.Ground, result.Ground);
        Assert.Same(map.Decoration, result.Decoration);
        Assert.Equal(map.Tilesets, result.Tilesets);
    }

    [Fact]
    public void RealZones_KeepTheirCollisionGrid()
    {
        // O tileset provisório não tem tiles com 'colide': a grade de uma zona
        // que usa só ele não muda. As seis zonas dos Campos vêm do gerador v2
        // (a Vila, desde a #146, os Pastos, desde a #147, o Vau, desde a #148,
        // as Colinas, desde a #149, as Granjas, desde a #150, e a Orla, desde a
        // #151) e usam os tilesets LPC, em que a água e as bases dos objetos têm
        // 'colide', e ficam de fora. Hoje nenhuma zona usa só o tileset
        // provisório; o laço fica como guarda para uma zona futura de rascunho.
        var dataDir = Path.Combine(AppContext.BaseDirectory, "data");
        foreach (var file in Directory.GetFiles(Path.Combine(dataDir, "zones"), "*.tmj"))
        {
            var map = TmjZoneReader.ReadFile(file);
            if (map.Tilesets.Any(t => t.Source != "../tilesets/provisorio.tsj"))
            {
                continue;
            }

            var mapPath = ZoneAssets.ZoneResourcePath(Path.GetFileNameWithoutExtension(file));
            var tilesets = ZoneTilesetLoader.LoadAll(
                map,
                mapPath,
                logical => File.ReadAllText(Path.Combine([dataDir, .. logical.Split('/').Skip(1)])));

            var result = ZoneCollision.Apply(map, tilesets, mapPath);

            Assert.Equal(Blocked(map.Grid), Blocked(result.Grid));
        }
    }
}
