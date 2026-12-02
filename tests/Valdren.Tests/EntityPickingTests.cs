using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>Escolha da entidade sob o clique (<see cref="EntityPicking"/>).</summary>
public class EntityPickingTests
{
    private const float HalfSize = 16f;

    [Fact]
    public void PointInsideTheBox_Picks()
    {
        PickCandidate[] list = [new(1, 48f, 48f)];

        Assert.Equal(1, EntityPicking.PickAt(48f, 48f, list, HalfSize));
        Assert.Equal(1, EntityPicking.PickAt(48f + HalfSize, 48f - HalfSize, list, HalfSize));
    }

    [Theory]
    [InlineData(48f + HalfSize + 1f, 48f)]
    [InlineData(48f - HalfSize - 1f, 48f)]
    [InlineData(48f, 48f + HalfSize + 1f)]
    [InlineData(48f, 48f - HalfSize - 1f)]
    public void PointOnePixelOutside_DoesNotPick(float x, float y)
    {
        Assert.Null(EntityPicking.PickAt(x, y, [new PickCandidate(1, 48f, 48f)], HalfSize));
    }

    [Fact]
    public void Overlapping_PicksTheNearest()
    {
        PickCandidate[] list = [new(1, 40f, 40f), new(2, 50f, 50f)];

        Assert.Equal(2, EntityPicking.PickAt(48f, 48f, list, HalfSize));
    }

    [Fact]
    public void OverlappingTie_PicksTheLowestId()
    {
        PickCandidate[] list = [new(9, 40f, 48f), new(3, 56f, 48f)];

        Assert.Equal(3, EntityPicking.PickAt(48f, 48f, list, HalfSize));
    }

    [Fact]
    public void Empty_GivesNull()
    {
        Assert.Null(EntityPicking.PickAt(0f, 0f, [], HalfSize));
    }

    [Theory]
    [InlineData(0f, 0)]
    [InlineData(31f, 0)]
    [InlineData(32f, 1)]
    [InlineData(63f, 1)]
    [InlineData(-1f, -1)]
    [InlineData(-32f, -1)]
    public void WorldToTile_RoundsDown(float pixel, int expected)
    {
        Assert.Equal(expected, EntityPicking.WorldToTile(pixel, 32));
    }
}
