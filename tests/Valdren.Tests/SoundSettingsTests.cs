using Valdren.Shared.Audio;

namespace Valdren.Tests;

/// <summary>
/// Ajustes de som (#273): faixas do <see cref="SoundSettings.Clamp"/>, o texto
/// gravado nas preferências e a conversão para dB.
/// </summary>
public class SoundSettingsTests
{
    [Fact]
    public void Default_Is80_60_80_70_MutedWhenUnfocused()
    {
        Assert.Equal(new SoundSettings(80, 60, 80, 70, true), SoundSettings.Default);
    }

    [Fact]
    public void Clamp_KeepsVolumesBetween0And100()
    {
        Assert.Equal(
            new SoundSettings(0, 100, 55, 0, false),
            new SoundSettings(-5, 140, 55, -1, false).Clamp());
    }

    [Fact]
    public void ToText_AndParse_RoundTrip()
    {
        var settings = new SoundSettings(75, 40, 100, 0, false);

        Assert.Equal("75,40,100,0,0", settings.ToText());
        Assert.Equal(settings, SoundSettings.Parse(settings.ToText()));
        Assert.Equal("80,60,80,70,1", SoundSettings.Default.ToText());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("abc")]
    [InlineData("80,60,80,70")]
    [InlineData("80,60,80,70,1,9")]
    [InlineData("80,x,80,70,1")]
    [InlineData("80,60,80,70,sim")]
    public void Parse_InvalidText_IsTheDefault(string? text)
    {
        Assert.Equal(SoundSettings.Default, SoundSettings.Parse(text));
    }

    [Fact]
    public void Parse_OutOfRange_IsClamped()
    {
        Assert.Equal(new SoundSettings(100, 0, 50, 70, true), SoundSettings.Parse(" 300 , -2 , 50 , 70 , 1 "));
    }

    [Theory]
    [InlineData(100, 0)]
    [InlineData(50, -6.0206)]
    [InlineData(10, -20)]
    [InlineData(1, -40)]
    [InlineData(150, 0)]
    public void ToDb_Is20Log10(int percent, double expected)
    {
        Assert.Equal(expected, SoundSettings.ToDb(percent), 3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void ToDb_Zero_IsSilent(int percent)
    {
        Assert.Equal(SoundSettings.SilentDb, SoundSettings.ToDb(percent));
    }
}
