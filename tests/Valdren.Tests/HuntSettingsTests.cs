using Valdren.Shared.Hunting;

namespace Valdren.Tests;

/// <summary>
/// Ajustes do macro de caça (#232): faixas do <see cref="HuntSettings.Clamp"/>
/// e o texto gravado nas preferências (<see cref="HuntSettings.ToText"/> e
/// <see cref="HuntSettings.Parse"/>).
/// </summary>
public class HuntSettingsTests
{
    [Fact]
    public void Default_IsRadius15_Hp50_Mp30()
    {
        Assert.Equal(new HuntSettings(15, 50, 30), HuntSettings.Default);
        Assert.Equal(15, HuntSettings.MaxRadiusTiles);
        Assert.Equal(3, HuntSettings.MinRadiusTiles);
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(2, 3)]
    [InlineData(3, 3)]
    [InlineData(9, 9)]
    [InlineData(15, 15)]
    [InlineData(16, 15)]
    [InlineData(-4, 3)]
    public void Clamp_KeepsTheRadiusBetween3And15(int radius, int expected)
    {
        Assert.Equal(expected, new HuntSettings(radius, 50, 30).Clamp().RadiusTiles);
    }

    [Theory]
    [InlineData(-10, 0)]
    [InlineData(0, 0)]
    [InlineData(2, 0)]
    [InlineData(3, 5)]
    [InlineData(47, 45)]
    [InlineData(48, 50)]
    [InlineData(95, 95)]
    [InlineData(99, 95)]
    [InlineData(200, 95)]
    public void Clamp_KeepsTheThresholdsBetween0And95_InStepsOf5(int percent, int expected)
    {
        var clamped = new HuntSettings(10, percent, percent).Clamp();

        Assert.Equal(expected, clamped.HpThresholdPercent);
        Assert.Equal(expected, clamped.MpThresholdPercent);
    }

    [Fact]
    public void ToText_AndParse_RoundTrip()
    {
        var settings = new HuntSettings(8, 65, 20);

        Assert.Equal("8,65,20", settings.ToText());
        Assert.Equal(settings, HuntSettings.Parse(settings.ToText()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("10,50")]
    [InlineData("10,50,30,1")]
    [InlineData("10,x,30")]
    public void Parse_InvalidText_IsTheDefault(string? text)
    {
        Assert.Equal(HuntSettings.Default, HuntSettings.Parse(text));
    }

    [Fact]
    public void Parse_OutOfRange_IsClamped()
    {
        Assert.Equal(new HuntSettings(15, 95, 0), HuntSettings.Parse("40,120,-5"));
        Assert.Equal(new HuntSettings(5, 50, 30), HuntSettings.Parse(" 5 , 50 , 30 "));
    }
}
