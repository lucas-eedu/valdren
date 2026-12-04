using Valdren.Shared.Audio;

namespace Valdren.Tests;

/// <summary>
/// Escolha da música por zona, música de chefe e troca suave (#273):
/// <see cref="SoundMusicSelector"/> e <see cref="SoundCrossfade"/>.
/// </summary>
public class SoundMusicTests
{
    private static SoundData Data
    {
        get
        {
            var result = SoundDataParser.Parse(File.ReadAllText(Path.Combine(TestGameData.DataDir, "sons.json")));
            Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
            return result.Data!;
        }
    }

    [Theory]
    [InlineData("login", "login", null)]
    [InlineData("vila-de-tharn", "vila", "vila")]
    [InlineData("pastos-do-moinho", "caca-tharn", "campo")]
    [InlineData("pedreira-velha", "caca-tensa", "campo")]
    public void Choose_UsesTheZoneTable(string zoneId, string music, string? ambient)
    {
        Assert.Equal(new ZoneSound(music, ambient), SoundMusicSelector.Choose(Data, zoneId, false));
    }

    [Fact]
    public void Choose_ZoneOutsideTheTable_UsesTheDefault()
    {
        Assert.Equal(new ZoneSound("caca-tharn", "campo"), SoundMusicSelector.Choose(Data, "zona-nova", false));
    }

    [Fact]
    public void Choose_WithBossNearby_PlaysBossMusic_KeepingTheZoneAmbient()
    {
        Assert.Equal(new ZoneSound("chefe", "campo"), SoundMusicSelector.Choose(Data, "guarnicao-caida", true));
        Assert.Equal(new ZoneSound("chefe", "vila"), SoundMusicSelector.Choose(Data, "vila-de-tharn", true));
        Assert.Equal(new ZoneSound("chefe", "campo"), SoundMusicSelector.Choose(Data, "zona-nova", true));
    }

    [Fact]
    public void IsBossNearby_UsesChebyshevDistance()
    {
        Assert.True(SoundMusicSelector.IsBossNearby(10, 10, [(22, 22)], 12));
        Assert.True(SoundMusicSelector.IsBossNearby(10, 10, [(40, 40), (-2, 10)], 12));
        Assert.False(SoundMusicSelector.IsBossNearby(10, 10, [(23, 10)], 12));
        Assert.False(SoundMusicSelector.IsBossNearby(10, 10, [], 12));
    }

    [Fact]
    public void BossRadius_Is12Tiles()
    {
        Assert.Equal(12, SoundMusicSelector.BossRadiusTiles);
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(0.75, 0.5, 0.5)]
    [InlineData(1.5, 0, 1)]
    [InlineData(3, 0, 1)]
    [InlineData(-1, 1, 0)]
    public void Crossfade_IsLinear_AndClamped(double elapsed, double outgoing, double incoming)
    {
        var (outGain, inGain) = SoundCrossfade.Gains(elapsed, 1.5);

        Assert.Equal(outgoing, outGain, 6);
        Assert.Equal(incoming, inGain, 6);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Crossfade_WithoutDuration_SwitchesAtOnce(double duration)
    {
        Assert.Equal((0d, 1d), SoundCrossfade.Gains(0, duration));
    }
}
