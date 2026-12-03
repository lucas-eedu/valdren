using Valdren.Shared.World;

namespace Valdren.Tests;

public class TsjTilesetReaderTests
{
    private const string Source = "teste-em-texto.tsj";

    private static string ProvisionalPath =>
        Path.Combine(AppContext.BaseDirectory, "data", "tilesets", "provisorio.tsj");

    /// <summary>Monta um tileset válido em texto, com partes trocáveis.</summary>
    private static string Tileset(
        string tileWidth = "\"tilewidth\": 32,",
        string tileHeight = "\"tileheight\": 32,",
        string columns = "\"columns\": 2,",
        string tileCount = "\"tilecount\": 4,",
        string image = "\"image\": \"atlas.png\",",
        string extra = "")
    {
        return $$"""
            {
              {{tileWidth}}
              {{tileHeight}}
              {{columns}}
              {{tileCount}}
              {{image}}
              {{extra}}
              "imagewidth": 64,
              "imageheight": 64,
              "type": "tileset"
            }
            """;
    }

    private static ZoneFormatException Rejects(string json)
    {
        var ex = Assert.Throws<ZoneFormatException>(() => TsjTilesetReader.Read(json, Source));
        Assert.Equal(Source, ex.SourceName);
        Assert.Contains(Source, ex.Message);
        return ex;
    }

    [Fact]
    public void ReadFile_ProvisionalTileset_IsAccepted()
    {
        var tileset = TsjTilesetReader.ReadFile(ProvisionalPath);

        // A igualdade do ZoneTileset compara também 'CollidingTiles' e 'Animations' pelo conteúdo.
        Assert.Equal(new ZoneTileset("provisorio.png", 224, 32, 7, 7, 32, 32, 0, 0), tileset);
        Assert.Empty(tileset.CollidingTiles);
        Assert.Empty(tileset.Animations);
        Assert.Equal(1, tileset.Rows);
    }

    [Fact]
    public void Equality_ComparesCollidingTilesAndAnimationsByContent()
    {
        var plain = new ZoneTileset("a.png", 64, 64, 2, 4, 32, 32, 0, 0);
        var colliding = plain with { CollidingTiles = new HashSet<int> { 1, 3 } };
        var sameColliding = plain with { CollidingTiles = new HashSet<int> { 3, 1 } };
        var animated = plain with
        {
            Animations = new Dictionary<int, IReadOnlyList<ZoneTileFrame>> { [0] = [new(0, 100), new(1, 200)] },
        };
        var sameAnimated = plain with
        {
            Animations = new Dictionary<int, IReadOnlyList<ZoneTileFrame>> { [0] = [new(0, 100), new(1, 200)] },
        };
        var otherAnimated = plain with
        {
            Animations = new Dictionary<int, IReadOnlyList<ZoneTileFrame>> { [0] = [new(1, 200), new(0, 100)] },
        };

        Assert.Equal(colliding, sameColliding);
        Assert.Equal(colliding.GetHashCode(), sameColliding.GetHashCode());
        Assert.NotEqual(plain, colliding);
        Assert.Equal(animated, sameAnimated);
        Assert.NotEqual(plain, animated);
        Assert.NotEqual(animated, otherAnimated);
    }

    /// <summary>Tileset válido 2×2 (4 tiles) com a lista <c>tiles</c> informada.</summary>
    private static string WithTiles(string tiles) => Tileset(extra: $"\"tiles\": {tiles},");

    /// <summary>Item da lista <c>tiles</c> com a propriedade <c>colide</c> informada (corpo depois do nome).</summary>
    private static string CollidesTile(int id, string body) =>
        $$"""{ "id": {{id}}, "properties": [ { "name": "colide", {{body}} } ] }""";

