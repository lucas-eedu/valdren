using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// A* até uma área (<see cref="TilePathfinder.FindPathToAreas"/>), usado pela
/// caminhada automática (#228): contorna obstáculos, não corta quina, termina
/// no primeiro tile da área (a borda) e devolve <c>null</c> sem caminho.
/// </summary>
public class TilePathfinderAreaTests
{
    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    private static void AssertWalkable(ZoneGrid grid, int startX, int startY, IReadOnlyList<(int X, int Y)> path)
    {
        var (x, y) = (startX, startY);
        foreach (var (nx, ny) in path)
        {
            var dx = nx - x;
            var dy = ny - y;
            Assert.InRange(dx, -1, 1);
            Assert.InRange(dy, -1, 1);
            Assert.True(TilePathfinder.CanStep((tx, ty) => !grid.IsBlocked(tx, ty), x, y, dx, dy), $"Passo inválido de ({x}, {y}) para ({nx}, {ny}).");
            (x, y) = (nx, ny);
        }
    }

    [Fact]
    public void StopsAtTheBorderOfTheArea()
    {
        var area = TileBounds.Around(8, 1, 2);

        var path = TilePathfinder.FindPathToAreas(Open(12, 3), 1, 1, [area]);

        Assert.NotNull(path);
        Assert.Equal((6, 1), path[^1]);
        Assert.Equal([(2, 1), (3, 1), (4, 1), (5, 1), (6, 1)], path);
    }

    [Fact]
    public void WalksAroundWalls()
    {
        var grid = ZoneGrid.FromRows(
        [
            ".......",
            ".#####.",
            ".......",
        ]);

        var path = TilePathfinder.FindPathToAreas(grid, 3, 0, [new TileBounds(3, 2, 3, 2)]);

        Assert.NotNull(path);
        Assert.Equal((3, 2), path[^1]);
        Assert.DoesNotContain(path, tile => grid.IsBlocked(tile.X, tile.Y));
        AssertWalkable(grid, 3, 0, path);
    }

    [Fact]
    public void DiagonalDoesNotCutCorners()
    {
        var grid = ZoneGrid.FromRows(
        [
            "...",
            ".#.",
            "...",
        ]);

        var path = TilePathfinder.FindPathToAreas(grid, 0, 1, [new TileBounds(1, 0, 1, 0)]);

        Assert.NotNull(path);
        Assert.Equal([(0, 0), (1, 0)], path);
        AssertWalkable(grid, 0, 1, path);
    }

    [Fact]
    public void StartInsideAnArea_IsEmptyPath()
    {
        var path = TilePathfinder.FindPathToAreas(Open(5, 5), 2, 2, [TileBounds.Around(2, 2, 1)]);

        Assert.NotNull(path);
        Assert.Empty(path);
    }

    [Fact]
    public void NoAreas_IsNull()
    {
        Assert.Null(TilePathfinder.FindPathToAreas(Open(5, 5), 2, 2, []));
    }

    [Fact]
    public void AreaFullyBlocked_IsNull()
    {
        var grid = ZoneGrid.FromRows(
        [
            ".....",
            "...##",
            "...##",
        ]);

        Assert.Null(TilePathfinder.FindPathToAreas(grid, 0, 0, [new TileBounds(3, 1, 4, 2)]));
    }

    [Fact]
    public void AreaOutsideTheGrid_IsNull()
    {
        Assert.Null(TilePathfinder.FindPathToAreas(Open(5, 5), 0, 0, [new TileBounds(10, 10, 12, 12)]));
    }

    [Fact]
    public void WalledOffArea_IsNull()
    {
        var grid = ZoneGrid.FromRows(
        [
            "..#..",
            "..#..",
            "..#..",
        ]);

        Assert.Null(TilePathfinder.FindPathToAreas(grid, 0, 1, [new TileBounds(4, 1, 4, 1)]));
    }

    [Fact]
    public void PicksTheNearestOfSeveralAreas()
    {
        var path = TilePathfinder.FindPathToAreas(
            Open(20, 3), 10, 1, [new TileBounds(0, 1, 0, 1), new TileBounds(13, 1, 13, 1)]);

        Assert.Equal([(11, 1), (12, 1), (13, 1)], path);
    }

    [Fact]
    public void CanEnter_BarsTiles()
    {
        var grid = Open(5, 3);

        // Barra a coluna 2 inteira: não há como passar.
        var path = TilePathfinder.FindPathToAreas(grid, 0, 1, [new TileBounds(4, 1, 4, 1)], (x, _) => x != 2);

        Assert.Null(path);
    }

    [Fact]
    public void LimitReached_IsNull()
    {
        var path = TilePathfinder.FindPathToAreas(Open(30, 30), 0, 0, [new TileBounds(29, 29, 29, 29)], maxExpandedNodes: 5);

        Assert.Null(path);
    }

    [Fact]
    public void SingleTileArea_MatchesFindPath()
    {
        var grid = ZoneGrid.FromRows(
        [
            "..........",
            "..####....",
            ".....#....",
            "..#..#....",
            "..........",
        ]);

        var toArea = TilePathfinder.FindPathToAreas(grid, 0, 0, [new TileBounds(7, 3, 7, 3)]);
        var toTile = TilePathfinder.FindPath(grid, 0, 0, 7, 3);

        Assert.Equal(toTile, toArea);
    }

    [Fact]
    public void HeuristicToAreas_IsZeroInsideAndOctileOutside()
    {
        var areas = new[] { new TileBounds(5, 5, 7, 7) };

        Assert.Equal(0, TilePathfinder.HeuristicToAreas(6, 6, areas));
        Assert.Equal(TilePathfinder.Heuristic(0, 0, 5, 5), TilePathfinder.HeuristicToAreas(0, 0, areas));
        Assert.Equal(TilePathfinder.Heuristic(6, 0, 6, 5), TilePathfinder.HeuristicToAreas(6, 0, areas));
    }
}
