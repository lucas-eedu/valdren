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
