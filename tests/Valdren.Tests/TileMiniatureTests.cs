using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>Confere a miniatura N × N de um tile do atlas, usada no minimapa detalhado (#234).</summary>
public class TileMiniatureTests
{
    private sealed class Rgba
    {
        public Rgba(int width, int height)
        {
            Width = width;
            Data = new byte[width * height * 4];
        }

        public int Width { get; }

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

    private static ZoneTileset Tileset(int width, int height, int columns, int count, int margin = 0, int spacing = 0, int tile = 32) =>
        new("x.png", width, height, columns, count, tile, tile, margin, spacing);

    [Fact]
    public void SolidTile_AllCellsHaveItsColor()
    {
        var image = new Rgba(32, 32);
        image.Fill(0, 0, 32, 32, 0x10, 0x80, 0xF0, 0xFF);

        var cells = TileMiniature.Compute(image.Data, image.Width, Tileset(32, 32, 1, 1), 0, 4);

        Assert.NotNull(cells);
        Assert.Equal(16, cells!.Length);
        Assert.All(cells, c => Assert.Equal(0x1080F0FFu, c));
    }

    [Fact]
    public void EachCell_AveragesItsOwnBlock()
    {
        // Metade de cima vermelha, metade de baixo azul: com 2×2 células, duas de cada.
        var image = new Rgba(32, 32);
        image.Fill(0, 0, 32, 16, 0xFF, 0x00, 0x00, 0xFF);
        image.Fill(0, 16, 32, 16, 0x00, 0x00, 0xFF, 0xFF);

        var cells = TileMiniature.Compute(image.Data, image.Width, Tileset(32, 32, 1, 1), 0, 2);

        Assert.Equal(new[] { 0xFF0000FFu, 0xFF0000FFu, 0x0000FFFFu, 0x0000FFFFu }, cells);
    }

    [Fact]
    public void Cell_IsWeightedByAlpha_AndKeepsTheMeanAlpha()
    {
        // Célula única: metade vermelha opaca, metade verde transparente.
        var image = new Rgba(32, 32);
        image.Fill(0, 0, 32, 16, 0xFF, 0x00, 0x00, 0xFF);
        image.Fill(0, 16, 32, 16, 0x00, 0xFF, 0x00, 0x00);

        var cells = TileMiniature.Compute(image.Data, image.Width, Tileset(32, 32, 1, 1), 0, 1);

        // Cor só do vermelho; alfa médio 127,5 arredonda para 128.
        Assert.Equal(new[] { 0xFF000080u }, cells);
    }

    [Fact]
    public void TransparentCell_IsZero_ButTheTileStillHasCells()
    {
        var image = new Rgba(32, 32);
        image.Fill(0, 0, 16, 16, 0x20, 0x40, 0x60, 0xFF);

        var cells = TileMiniature.Compute(image.Data, image.Width, Tileset(32, 32, 1, 1), 0, 2);

        Assert.Equal(new[] { 0x204060FFu, 0u, 0u, 0u }, cells);
    }

    [Fact]
    public void FullyTransparentTile_ReturnsNull()
    {
        var image = new Rgba(32, 32);

        Assert.Null(TileMiniature.Compute(image.Data, image.Width, Tileset(32, 32, 1, 1), 0, 4));
    }

    [Fact]
    public void MarginAndSpacing_ReadTheRightRegion()
    {
        // Margem 1 e espaçamento 2: tile 0 em x 1..32, tile 1 em x 35..66.
        var image = new Rgba(68, 34);
        image.Fill(0, 0, 68, 34, 0xFF, 0x00, 0x00, 0xFF);
        image.Fill(35, 1, 32, 32, 0x00, 0x00, 0xFF, 0xFF);
        var tileset = Tileset(68, 34, 2, 2, margin: 1, spacing: 2);

        Assert.All(TileMiniature.Compute(image.Data, image.Width, tileset, 1, 4)!, c => Assert.Equal(0x0000FFFFu, c));
        Assert.All(TileMiniature.Compute(image.Data, image.Width, tileset, 0, 4)!, c => Assert.Equal(0xFF0000FFu, c));
    }

    [Fact]
    public void TileNotDivisibleByCells_IsRejected()
    {
        var image = new Rgba(30, 30);

        Assert.Throws<ArgumentException>(() => TileMiniature.Compute(image.Data, image.Width, Tileset(30, 30, 1, 1, tile: 30), 0, 4));
    }

    [Fact]
    public void ShortBuffer_IsRejected()
    {
        var data = new byte[(32 * 32 * 4) - 1];

        Assert.Throws<ArgumentException>(() => TileMiniature.Compute(data, 32, Tileset(32, 32, 1, 1), 0, 4));
    }
}
