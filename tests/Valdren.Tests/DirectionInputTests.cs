using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Tests;

public class DirectionInputTests
{
    [Theory]
    [InlineData(0, 0, Direction.None)]
    [InlineData(0, -1, Direction.North)]
    [InlineData(1, -1, Direction.NorthEast)]
    [InlineData(1, 0, Direction.East)]
    [InlineData(1, 1, Direction.SouthEast)]
    [InlineData(0, 1, Direction.South)]
    [InlineData(-1, 1, Direction.SouthWest)]
    [InlineData(-1, 0, Direction.West)]
    [InlineData(-1, -1, Direction.NorthWest)]
    public void FromAxes_NineCombinations(int x, int y, Direction expected)
    {
        Assert.Equal(expected, DirectionInput.FromAxes(x, y));
    }

    [Theory]
    [InlineData(5, 0, Direction.East)]
    [InlineData(-7, 0, Direction.West)]
    [InlineData(0, -3, Direction.North)]
    [InlineData(0, 2, Direction.South)]
    [InlineData(int.MaxValue, int.MinValue, Direction.NorthEast)]
    [InlineData(int.MinValue, int.MaxValue, Direction.SouthWest)]
    public void FromAxes_ClampsOutOfRangeValues(int x, int y, Direction expected)
    {
        Assert.Equal(expected, DirectionInput.FromAxes(x, y));
    }
}
