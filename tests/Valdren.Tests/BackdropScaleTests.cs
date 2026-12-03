using Valdren.Shared.Interface;

namespace Valdren.Tests;

/// <summary>Escala da cena de fundo das telas de entrada (<see cref="BackdropScale"/>).</summary>
public class BackdropScaleTests
{
    [Fact]
    public void FullHd_UsesIntegerTwo()
    {
        Assert.Equal(2f, BackdropScale.Compute(1920, 1080, 960, 540));
    }

    [Fact]
    public void SameSize_UsesOne()
    {
        Assert.Equal(1f, BackdropScale.Compute(960, 540, 960, 540));
    }

    [Fact]
    public void DefaultGodotBase_UsesCoverScale_BecauseTwoWouldCropTooMuch()
    {
        // A escala 2 cortaria 40% em cada eixo; 1,2 cobre sem corte.
        Assert.Equal(1.2f, BackdropScale.Compute(1152, 648, 960, 540), 4);
    }

    [Fact]
    public void SlightlyWider_DependsOnMaxCrop()
    {
        Assert.Equal(2f, BackdropScale.Compute(1000, 540, 960, 540, 0.5f));
        Assert.Equal(1000f / 960f, BackdropScale.Compute(1000, 540, 960, 540), 4);
    }

    [Fact]
    public void Qhd_UsesCoverScale_BecauseThreeWouldCropMoreThanTenPercent()
    {
        Assert.Equal(2560f / 960f, BackdropScale.Compute(2560, 1440, 960, 540), 4);
    }

    [Theory]
    [InlineData(1152, 648)]
    [InlineData(1280, 720)]
    [InlineData(1000, 700)]
    [InlineData(333, 777)]
    [InlineData(2560, 1080)]
    public void Result_AlwaysCoversTheView(int viewWidth, int viewHeight)
    {
        var scale = BackdropScale.Compute(viewWidth, viewHeight, 960, 540);

        Assert.True(scale * 960 >= viewWidth);
        Assert.True(scale * 540 >= viewHeight);
    }

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(1152, 648)]
    [InlineData(2560, 1080)]
    public void MapPoint_ImageCenter_FallsOnAreaCenter(int areaWidth, int areaHeight)
    {
        var (x, y) = BackdropScale.MapPoint(areaWidth, areaHeight, 960, 540, 480, 270);

        Assert.Equal(areaWidth / 2f, x, 3);
        Assert.Equal(areaHeight / 2f, y, 3);
    }

    [Fact]
    public void MapPoint_IntegerScale_MultipliesWithoutOffset()
    {
        // Full HD: escala 2, sem corte.
        var (x, y) = BackdropScale.MapPoint(1920, 1080, 960, 540, 432, 336);

        Assert.Equal(864f, x, 3);
        Assert.Equal(672f, y, 3);
    }

    [Fact]
    public void MapPoint_NonIntegerScale_UsesComputeScale()
    {
        // 1152×648: escala 1,2, sem corte.
        var (x, y) = BackdropScale.MapPoint(1152, 648, 960, 540, 432, 336);

        Assert.Equal(518.4f, x, 3);
        Assert.Equal(403.2f, y, 3);
    }

    [Fact]
    public void MapPoint_CroppedArea_AppliesCenteredOffset()
    {
        // 1000×540 com escala 1000/960: a altura escalada passa de 540 e é cortada pela metade em cima e embaixo.
        var scale = BackdropScale.Compute(1000, 540, 960, 540);
        var (x, y) = BackdropScale.MapPoint(1000, 540, 960, 540, 0, 0);

        Assert.Equal(0f, x, 3);
        Assert.Equal((540 - 540 * scale) / 2f, y, 3);
        Assert.True(y < 0);
    }

    [Fact]
    public void MapPoint_NonPositiveSize_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BackdropScale.MapPoint(0, 540, 960, 540, 0, 0));
    }

    [Theory]
    [InlineData(0, 540, 960, 540)]
    [InlineData(960, -1, 960, 540)]
    [InlineData(960, 540, 0, 540)]
    [InlineData(960, 540, 960, -540)]
    public void NonPositiveSize_Throws(int viewWidth, int viewHeight, int textureWidth, int textureHeight)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => BackdropScale.Compute(viewWidth, viewHeight, textureWidth, textureHeight));
    }
}
