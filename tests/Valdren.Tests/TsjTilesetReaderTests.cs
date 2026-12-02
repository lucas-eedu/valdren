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

        Assert.Equal(new ZoneTileset("provisorio.png", 192, 32, 6, 6, 32, 32, 0, 0), tileset);
        Assert.Equal(1, tileset.Rows);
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
