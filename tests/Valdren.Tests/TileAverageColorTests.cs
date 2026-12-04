using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>Confere a cor média de um tile do atlas, usada no minimapa.</summary>
public class TileAverageColorTests
{
    private sealed class Rgba
    {
        public Rgba(int width, int height)
        {
            Width = width;
            Height = height;
            Data = new byte[width * height * 4];
        }

        public int Width { get; }

        public int Height { get; }

        public byte[] Data { get; }

        public void Fill(int left, int top, int width, int height, byte r, byte g, byte b, byte a)
        {
            for (var y = top; y < top + height; y++)
            {
                for (var x = left; x < left + width; x++)
                {
                    var i = ((y * Width) + x) * 4;
                    Data[i] = r;
                    Data[i + 1] = g;
                    Data[i + 2] = b;
                    Data[i + 3] = a;
                }
            }
        }
    }

    private static ZoneTileset Tileset(int width, int height, int columns, int count, int margin = 0, int spacing = 0) =>
        new("x.png", width, height, columns, count, 32, 32, margin, spacing);

    [Fact]
    public void SolidTile_ReturnsItsColor()
    {
        var image = new Rgba(64, 32);
        image.Fill(0, 0, 32, 32, 0x10, 0x80, 0xF0, 0xFF);
        image.Fill(32, 0, 32, 32, 0xFF, 0x00, 0x00, 0xFF);

        Assert.Equal(0x1080F0FFu, TileAverageColor.Compute(image.Data, image.Width, Tileset(64, 32, 2, 2), 0));
        Assert.Equal(0xFF0000FFu, TileAverageColor.Compute(image.Data, image.Width, Tileset(64, 32, 2, 2), 1));
    }

    [Fact]
    public void HalfTransparentHalfRed_AtThreshold_KeepsRed()
    {
        var image = new Rgba(32, 32);
        image.Fill(0, 0, 32, 16, 0xFF, 0x00, 0x00, 0xFF);

        // Cobertura de exatamente 50%: não fica abaixo do limiar, e a média
        // ponderada pelo alfa ignora a metade transparente.
        Assert.Equal(0xFF0000FFu, TileAverageColor.Compute(image.Data, image.Width, Tileset(32, 32, 1, 1), 0));
    }

    [Fact]
    public void JustBelowThreshold_ReturnsNull()
    {
        var image = new Rgba(32, 32);
        image.Fill(0, 0, 32, 16, 0xFF, 0x00, 0x00, 0xFF);
        image.Fill(0, 0, 1, 1, 0xFF, 0x00, 0x00, 0x00);

        Assert.Null(TileAverageColor.Compute(image.Data, image.Width, Tileset(32, 32, 1, 1), 0));
    }

    [Fact]
    public void FullyTransparentTile_ReturnsNull()
    {
        var image = new Rgba(32, 32);

        Assert.Null(TileAverageColor.Compute(image.Data, image.Width, Tileset(32, 32, 1, 1), 0));
    }

    [Fact]
    public void MarginAndSpacing_ReadTheRightRegion()
    {
        // Margem 1 e espaçamento 2: tile 0 em x 1..32, tile 1 em x 35..66.
        var image = new Rgba(68, 34);
        image.Fill(0, 0, 68, 34, 0xFF, 0x00, 0x00, 0xFF);
        image.Fill(35, 1, 32, 32, 0x00, 0x00, 0xFF, 0xFF);
        var tileset = Tileset(68, 34, 2, 2, margin: 1, spacing: 2);

        Assert.Equal(0x0000FFFFu, TileAverageColor.Compute(image.Data, image.Width, tileset, 1));
        Assert.Equal(0xFF0000FFu, TileAverageColor.Compute(image.Data, image.Width, tileset, 0));
    }

    [Fact]
    public void ShortBuffer_IsRejected()
    {
        var data = new byte[(32 * 32 * 4) - 1];

        Assert.Throws<ArgumentException>(() => TileAverageColor.Compute(data, 32, Tileset(32, 32, 1, 1), 0));
    }
}