    [Fact]
    public void Read_CollidesTrueAndFalse_AreRead()
    {
        var json = WithTiles($$"""
            [
              {{CollidesTile(1, "\"type\": \"bool\", \"value\": true")}},
              {{CollidesTile(2, "\"type\": \"bool\", \"value\": false")}},
              { "id": 3, "properties": [ { "name": "nome", "type": "string", "value": "pedra" } ] }
            ]
            """);

        var tileset = TsjTilesetReader.Read(json, Source);

        Assert.Equal([1], tileset.CollidingTiles.Order());
        Assert.True(tileset.Collides(1));
        Assert.False(tileset.Collides(0));
        Assert.False(tileset.Collides(2));
        Assert.False(tileset.Collides(3));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    public void Read_TilesNullOrEmpty_HasNoCollidingTilesNorAnimations(string tiles)
    {
        var tileset = TsjTilesetReader.Read(WithTiles(tiles), Source);

        Assert.Empty(tileset.CollidingTiles);
        Assert.Empty(tileset.Animations);
    }

    [Fact]
    public void Read_TilesNotAList_IsRejected()
    {
        var ex = Rejects(WithTiles("{}"));

        Assert.Contains("'tiles'", ex.Message);
    }

    [Theory]
    [InlineData("\"type\": \"string\", \"value\": \"true\"", "do tipo \"string\"")]
    [InlineData("\"value\": true", "do tipo (sem tipo)")]
    [InlineData("\"type\": \"bool\", \"value\": \"sim\"", "igual a \"sim\"")]
    [InlineData("\"type\": \"bool\", \"value\": 1", "igual a 1")]
    [InlineData("\"type\": \"bool\"", "igual a (sem valor)")]
    public void Read_CollidesWithWrongTypeOrValue_IsRejected(string body, string expected)
    {
        var ex = Rejects(WithTiles($"[ {CollidesTile(2, body)} ]"));

        Assert.Contains("'colide'", ex.Message);
        Assert.Contains("tile de id 2", ex.Message);
        Assert.Contains(expected, ex.Message);
    }

    [Theory]
    [InlineData("""[ { "id": 4 } ]""", "'id'")]
    [InlineData("""[ { "id": -1 } ]""", "'id'")]
    [InlineData("""[ { "id": "1" } ]""", "'id'")]
    [InlineData("""[ { "properties": [] } ]""", "'id'")]
    [InlineData("""[ { "id": 1 }, { "id": 1 } ]""", "mais de uma vez")]
    public void Read_TileIdOutOfRangeOrRepeated_IsRejected(string tiles, string expected)
    {
        var ex = Rejects(WithTiles(tiles));

        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void Read_Animation_IsReadInOrder()
    {
        var json = WithTiles("""
            [ { "id": 0, "animation": [
                { "tileid": 0, "duration": 150 },
                { "tileid": 3, "duration": 100 },
                { "tileid": 1, "duration": 250 } ] } ]
            """);

        var tileset = TsjTilesetReader.Read(json, Source);

        var (id, frames) = Assert.Single(tileset.Animations);
        Assert.Equal(0, id);
        Assert.Equal([new ZoneTileFrame(0, 150), new ZoneTileFrame(3, 100), new ZoneTileFrame(1, 250)], frames);
        Assert.Empty(tileset.CollidingTiles);
    }

    [Theory]
    [InlineData("[]", "lista não vazia")]
    [InlineData("{}", "lista não vazia")]
    [InlineData("""[ { "tileid": 4, "duration": 100 } ]""", "'tileid'")]
    [InlineData("""[ { "tileid": -1, "duration": 100 } ]""", "'tileid'")]
    [InlineData("""[ { "duration": 100 } ]""", "'tileid'")]
    [InlineData("""[ { "tileid": 1, "duration": 0 } ]""", "'duration'")]
    [InlineData("""[ { "tileid": 1, "duration": -50 } ]""", "'duration'")]
    [InlineData("""[ { "tileid": 1 } ]""", "'duration'")]
    public void Read_InvalidAnimation_IsRejected(string animation, string expected)
    {
        var ex = Rejects(WithTiles($$"""[ { "id": 2, "animation": {{animation}} } ]"""));

        Assert.Contains("tile de id 2", ex.Message);
        Assert.Contains(expected, ex.Message);
    }

    [Theory]
    [InlineData("provisorio.tsj")]
    [InlineData("lpc-terreno.tsj")]
    [InlineData("lpc-construcoes.tsj")]
    [InlineData("lpc-objetos-diversos.tsj")]
    public void ReadFile_RealTilesets_AreAccepted(string fileName)
    {
        var tileset = TsjTilesetReader.ReadFile(Path.Combine(AppContext.BaseDirectory, "data", "tilesets", fileName));

        Assert.True(tileset.TileCount > 0);
    }

    /// <summary>Item da lista <c>tiles</c> com as propriedades informadas (texto da lista).</summary>
    private static string TileWithProperties(int id, string properties) =>
        $$"""{ "id": {{id}}, "properties": [ {{properties}} ] }""";

    [Fact]
    public void Read_LightWithRadius_IsRead()
    {
        const string properties = """
            { "name": "luz", "type": "color", "value": "#ffffb45a" },
            { "name": "luz_raio", "type": "int", "value": 3 }
            """;
        var json = WithTiles($"[ {TileWithProperties(1, properties)} ]");

        var tileset = TsjTilesetReader.Read(json, Source);

        var (id, light) = Assert.Single(tileset.LightTiles);
        Assert.Equal(1, id);
        Assert.Equal(new ZoneTileLight(new ZoneColor(0xFF, 0xB4, 0x5A), 3), light);
    }

    [Fact]
    public void Read_LightWithoutRadius_UsesDefaultRadius()
    {
        const string properties = """{ "name": "luz", "type": "color", "value": "#102030" }""";
        var json = WithTiles($"[ {TileWithProperties(2, properties)} ]");

        var tileset = TsjTilesetReader.Read(json, Source);

        Assert.Equal(new ZoneTileLight(new ZoneColor(0x10, 0x20, 0x30), ZoneLights.DefaultRadiusTiles), tileset.LightTiles[2]);
    }

    [Theory]
    [InlineData("""{ "name": "luz_raio", "type": "int", "value": 3 }""")]
    [InlineData("""{ "name": "luz", "type": "color", "value": "" }""")]
    public void Read_RadiusWithoutLightOrEmptyLight_HasNoLight(string properties)
    {
        var tileset = TsjTilesetReader.Read(WithTiles($"[ {TileWithProperties(0, properties)} ]"), Source);

        Assert.Empty(tileset.LightTiles);
    }

    [Theory]
    [InlineData("""{ "name": "luz", "type": "string", "value": "#ffb45a" }""", "'luz'", "do tipo \"string\"")]
    [InlineData("""{ "name": "luz", "value": "#ffb45a" }""", "'luz'", "(sem tipo)")]
    [InlineData("""{ "name": "luz", "type": "color", "value": "laranja" }""", "'luz'", "'laranja'")]
    [InlineData("""{ "name": "luz", "type": "color", "value": "#ffb45a" }, { "name": "luz_raio", "type": "float", "value": 3 }""", "'luz_raio'", "do tipo \"float\"")]
    [InlineData("""{ "name": "luz", "type": "color", "value": "#ffb45a" }, { "name": "luz_raio", "type": "int", "value": 0 }""", "'luz_raio'", "igual a 0")]
    public void Read_LightWithWrongTypeOrValue_IsRejected(string properties, string property, string expected)
    {
        var ex = Rejects(WithTiles($"[ {TileWithProperties(3, properties)} ]"));

        Assert.Contains(property, ex.Message);
        Assert.Contains("tile de id 3", ex.Message);
        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void Equality_ComparesLightTilesByContent()
    {
        var plain = new ZoneTileset("a.png", 64, 64, 2, 4, 32, 32, 0, 0);
        var lit = plain with { LightTiles = new Dictionary<int, ZoneTileLight> { [1] = new(ZoneColor.White, 3) } };
        var sameLit = plain with { LightTiles = new Dictionary<int, ZoneTileLight> { [1] = new(ZoneColor.White, 3) } };
        var otherRadius = plain with { LightTiles = new Dictionary<int, ZoneTileLight> { [1] = new(ZoneColor.White, 4) } };

        Assert.Equal(lit, sameLit);
        Assert.Equal(lit.GetHashCode(), sameLit.GetHashCode());
        Assert.NotEqual(plain, lit);
        Assert.NotEqual(lit, otherRadius);
    }

    [Fact]
    public void ReadFile_LpcConstructions_TorchFlameHasLight()
    {
        var tileset = TsjTilesetReader.ReadFile(Path.Combine(AppContext.BaseDirectory, "data", "tilesets", "lpc-construcoes.tsj"));

        // Chama da tocha: coluna 29, fileira 22 (x 928, y 704 no atlas).
        Assert.Equal(new ZoneTileLight(new ZoneColor(0xFF, 0xB4, 0x5A), 3), tileset.LightTiles[733]);
    }

    [Fact]
    public void ReadFile_LpcTerrain_HasCollidingTiles()
    {
        var tileset = TsjTilesetReader.ReadFile(Path.Combine(AppContext.BaseDirectory, "data", "tilesets", "lpc-terreno.tsj"));

        Assert.NotEmpty(tileset.CollidingTiles);
        Assert.All(tileset.CollidingTiles, id => Assert.True(tileset.Contains(id)));
    }

    [Fact]
    public void Read_ValidText_IsAccepted()
    {
        var tileset = TsjTilesetReader.Read(Tileset(), Source);

        Assert.Equal(2, tileset.Columns);
        Assert.Equal(4, tileset.TileCount);
        Assert.Equal(2, tileset.Rows);
        Assert.Equal("atlas.png", tileset.Image);
        Assert.Equal(0, tileset.Margin);
        Assert.Equal(0, tileset.Spacing);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(2, 0, 1)]
    [InlineData(3, 1, 1)]
    public void GetAtlasCoords_UsesColumnsAndRows(int localId, int column, int row)
    {
        var tileset = TsjTilesetReader.Read(Tileset(), Source);

        Assert.Equal((column, row), tileset.GetAtlasCoords(localId));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void GetAtlasCoords_OutsideTileset_Throws(int localId)
    {
        var tileset = TsjTilesetReader.Read(Tileset(), Source);

        Assert.False(tileset.Contains(localId));
        Assert.Throws<ArgumentOutOfRangeException>(() => tileset.GetAtlasCoords(localId));
    }

    [Fact]
    public void Read_SixteenPixelTile_IsRejected()
    {
        var ex = Rejects(Tileset(tileWidth: "\"tilewidth\": 16,"));

        Assert.Contains("'tilewidth'", ex.Message);
        Assert.Contains("32", ex.Message);
    }

    [Fact]
    public void Read_SixteenPixelTileHeight_IsRejected()
    {
        var ex = Rejects(Tileset(tileHeight: "\"tileheight\": 16,"));

        Assert.Contains("'tileheight'", ex.Message);
    }

    [Fact]
    public void Read_MissingColumns_IsRejected()
    {
        var ex = Rejects(Tileset(columns: string.Empty));

        Assert.Contains("'columns'", ex.Message);
    }

    [Fact]
    public void Read_MissingTileCount_IsRejected()
    {
        var ex = Rejects(Tileset(tileCount: string.Empty));

        Assert.Contains("'tilecount'", ex.Message);
    }

    [Fact]
    public void Read_ZeroColumns_IsRejected()
    {
        var ex = Rejects(Tileset(columns: "\"columns\": 0,"));

        Assert.Contains("'columns'", ex.Message);
    }

    [Fact]
    public void Read_ImageCollection_IsRejected()
    {
        var ex = Rejects(Tileset(image: string.Empty));

        Assert.Contains("'image'", ex.Message);
    }

    [Fact]
    public void Read_TilesThatDoNotFitTheImage_AreRejected()
    {
        var ex = Rejects(Tileset(tileCount: "\"tilecount\": 6,"));

        Assert.Contains("64×64", ex.Message);
    }

    [Fact]
    public void Read_NegativeMargin_IsRejected()
    {
        var ex = Rejects(Tileset(extra: "\"margin\": -1,"));

        Assert.Contains("'margin'", ex.Message);
    }

    [Fact]
    public void Read_WrongType_IsRejected()
    {
        var ex = Rejects(Tileset().Replace("\"type\": \"tileset\"", "\"type\": \"map\""));

        Assert.Contains("'type'", ex.Message);
    }

    [Fact]
    public void Read_MalformedJson_IsRejected()
    {
        var ex = Rejects("{ \"columns\": ");

        Assert.IsAssignableFrom<System.Text.Json.JsonException>(ex.InnerException);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{}")]
    public void Read_NotATileset_IsRejected(string json)
    {
        Rejects(json);
    }
}
