using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// A* em 8 direções do <see cref="TilePathfinder"/>: caminho, quinas, caixa,
/// limite de tiles expandidos e predicado de passagem.
/// </summary>
public class TilePathfinderTests
{
    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    /// <summary>Confere que cada passo do caminho é um passo válido de 8 direções, sem quina.</summary>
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

    private static int Cost(int startX, int startY, IReadOnlyList<(int X, int Y)> path)
    {
        var total = 0;
        var (x, y) = (startX, startY);
        foreach (var (nx, ny) in path)
        {
            total += nx != x && ny != y ? TilePathfinder.DiagonalCost : TilePathfinder.StraightCost;
            (x, y) = (nx, ny);
        }

        return total;
    }

    [Fact]
    public void StraightLine_IsTheDirectPath()
    {
        var path = TilePathfinder.FindPath(Open(10, 3), 1, 1, 6, 1);

        Assert.Equal([(2, 1), (3, 1), (4, 1), (5, 1), (6, 1)], path);
    }

    [Fact]
    public void Diagonal_UsesDiagonalSteps()
    {
        var path = TilePathfinder.FindPath(Open(10, 10), 1, 1, 4, 4);

        Assert.Equal([(2, 2), (3, 3), (4, 4)], path);
    }

    [Fact]
    public void SameTile_IsEmptyPath()
    {
        Assert.Equal([], TilePathfinder.FindPath(Open(3, 3), 1, 1, 1, 1));
    }

    [Fact]
    public void Wall_IsWalkedAroundWithOptimalCost()
    {
        var grid = ZoneGrid.FromRows(
        [
            ".......",
            "...#...",
            "...#...",
            "...#...",
            ".......",
        ]);

        var path = TilePathfinder.FindPath(grid, 1, 2, 5, 2);

        Assert.NotNull(path);
        Assert.Equal((5, 2), path[^1]);
        Assert.DoesNotContain(path, t => grid.IsBlocked(t.X, t.Y));
        AssertWalkable(grid, 1, 2, path);
        // Contorna pela ponta da parede sem raspar a quina: em cada lado, 1 diagonal e 2 retos.
        Assert.Equal((2 * TilePathfinder.DiagonalCost) + (4 * TilePathfinder.StraightCost), Cost(1, 2, path));
    }

    [Fact]
    public void Diagonal_DoesNotCutCorners()
    {
        // Passar de (0,0) para (1,1) exigiria raspar a quina de (1,0); o caminho dá a volta.
        var grid = ZoneGrid.FromRows(
        [
            ".#.",
            "...",
        ]);

        var path = TilePathfinder.FindPath(grid, 0, 0, 1, 1);

        Assert.Equal([(0, 1), (1, 1)], path);
    }

    [Fact]
    public void TwoWallsTouchingAtCorner_BlockTheDiagonal()
    {
        var grid = ZoneGrid.FromRows(
        [
            ".#",
            "#.",
        ]);

        Assert.Null(TilePathfinder.FindPath(grid, 0, 0, 1, 1));
    }

    [Fact]
    public void NoPath_ReturnsNull()
    {
        var grid = ZoneGrid.FromRows(
        [
            "..#..",
            "..#..",
            "..#..",
        ]);

        Assert.Null(TilePathfinder.FindPath(grid, 0, 1, 4, 1));
    }

    [Fact]
    public void BlockedOrOutsideGoal_ReturnsNull()
    {
        var grid = ZoneGrid.FromRows(["..#"]);

        Assert.Null(TilePathfinder.FindPath(grid, 0, 0, 2, 0));
        Assert.Null(TilePathfinder.FindPath(grid, 0, 0, 5, 0));
    }

    [Fact]
    public void Bounds_LimitTheSearch()
    {
        // O único caminho passa pela fileira 0, fora da caixa (fileiras 1 a 3).
        var grid = ZoneGrid.FromRows(
        [
            ".......",
            "...#...",
            "...#...",
            "...#...",
        ]);

        Assert.NotNull(TilePathfinder.FindPath(grid, 1, 2, 5, 2));
        Assert.Null(TilePathfinder.FindPath(grid, 1, 2, 5, 2, bounds: new TileBounds(0, 1, 6, 3)));
        Assert.Null(TilePathfinder.FindPath(grid, 1, 2, 5, 2, bounds: TileBounds.Around(1, 2, 2)));
    }

    [Fact]
    public void ExpandedNodeLimit_StopsTheSearch()
    {
        var grid = Open(40, 40);

        Assert.Null(TilePathfinder.FindPath(grid, 0, 0, 39, 39, maxExpandedNodes: 5));
        Assert.NotNull(TilePathfinder.FindPath(grid, 0, 0, 39, 39, maxExpandedNodes: TilePathfinder.DefaultMaxExpandedNodes));
    }

    [Fact]
    public void ExpandedNodeLimit_MustBePositive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TilePathfinder.FindPath(Open(3, 3), 0, 0, 2, 2, maxExpandedNodes: 0));
    }

    [Fact]
    public void CanEnterPredicate_IsRespected()
    {
        // A coluna 3 é "saída" (proibida pelo predicado), menos a fileira 4.
        var grid = Open(7, 5);

        var path = TilePathfinder.FindPath(grid, 1, 0, 5, 0, canEnter: (x, y) => x != 3 || y == 4);

        Assert.NotNull(path);
        Assert.Contains((3, 4), path);
        Assert.DoesNotContain(path, t => t.X == 3 && t.Y != 4);
        Assert.Null(TilePathfinder.FindPath(grid, 1, 0, 5, 0, canEnter: (x, _) => x != 3));
    }

    [Fact]
    public void SameRequest_GivesTheSamePath()
    {
        var grid = TestZone.Grid;

        var first = TilePathfinder.FindPath(grid, 3, 3, 28, 28);
        var second = TilePathfinder.FindPath(grid, 3, 3, 28, 28);

        Assert.NotNull(first);
        Assert.Equal(first, second);
        AssertWalkable(grid, 3, 3, first);
    }

    [Theory]
    [InlineData(0, 0, 3, 0, 30)]
    [InlineData(0, 0, 3, 3, 42)]
    [InlineData(0, 0, 3, 1, 34)]
    public void Heuristic_IsOctile(int x, int y, int goalX, int goalY, int expected)
    {
        Assert.Equal(expected, TilePathfinder.Heuristic(x, y, goalX, goalY));
    }

    [Fact]
    public void TileBounds_AroundIsChebyshevSquare()
    {
        var box = TileBounds.Around(5, 5, 2);

        Assert.True(box.Contains(3, 7));
        Assert.True(box.Contains(7, 3));
        Assert.False(box.Contains(2, 5));
        Assert.False(box.Contains(5, 8));
    }
}
