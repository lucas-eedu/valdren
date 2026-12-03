using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Confere, sem cena, a ordem de desenho entre as células da camada
/// <c>objetos</c> e os bonecos (Y-sort) e a regra de "embaixo do <c>acima</c>".
/// </summary>
public class ZoneDepthTests
{
    private const int Tile = ZoneDepth.TileSize;

    // Centro do tile parado, como o EntityAvatar põe o boneco.
    private static float StandingY(int row) => (row * Tile) + (Tile / 2f);

    private static ZoneTileLayer Layer(int width, int height, params (int X, int Y, uint Gid)[] tiles)
    {
        var gids = new uint[width * height];
        foreach (var (x, y, gid) in tiles)
        {
            gids[(y * width) + x] = gid;
        }

        return ZoneTileLayer.FromGids(width, height, gids);
    }

    [Fact]
    public void EntityOnRowAboveObject_IsBehind()
    {
        Assert.False(ZoneDepth.EntityDrawsInFront(StandingY(4), objectRow: 5));
    }

    [Fact]
    public void EntityOnRowBelowObject_IsInFront()
    {
        Assert.True(ZoneDepth.EntityDrawsInFront(StandingY(6), objectRow: 5));
    }

    [Fact]
    public void EntityOnSameRow_IsInFront()
    {
        Assert.True(ZoneDepth.EntityDrawsInFront(StandingY(5), objectRow: 5));
    }

    [Fact]
    public void EntityMidStep_SwitchesOnlyWhenPassingCellKey()
    {
        // Passo da fileira 4 para a 5, com o objeto na fileira 5.
        var cell = ZoneDepth.CellSortY(5);
        for (var t = 0f; t <= 1f; t += 0.125f)
        {
            var y = StandingY(4) + (t * Tile);
            Assert.Equal(y >= cell, ZoneDepth.EntityDrawsInFront(y, objectRow: 5));
        }

        Assert.False(ZoneDepth.EntityDrawsInFront(cell - 0.5f, objectRow: 5));
        Assert.True(ZoneDepth.EntityDrawsInFront(cell, objectRow: 5));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(159)]
    public void CellAndEntityKeys_MatchForStandingTile(int row)
    {
        Assert.Equal(ZoneDepth.CellSortY(row), ZoneDepth.EntitySortY(StandingY(row)));
        Assert.Equal((row * 32) + 16f, ZoneDepth.CellSortY(row));
    }

    [Fact]
    public void IsUnderAbove_TrueWithAboveOnPlayerTile()
    {
        var above = Layer(4, 4, (2, 2, 7));
        Assert.True(ZoneDepth.IsUnderAbove(above, 2, 2));
    }

    [Fact]
    public void IsUnderAbove_TrueWithAboveOnTileAbovePlayer()
    {
        var above = Layer(4, 4, (2, 1, 7));
        Assert.True(ZoneDepth.IsUnderAbove(above, 2, 2));
    }

    [Fact]
    public void IsUnderAbove_FalseWithAboveElsewhere()
    {
        var above = Layer(4, 4, (2, 3, 7), (1, 2, 7), (3, 1, 7), (2, 0, 7));
        Assert.False(ZoneDepth.IsUnderAbove(above, 2, 2));
    }

    [Fact]
    public void IsUnderAbove_FalseWithoutLayer()
    {
        Assert.False(ZoneDepth.IsUnderAbove(null, 2, 2));
    }

    [Fact]
    public void IsUnderAbove_FalseOutsideGrid()
    {
        var above = Layer(4, 4, (0, 0, 7), (3, 3, 7));
        Assert.False(ZoneDepth.IsUnderAbove(above, -1, 0));
        Assert.False(ZoneDepth.IsUnderAbove(above, 4, 3));
        Assert.False(ZoneDepth.IsUnderAbove(above, 0, 6));
    }

    [Fact]
    public void IsUnderAbove_TrueOnTopRowWhenOwnTileHasAbove()
    {
        // O tile de cima fica fora da grade e conta como vazio.
        var above = Layer(4, 4, (1, 0, 7));
        Assert.True(ZoneDepth.IsUnderAbove(above, 1, 0));
    }

    [Fact]
    public void IsUnderAbove_FalseWithOnlyFlipBits()
    {
        var above = Layer(4, 4, (2, 2, 0x80000000u), (2, 1, 0x40000000u));
        Assert.False(ZoneDepth.IsUnderAbove(above, 2, 2));
    }

    [Fact]
    public void IsUnderAbove_TrueWithFlippedTile()
    {
        var above = Layer(4, 4, (2, 2, 0x80000000u | 5u));
        Assert.True(ZoneDepth.IsUnderAbove(above, 2, 2));
    }
}
