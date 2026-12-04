using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Leitura dos tilesets de um mapa pelo <see cref="ZoneTilesetLoader"/>, com
/// um <c>readText</c> falso no lugar dos arquivos.
/// </summary>
public class ZoneTilesetLoaderTests
{
    private const string MapPath = "data/zones/teste.tmj";

    /// <summary>Tileset válido em texto, com a imagem e a quantidade de tiles informadas.</summary>
    private static string Tsj(string image, int tileCount, string tiles = "[]") => $$"""
        {
          "type": "tileset", "tilewidth": 32, "tileheight": 32,
          "columns": {{tileCount}}, "tilecount": {{tileCount}},
          "image": "{{image}}", "imagewidth": {{tileCount * 32}}, "imageheight": 32,
          "tiles": {{tiles}}
        }
        """;

    private static ZoneMap Map(params ZoneTilesetRef[] tilesets) =>
        new(
            ZoneGrid.FromBlocked(1, 1, [false]),
            [],
            [],
            ZoneTileLayer.FromGids(1, 1, [0u]),
            ZoneTileLayer.FromGids(1, 1, [0u]),
            tilesets);

    [Fact]
    public void LoadAll_TwoTilesets_ResolvesAndReadsInMapOrder()
    {
        var files = new Dictionary<string, string>
        {
            ["data/tilesets/terreno.tsj"] = Tsj("terreno.png", 4, """[ { "id": 2, "properties": [ { "name": "colide", "type": "bool", "value": true } ] } ]"""),
            ["data/tilesets/extra/objetos.tsj"] = Tsj("objetos.png", 3),
        };
        var asked = new List<string>();
        var map = Map(new ZoneTilesetRef(10, "../tilesets/extra/objetos.tsj"), new ZoneTilesetRef(1, "../tilesets/terreno.tsj"));

        var tilesets = ZoneTilesetLoader.LoadAll(map, MapPath, path =>
        {
            asked.Add(path);
            return files[path];
        });

        Assert.Equal(new[] { "data/tilesets/extra/objetos.tsj", "data/tilesets/terreno.tsj" }, asked);
        Assert.Equal(2, tilesets.Count);
        Assert.Equal("objetos.png", tilesets[0].Image);
        Assert.Equal(3, tilesets[0].TileCount);
        Assert.Empty(tilesets[0].CollidingTiles);
        Assert.Equal("terreno.png", tilesets[1].Image);
        Assert.True(tilesets[1].Collides(2));
    }

    [Fact]
    public void LoadAll_WithoutTilesets_IsEmptyAndReadsNothing()
    {
        var tilesets = ZoneTilesetLoader.LoadAll(Map(), MapPath, _ => throw new InvalidOperationException("não devia ler"));

        Assert.Empty(tilesets);
    }

    [Fact]
    public void LoadAll_PathOutsideData_IsRejected()
    {
        var map = Map(new ZoneTilesetRef(1, "../../fora.tsj"));

        var ex = Assert.Throws<ZoneFormatException>(
            () => ZoneTilesetLoader.LoadAll(map, MapPath, _ => throw new InvalidOperationException("não devia ler")));

        Assert.Equal(MapPath, ex.SourceName);
        Assert.Contains("sai da pasta 'data/'", ex.Message);
    }

    [Fact]
    public void LoadAll_InvalidTileset_IsRejectedCitingTheTilesetPath()
    {
        var map = Map(new ZoneTilesetRef(1, "../tilesets/quebrado.tsj"));

        var ex = Assert.Throws<ZoneFormatException>(() => ZoneTilesetLoader.LoadAll(map, MapPath, _ => "{}"));

        Assert.Equal("data/tilesets/quebrado.tsj", ex.SourceName);
    }
}
