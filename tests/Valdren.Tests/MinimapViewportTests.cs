using Valdren.Shared.Interface;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>Recorte circular do minimapa (<see cref="MinimapViewport"/>, #234).</summary>
public class MinimapViewportTests
{
    private const uint Outside = 0x101010FFu;

    // Nível 20×20 em que cada pixel guarda a própria posição (x no byte R, y no G), opaco.
    private static MinimapImage Level(int width = 20, int height = 20)
    {
        var pixels = new uint[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                pixels[(y * width) + x] = ((uint)x << 24) | ((uint)y << 16) | 0xFFu;
            }
        }

        return new MinimapImage(width, height, pixels);
    }

    private static (int X, int Y) Source(uint pixel) => ((int)(pixel >> 24), (int)((pixel >> 16) & 0xFF));

    [Fact]
    public void Corners_OutsideTheCircle_AreTransparent()
    {
        var result = MinimapViewport.Render(Level(), 10f, 10f, 8, Outside);

        Assert.Equal(64, result.Length);
        Assert.Equal(0u, result[0]);
        Assert.Equal(0u, result[7]);
        Assert.Equal(0u, result[56]);
        Assert.Equal(0u, result[63]);
    }

    [Fact]
    public void Inside_CopiesTheLevelOneToOne()
    {
        // Diâmetro 8 com centro em (10, 10): canto do recorte em (6, 6).
        var result = MinimapViewport.Render(Level(), 10f, 10f, 8, Outside);

        Assert.Equal((10, 10), Source(result[(4 * 8) + 4]));
        Assert.Equal((6, 9), Source(result[(3 * 8) + 0]));
        Assert.Equal((9, 6), Source(result[3]));
    }

    [Fact]
    public void CornerOfTheCut_IsRoundedDown()
    {
        // Centro 10,7: o canto (6,7) vira 6.
        var result = MinimapViewport.Render(Level(), 10.7f, 10.7f, 8, Outside);

        Assert.Equal((10, 10), Source(result[(4 * 8) + 4]));
    }

    [Fact]
    public void InsideTheCircle_OutOfTheZone_UsesTheOutsideColor()
    {
        // Centro no canto (0, 0) da zona: a metade de cima e a da esquerda ficam fora.
        var result = MinimapViewport.Render(Level(), 0f, 0f, 8, Outside);

        Assert.Equal(Outside, result[(3 * 8) + 3]);
        Assert.Equal((0, 0), Source(result[(4 * 8) + 4]));
        Assert.Equal(Outside, result[(4 * 8) + 0]);
    }

    [Fact]
    public void EveryPixel_IsEitherTransparentOrFromTheCircle()
    {
        const int diameter = 16;
        var result = MinimapViewport.Render(Level(), 10f, 10f, diameter, Outside);
        var radius = diameter / 2f;

        for (var j = 0; j < diameter; j++)
        {
            for (var i = 0; i < diameter; i++)
            {
                var dx = i + 0.5f - radius;
                var dy = j + 0.5f - radius;
                var inside = (dx * dx) + (dy * dy) <= radius * radius;
                Assert.Equal(inside, result[(j * diameter) + i] != 0u);
            }
        }
    }

    [Fact]
    public void WrongBufferSize_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => MinimapViewport.Render(Level(), 10f, 10f, 8, Outside, new uint[63]));
    }
}
