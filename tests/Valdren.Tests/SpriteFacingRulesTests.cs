using Valdren.Shared.Appearance;

namespace Valdren.Tests;

/// <summary>
/// Regra de virar para o NPC vizinho na entrada no mundo (#223):
/// <see cref="SpriteFacingRules.TowardAdjacent"/>.
/// </summary>
public class SpriteFacingRulesTests
{
    [Theory]
    [InlineData(0, -1, SpriteFacing.Up)]
    [InlineData(-1, 0, SpriteFacing.Left)]
    [InlineData(1, 0, SpriteFacing.Right)]
    [InlineData(0, 1, SpriteFacing.Down)]
    public void TowardAdjacent_OrthogonalNeighbor_FacesIt(int dx, int dy, SpriteFacing expected)
    {
        var current = expected == SpriteFacing.Down ? SpriteFacing.Up : SpriteFacing.Down;

        Assert.Equal(expected, SpriteFacingRules.TowardAdjacent(10, 10, [(10 + dx, 10 + dy)], current));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(-1, -1)]
    [InlineData(0, 2)]
    [InlineData(2, 0)]
    [InlineData(0, 0)]
    public void TowardAdjacent_DiagonalFarOrSameTile_KeepsTheCurrentFacing(int dx, int dy)
    {
        Assert.Equal(SpriteFacing.Left, SpriteFacingRules.TowardAdjacent(10, 10, [(10 + dx, 10 + dy)], SpriteFacing.Left));
    }

    [Fact]
    public void TowardAdjacent_NoNpc_KeepsTheCurrentFacing()
    {
        Assert.Equal(SpriteFacing.Right, SpriteFacingRules.TowardAdjacent(3, 4, [], SpriteFacing.Right));
    }

    [Fact]
    public void TowardAdjacent_TwoNeighbors_FollowsNorthWestEastSouth()
    {
        Assert.Equal(SpriteFacing.Up, SpriteFacingRules.TowardAdjacent(10, 10, [(10, 11), (10, 9)], SpriteFacing.Down));
        Assert.Equal(SpriteFacing.Left, SpriteFacingRules.TowardAdjacent(10, 10, [(11, 10), (9, 10)], SpriteFacing.Down));
        Assert.Equal(SpriteFacing.Right, SpriteFacingRules.TowardAdjacent(10, 10, [(10, 11), (11, 10)], SpriteFacing.Up));
        Assert.Equal(SpriteFacing.Up, SpriteFacingRules.TowardAdjacent(10, 10, [(9, 10), (10, 9)], SpriteFacing.Down));
    }

    [Fact]
    public void TowardAdjacent_FarNpcsDoNotHideTheNeighbor()
    {
        Assert.Equal(
            SpriteFacing.Down,
            SpriteFacingRules.TowardAdjacent(10, 10, [(1, 1), (12, 10), (10, 11), (9, 9)], SpriteFacing.Left));
    }
}
