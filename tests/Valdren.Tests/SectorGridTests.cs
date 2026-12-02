using Valdren.Server.World;

namespace Valdren.Tests;

/// <summary>Divisão da zona em setores para a área de interesse, sem rede.</summary>
public class SectorGridTests
{
    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(15, 15, 0, 0)]
    [InlineData(16, 0, 1, 0)]
    [InlineData(31, 47, 1, 2)]
    [InlineData(159, 159, 9, 9)]
    public void SectorOf_IsTileDividedBySectorSize(int x, int y, int sx, int sy)
    {
        var grid = new SectorGrid(160, 160, 16);

        Assert.Equal((sx, sy), grid.SectorOf(x, y));
    }

    [Fact]
    public void ZoneNotMultipleOfSector_HasPartialLastSector()
    {
        var grid = new SectorGrid(40, 20, 16);

        Assert.Equal(3, grid.SectorsX);
        Assert.Equal(2, grid.SectorsY);
        Assert.Equal((2, 1), grid.SectorOf(39, 19));
        Assert.Equal(4, grid.SectorsInRange(39, 19).Count());
    }

    [Theory]
    [InlineData(0, 0, 4)] // canto
    [InlineData(159, 159, 4)] // canto oposto
    [InlineData(80, 0, 6)] // borda de cima
    [InlineData(0, 80, 6)] // borda esquerda
    [InlineData(80, 80, 9)] // meio
    public void SectorsInRange_AreClippedAtZoneBorder(int x, int y, int expected)
    {
        var grid = new SectorGrid(160, 160, 16);

        Assert.Equal(expected, grid.SectorsInRange(x, y).Count());
    }

    [Fact]
    public void SectorsInRange_AreTheSectorAndItsNeighbours()
    {
        var grid = new SectorGrid(160, 160, 16);

        Assert.Equal(
            new[] { (0, 0), (1, 0), (2, 0), (0, 1), (1, 1), (2, 1), (0, 2), (1, 2), (2, 2) },
            grid.SectorsInRange(20, 20).ToArray());
    }

    [Theory]
    [InlineData(0, 0, 31, 31, true)] // setores vizinhos na diagonal
    [InlineData(0, 0, 32, 0, false)] // dois setores de distância em X
    [InlineData(0, 0, 0, 32, false)] // dois setores de distância em Y
    [InlineData(15, 15, 16, 16, true)]
    [InlineData(47, 47, 16, 16, true)]
    [InlineData(48, 47, 16, 16, false)]
    public void IsInRange_IsAtMostOneSectorApartOnEachAxis(int x1, int y1, int x2, int y2, bool expected)
    {
        var grid = new SectorGrid(160, 160, 16);

        Assert.Equal(expected, grid.IsInRange(x1, y1, x2, y2));
        Assert.Equal(expected, grid.IsInRange(x2, y2, x1, y1));
    }

    [Fact]
    public void AddMoveRemove_KeepSectorsUpToDate()
    {
        var grid = new SectorGrid(160, 160, 16);

        grid.Add(1, 5, 5);
        grid.Add(2, 20, 5);
        Assert.Equal(2, grid.Count);
        Assert.True(grid.TryGetSector(1, out var s1));
        Assert.Equal((0, 0), s1);

        Assert.False(grid.Move(1, 15, 15));
        Assert.True(grid.Move(1, 16, 15));
        Assert.True(grid.TryGetSector(1, out var moved));
        Assert.Equal((1, 0), moved);

        Assert.True(grid.Remove(1));
        Assert.False(grid.Remove(1));
        Assert.False(grid.Contains(1));
        Assert.True(grid.Contains(2));
        Assert.Equal(1, grid.Count);
    }

    [Fact]
    public void EntitiesInRange_ListsOnlyTheSectorAndNeighbours()
    {
        var grid = new SectorGrid(160, 160, 16);
        grid.Add(1, 0, 0);
        grid.Add(2, 31, 31);
        grid.Add(3, 32, 0);
        grid.Add(4, 159, 159);
        grid.Add(5, 10, 10);

        Assert.Equal(new[] { 1, 5, 2 }, grid.EntitiesInRange(0, 0).ToArray());
        Assert.Equal(new[] { 4 }, grid.EntitiesInRange(150, 150).ToArray());
        Assert.Equal(new[] { 1, 5, 3, 2 }, grid.EntitiesInRange(16, 0).ToArray());
    }

    [Fact]
    public void Clear_RemovesEveryEntity()
    {
        var grid = new SectorGrid(160, 160, 16);
        grid.Add(1, 0, 0);
        grid.Add(2, 100, 100);

        grid.Clear();

        Assert.Equal(0, grid.Count);
        Assert.Empty(grid.EntitiesInRange(0, 0));
        Assert.Empty(grid.EntitiesInRange(100, 100));
    }

    [Fact]
    public void SmallerSectorSize_ShrinksRange()
    {
        var sixteen = new SectorGrid(160, 160, 16);
        var eight = new SectorGrid(160, 160, 8);

        Assert.True(sixteen.IsInRange(0, 0, 20, 0));
        Assert.False(eight.IsInRange(0, 0, 20, 0));
        Assert.True(eight.IsInRange(0, 0, 15, 15));
    }

    [Fact]
    public void InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SectorGrid(0, 10, 16));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SectorGrid(10, 0, 16));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SectorGrid(10, 10, 0));

        var grid = new SectorGrid(10, 10, 4);
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.Add(1, 10, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.SectorOf(-1, 0));
        grid.Add(1, 0, 0);
        Assert.Throws<InvalidOperationException>(() => grid.Add(1, 1, 1));
        Assert.Throws<InvalidOperationException>(() => grid.Move(2, 1, 1));
    }
}
