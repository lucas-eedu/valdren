using Valdren.Shared.Data;
using Valdren.Shared.Progression;

namespace Valdren.Tests;

/// <summary>Frações das barras da interface (<see cref="HudFractions"/>).</summary>
public class HudFractionsTests
{
    [Theory]
    [InlineData(10L, 0L, 0f)]
    [InlineData(10L, -5L, 0f)]
    [InlineData(50L, 100L, 0.5f)]
    [InlineData(150L, 100L, 1f)]
    [InlineData(-10L, 100L, 0f)]
    [InlineData(100L, 100L, 1f)]
    public void Fraction_IsClampedAndSafe(long current, long max, float expected)
    {
        Assert.Equal(expected, HudFractions.Fraction(current, max), 4);
    }

    [Theory]
    [InlineData(0, 0f)]
    [InlineData(500, 0.5f)]
    [InlineData(1000, 1f)]
    [InlineData(-5, 0f)]
    [InlineData(1500, 1f)]
    public void FromPermille_IsClamped(int permille, float expected)
    {
        Assert.Equal(expected, HudFractions.FromPermille(permille), 4);
    }

    [Fact]
    public void Experience_UsesTheCurveOfTheLevel()
    {
        // Curva real: nível 1 pede 150; nível 5 pede 1750.
        Assert.Equal(0.5f, HudFractions.Experience(TestGameData.Real, 1, 75), 4);
        Assert.Equal(0f, HudFractions.Experience(TestGameData.Real, 5, 0), 4);
        Assert.Equal(1f, HudFractions.Experience(TestGameData.Real, 5, 5000), 4);
    }

    [Fact]
    public void Experience_AtTheCap_IsFull()
    {
        Assert.Equal(1f, HudFractions.Experience(TestGameData.Real, 30, 0), 4);
    }

    [Fact]
    public void Experience_WithEmptyCurve_IsZero()
    {
        var data = new GameData([], []);

        Assert.Equal(0f, HudFractions.Experience(data, 1, 10), 4);
    }

    [Fact]
    public void Experience_WithHandMadeCurve()
    {
        var data = new GameData([], [], [new LevelData("nivel-1", 1, 200, 10)]);

        Assert.Equal(0.25f, HudFractions.Experience(data, 1, 50), 4);
        Assert.Equal(0f, HudFractions.Experience(data, 2, 50), 4);
    }
}
