using Valdren.Shared.Combat;

namespace Valdren.Tests;

/// <summary>Escolha de alvo pela tecla Tab (<see cref="TabTargeting"/>).</summary>
public class TabTargetingTests
{
    private const int Range = 12;

    private static int? Next(int? current, params TargetCandidate[] candidates) =>
        TabTargeting.Next(0, 0, candidates, current, Range);

    [Fact]
    public void Empty_GivesNull()
    {
        Assert.Null(Next(null));
        Assert.Null(Next(5));
    }

    [Fact]
    public void WithoutCurrentTarget_PicksTheNearest()
    {
        Assert.Equal(2, Next(null, new(1, 5, 0), new(2, 2, 0), new(3, 8, 0)));
    }

    [Fact]
    public void CurrentIsTheNearest_PicksTheSecond()
    {
        Assert.Equal(1, Next(2, new(1, 5, 0), new(2, 2, 0), new(3, 8, 0)));
    }

    [Fact]
    public void FromTheLast_GoesBackToTheFirst()
    {
        Assert.Equal(2, Next(3, new(1, 5, 0), new(2, 2, 0), new(3, 8, 0)));
    }

    [Fact]
    public void FullCycle_VisitsEveryCandidateInDistanceOrder()
    {
        TargetCandidate[] list = [new(1, 5, 0), new(2, 2, 0), new(3, 8, 0)];
        var visited = new List<int>();
        int? current = null;
        for (var i = 0; i < 4; i++)
        {
            current = TabTargeting.Next(0, 0, list, current, Range);
            visited.Add(current!.Value);
        }

        Assert.Equal([2, 1, 3, 2], visited);
    }

    [Fact]
    public void CurrentNotInList_PicksTheNearest()
    {
        Assert.Equal(2, Next(99, new(1, 5, 0), new(2, 2, 0)));
    }

    [Fact]
    public void CurrentOutOfRange_PicksTheNearest()
    {
        Assert.Equal(1, Next(2, new(1, 5, 0), new(2, Range + 1, 0)));
    }

    [Fact]
    public void BeyondMaxRange_IsLeftOut()
    {
        Assert.Null(Next(null, new(1, Range + 1, 0), new(2, 0, -(Range + 1))));
        Assert.Equal(3, Next(null, new(1, Range + 1, 0), new(3, Range, Range)));
    }

    [Fact]
    public void ChebyshevTie_BreaksByEuclideanThenById()
    {
        // Todos a Chebyshev 3: (3,0) e (0,3) têm euclidiana 9; (3,3) tem 18.
        TargetCandidate[] list = [new(7, 3, 3), new(5, 0, 3), new(4, 3, 0)];

        Assert.Equal(4, TabTargeting.Next(0, 0, list, null, Range));
        Assert.Equal(5, TabTargeting.Next(0, 0, list, 4, Range));
        Assert.Equal(7, TabTargeting.Next(0, 0, list, 5, Range));
    }

    [Fact]
    public void Diagonal_CountsAsChebyshev()
    {
        // (4,4) está a Chebyshev 4; (0,5) está a 5, embora a euclidiana seja menor.
        Assert.Equal(1, Next(null, new(1, 4, 4), new(2, 0, 5)));
        Assert.Equal(1, TabTargeting.Next(0, 0, [new(1, 4, 4)], null, 4));
    }

    [Fact]
    public void UsesThePlayerPosition()
    {
        TargetCandidate[] list = [new(1, 0, 0), new(2, 10, 10)];

        Assert.Equal(2, TabTargeting.Next(9, 9, list, null, Range));
    }
}
