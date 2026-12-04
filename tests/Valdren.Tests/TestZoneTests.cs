using Valdren.Shared.World;

namespace Valdren.Tests;

public class TestZoneTests
{
    [Fact]
    public void Grid_Is32By32()
    {
        Assert.Equal(32, TestZone.Grid.Width);
        Assert.Equal(32, TestZone.Grid.Height);
        Assert.Equal(TestZone.Width, TestZone.Grid.Width);
        Assert.Equal(TestZone.Height, TestZone.Grid.Height);
    }

    [Fact]
    public void Rows_Are32RowsOf32Characters()
    {
        Assert.Equal(32, TestZone.Rows.Count);
        Assert.All(TestZone.Rows, row => Assert.Equal(32, row.Length));
    }

    [Fact]
    public void Border_IsBlockedOnAllFourSides()
    {
        var grid = TestZone.Grid;

        for (var x = 0; x < grid.Width; x++)
        {
            Assert.True(grid.IsBlocked(x, 0), $"Topo livre em ({x}, 0).");
            Assert.True(grid.IsBlocked(x, grid.Height - 1), $"Base livre em ({x}, {grid.Height - 1}).");
        }

        for (var y = 0; y < grid.Height; y++)
        {
            Assert.True(grid.IsBlocked(0, y), $"Lado esquerdo livre em (0, {y}).");
            Assert.True(grid.IsBlocked(grid.Width - 1, y), $"Lado direito livre em ({grid.Width - 1}, {y}).");
        }
    }

    [Fact]
    public void Entry_IsFree()
    {
        Assert.False(TestZone.Grid.IsBlocked(TestZone.EntryX, TestZone.EntryY));
    }

    [Fact]
    public void Interior_HasAtLeastOneObstacle()
    {
        var grid = TestZone.Grid;
        var obstacles = 0;

        for (var y = 1; y < grid.Height - 1; y++)
        {
            for (var x = 1; x < grid.Width - 1; x++)
            {
                if (grid.IsBlocked(x, y))
                {
                    obstacles++;
                }
            }
        }

        Assert.True(obstacles > 0);
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(5, -1)]
    [InlineData(32, 5)]
    [InlineData(5, 32)]
    public void OutOfBounds_IsBlocked(int x, int y)
    {
        Assert.True(TestZone.Grid.IsBlocked(x, y));
    }
}
