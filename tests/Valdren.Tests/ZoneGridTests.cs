using Valdren.Shared.World;

namespace Valdren.Tests;

public class ZoneGridTests
{
    private static ZoneGrid Small() => ZoneGrid.FromRows(new[]
    {
        "#..",
        ".#.",
    });

    [Fact]
    public void FromRows_ReadsDimensions()
    {
        var grid = Small();

        Assert.Equal(3, grid.Width);
        Assert.Equal(2, grid.Height);
    }

    [Fact]
    public void FromRows_HashIsBlockedAndDotIsFree()
    {
        var grid = Small();

        Assert.True(grid.IsBlocked(0, 0));
        Assert.False(grid.IsBlocked(1, 0));
        Assert.False(grid.IsBlocked(2, 0));
        Assert.False(grid.IsBlocked(0, 1));
        Assert.True(grid.IsBlocked(1, 1));
        Assert.False(grid.IsBlocked(2, 1));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(3, 0)]
    [InlineData(0, 2)]
    [InlineData(int.MinValue, int.MinValue)]
    [InlineData(int.MaxValue, int.MaxValue)]
    public void IsBlocked_OutOfBounds_ReturnsTrue(int x, int y)
    {
        Assert.True(Small().IsBlocked(x, y));
    }

    [Fact]
    public void FromBlocked_UsesRowMajorOrder()
    {
        var grid = ZoneGrid.FromBlocked(2, 2, new[] { false, true, true, false });

        Assert.Equal(2, grid.Width);
        Assert.Equal(2, grid.Height);
        Assert.False(grid.IsBlocked(0, 0));
        Assert.True(grid.IsBlocked(1, 0));
        Assert.True(grid.IsBlocked(0, 1));
        Assert.False(grid.IsBlocked(1, 1));
    }

    [Fact]
    public void FromBlocked_CopiesTheVector()
    {
        var blocked = new[] { false };
        var grid = ZoneGrid.FromBlocked(1, 1, blocked);

        blocked[0] = true;

        Assert.False(grid.IsBlocked(0, 0));
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(-1, 1, 1)]
    [InlineData(2, 2, 3)]
    public void FromBlocked_InvalidSize_Throws(int width, int height, int count)
    {
        Assert.Throws<ArgumentException>(() => ZoneGrid.FromBlocked(width, height, new bool[count]));
    }

    [Fact]
    public void FromRows_EmptyList_Throws()
    {
        Assert.Throws<ArgumentException>(() => ZoneGrid.FromRows(Array.Empty<string>()));
    }

    [Fact]
    public void FromRows_EmptyRow_Throws()
    {
        Assert.Throws<ArgumentException>(() => ZoneGrid.FromRows(new[] { "" }));
    }

    [Fact]
    public void FromRows_DifferentWidths_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() => ZoneGrid.FromRows(new[] { "...", ".." }));

        Assert.Contains("mesma largura", ex.Message);
    }

    [Fact]
    public void FromRows_UnknownCharacter_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() => ZoneGrid.FromRows(new[] { "..", ".x" }));

        Assert.Contains("Caractere desconhecido 'x'", ex.Message);
    }
}
