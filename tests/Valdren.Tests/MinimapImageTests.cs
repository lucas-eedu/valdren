using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>Confere a imagem do minimapa detalhado e a redução por média de blocos (#234).</summary>
public class MinimapImageTests
{
    [Fact]
    public void Downscale_AveragesEachBlock()
    {
        // 4×2 em dois blocos 2×2: preto com branco (média cinza) e vermelho puro.
        var image = new MinimapImage(4, 2,
        [
            0x000000FFu, 0xFFFFFFFFu, 0xFF0000FFu, 0xFF0000FFu,
            0xFFFFFFFFu, 0x000000FFu, 0xFF0000FFu, 0xFF0000FFu,
        ]);

        var half = image.Downscale(2);

        Assert.Equal(2, half.Width);
        Assert.Equal(1, half.Height);
        Assert.Equal(new[] { 0x808080FFu, 0xFF0000FFu }, half.Pixels);
    }

    [Fact]
    public void Downscale_ByOne_KeepsThePixels()
    {
        var image = new MinimapImage(2, 1, [0x11223344u, 0x55667788u]);

        Assert.Equal(image.Pixels, image.Downscale(1).Pixels);
    }

    [Fact]
    public void Downscale_ByFour_FromFourPixelsPerTile_GivesOnePerTile()
    {
        var pixels = Enumerable.Repeat(0x3A5A2AFFu, 8 * 4).ToArray();
        var image = new MinimapImage(8, 4, pixels);

        var small = image.Downscale(4);

        Assert.Equal(2, small.Width);
        Assert.Equal(1, small.Height);
        Assert.All(small.Pixels, p => Assert.Equal(0x3A5A2AFFu, p));
    }

    [Fact]
    public void Downscale_SizeNotMultiple_IsRejected()
    {
        var image = new MinimapImage(3, 2, new uint[6]);

        Assert.Throws<ArgumentException>(() => image.Downscale(2));
    }

    [Fact]
    public void Constructor_WrongPixelCount_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => new MinimapImage(2, 2, new uint[3]));
    }

    [Fact]
    public void Indexer_ReadsInRowOrder()
    {
        var image = new MinimapImage(2, 2, [1u, 2u, 3u, 4u]);

        Assert.Equal(2u, image[1, 0]);
        Assert.Equal(3u, image[0, 1]);
    }
}
