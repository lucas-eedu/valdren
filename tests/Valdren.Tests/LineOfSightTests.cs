using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Linha de visão (<see cref="LineOfSight"/>) e distância de Chebyshev
/// (<see cref="TileDistance"/>), sobre grades escritas em texto.
/// </summary>
public class LineOfSightTests
{
    private static ZoneGrid Grid(params string[] rows) => ZoneGrid.FromRows(rows);

    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    [Theory]
    [InlineData(0, 0, 6, 0)]
    [InlineData(0, 0, 0, 5)]
    [InlineData(0, 0, 5, 5)]
    [InlineData(0, 0, 6, 3)]
    [InlineData(6, 5, 1, 2)]
    public void FreeLine_HasLineOfSight(int x1, int y1, int x2, int y2)
    {
        Assert.True(LineOfSight.HasLineOfSight(Open(7, 6), x1, y1, x2, y2));
    }

    [Fact]
    public void WallInTheMiddle_CutsTheLine()
    {
        var grid = Grid(
            ".....",
            "..#..",
            ".....");

        Assert.False(LineOfSight.HasLineOfSight(grid, 0, 1, 4, 1));
        Assert.False(LineOfSight.HasLineOfSight(grid, 4, 1, 0, 1));
        Assert.True(LineOfSight.HasLineOfSight(grid, 0, 0, 4, 0));
    }

    [Fact]
    public void WallOnTheDiagonal_CutsTheLine()
    {
        var grid = Grid(
            "....",
            ".#..",
            "....",
            "....");

        Assert.False(LineOfSight.HasLineOfSight(grid, 0, 0, 3, 3));
    }

    [Fact]
    public void CornerWithOneWall_DoesNotCut()
    {
        var grid = Grid(
            ".#",
            "..");

        Assert.True(LineOfSight.HasLineOfSight(grid, 0, 0, 1, 1));
        Assert.True(LineOfSight.HasLineOfSight(grid, 1, 1, 0, 0));
    }

    [Fact]
    public void CornerWithTwoWallsTouching_Cuts()
    {
        var grid = Grid(
            ".#",
            "#.");

        Assert.False(LineOfSight.HasLineOfSight(grid, 0, 0, 1, 1));
        Assert.False(LineOfSight.HasLineOfSight(grid, 1, 1, 0, 0));
    }

    [Fact]
    public void CornerRule_AlsoAppliesInTheMiddleOfALongLine()
    {
        var oneWall = Grid(
            "....",
            "....",
            "..#.",
            "....");
        var twoWalls = Grid(
            "....",
            ".#..",
            "..#.",
            "....");

        // A linha (0,3) → (3,0) passa por (1,2) e (2,1); o passo entre eles raspa (1,1) e (2,2).
        Assert.True(LineOfSight.HasLineOfSight(oneWall, 0, 3, 3, 0));
        Assert.False(LineOfSight.HasLineOfSight(twoWalls, 0, 3, 3, 0));
    }

    [Fact]
    public void SameTile_HasLineOfSightEvenIfBlocked()
    {
        var grid = Grid("#.");

        Assert.True(LineOfSight.HasLineOfSight(grid, 0, 0, 0, 0));
        Assert.True(LineOfSight.HasLineOfSight(grid, 1, 0, 1, 0));
    }

    [Fact]
    public void OriginAndDestinationTiles_AreNotChecked()
    {
        var ends = Grid("#.#");
        var middle = Grid(".#.");

        Assert.True(LineOfSight.HasLineOfSight(ends, 0, 0, 2, 0));
        Assert.True(LineOfSight.HasLineOfSight(ends, 2, 0, 0, 0));
        Assert.False(LineOfSight.HasLineOfSight(middle, 0, 0, 2, 0));
    }

    [Fact]
    public void Neighbors_AlwaysSeeEachOtherUnlessCornerIsClosed()
    {
        var grid = Grid(
            "###",
            "#.#",
            "###");

        for (var dx = -1; dx <= 1; dx++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                var diagonal = dx != 0 && dy != 0;
                Assert.Equal(!diagonal, LineOfSight.HasLineOfSight(grid, 1, 1, 1 + dx, 1 + dy));
            }
        }
    }

    [Fact]
    public void Symmetric_ForEveryPairOfTiles()
    {
        var grid = Grid(
            "........",
            "..#.....",
            "..#..#..",
            ".....#..",
            "#..##...",
            "........");

        for (var a = 0; a < grid.Width * grid.Height; a++)
        {
            for (var b = 0; b < grid.Width * grid.Height; b++)
            {
                var (ax, ay) = (a % grid.Width, a / grid.Width);
                var (bx, by) = (b % grid.Width, b / grid.Width);
                Assert.Equal(
                    LineOfSight.HasLineOfSight(grid, ax, ay, bx, by),
                    LineOfSight.HasLineOfSight(grid, bx, by, ax, ay));
            }
        }
    }

    [Theory]
    [InlineData(0, 0, 5, 0, 5)]
    [InlineData(0, 0, 0, -4, 4)]
    [InlineData(0, 0, 3, 3, 3)]
    [InlineData(2, 2, -1, -1, 3)]
    [InlineData(1, 2, 4, 8, 6)]
    [InlineData(10, 3, 4, 5, 6)]
    [InlineData(7, 7, 7, 7, 0)]
    public void Chebyshev_IsTheLargerAxisDifference(int x1, int y1, int x2, int y2, int expected)
    {
        Assert.Equal(expected, TileDistance.Chebyshev(x1, y1, x2, y2));
        Assert.Equal(expected, TileDistance.Chebyshev(x2, y2, x1, y1));
    }
}
