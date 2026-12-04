using Valdren.Shared.ActionBar;

namespace Valdren.Tests;

/// <summary>Conta da recarga radial (<see cref="CooldownSweep"/>, #233).</summary>
public class CooldownSweepTests
{
    [Theory]
    [InlineData(10000, 10000, 1f)]
    [InlineData(5000, 10000, 0.5f)]
    [InlineData(2500, 10000, 0.25f)]
    [InlineData(0, 10000, 0f)]
    [InlineData(-5, 10000, 0f)]
    [InlineData(20000, 10000, 1f)]
    [InlineData(500, 0, 0f)]
    [InlineData(500, -1, 0f)]
    public void Fraction_IsRemainingOverTotal_Clamped(long remaining, long total, float expected)
    {
        Assert.Equal(expected, CooldownSweep.Fraction(remaining, total), 4);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(1, 1)]
    [InlineData(1000, 1)]
    [InlineData(1001, 2)]
    [InlineData(9999, 10)]
    public void Seconds_RoundUp(long remaining, int seconds)
    {
        Assert.Equal(seconds, CooldownSweep.Seconds(remaining));
    }

    [Fact]
    public void SweepDegrees_Is360TimesTheFraction()
    {
        Assert.Equal(180f, CooldownSweep.SweepDegrees(1000, 2000), 3);
        Assert.Equal(0f, CooldownSweep.SweepDegrees(0, 2000), 3);
        Assert.Equal(360f, CooldownSweep.SweepDegrees(2000, 2000), 3);
    }
}
