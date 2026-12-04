using Valdren.Server.World;
using Valdren.Shared.Combat;
using Valdren.Shared.Dialogs;

namespace Valdren.Tests;

/// <summary>Alcance da conversa e NPC mais próximo (<see cref="NpcInteraction"/>).</summary>
public class NpcInteractionTests
{
    private static int? Nearest(params TargetCandidate[] candidates) =>
        NpcInteraction.Nearest(0, 0, candidates, NpcInteraction.RangeTiles);

    [Fact]
    public void RangeTiles_IsThreeAndTheSameAsTheServer()
    {
        Assert.Equal(3, NpcInteraction.RangeTiles);
        Assert.Equal(NpcInteraction.RangeTiles, ZoneOptions.DefaultNpcInteractRangeTiles);
        Assert.Equal(NpcInteraction.RangeTiles, new ZoneOptions().NpcInteractRangeTiles);
    }

    [Fact]
    public void NoCandidate_GivesNull()
    {
        Assert.Null(Nearest());
    }

    [Fact]
    public void OnlyOutOfRange_GivesNull()
    {
        Assert.Null(Nearest(new(1, 4, 0), new(2, 0, -4), new(3, 4, 4)));
    }

    [Fact]
    public void PicksTheNearestInRange()
    {
        Assert.Equal(2, Nearest(new(1, 3, 0), new(2, 1, 1), new(3, 5, 0)));
    }

    [Fact]
    public void RangeIsChebyshev_DiagonalAtThreeCounts()
    {
        Assert.Equal(7, Nearest(new TargetCandidate(7, 3, -3)));
    }

    [Fact]
    public void SameChebyshev_TiesByEuclideanDistance()
    {
        // Os dois a 2 tiles (Chebyshev); o reto (2, 0) fica mais perto que o diagonal (2, 2).
        Assert.Equal(9, Nearest(new(4, 2, 2), new(9, 2, 0)));
    }

    [Fact]
    public void SameDistance_TiesBySmallestId()
    {
        Assert.Equal(3, Nearest(new(8, 0, 2), new(3, 2, 0), new(5, -2, 0)));
    }

    [Fact]
    public void UsesThePlayerTile()
    {
        var candidates = new TargetCandidate[] { new(1, 10, 10), new(2, 20, 20) };
        Assert.Equal(2, NpcInteraction.Nearest(19, 18, candidates, NpcInteraction.RangeTiles));
        Assert.Null(NpcInteraction.Nearest(0, 0, candidates, NpcInteraction.RangeTiles));
    }

    [Fact]
    public void Nearest_NullCandidates_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => NpcInteraction.Nearest(0, 0, null!, 3));
    }

    [Theory]
    [InlineData(3, 0, true)]
    [InlineData(3, 3, true)]
    [InlineData(-3, 2, true)]
    [InlineData(0, 0, true)]
    [InlineData(4, 0, false)]
    [InlineData(1, -4, false)]
    public void InRange_IsChebyshevUpToTheRange(int x, int y, bool expected)
    {
        Assert.Equal(expected, NpcInteraction.InRange(0, 0, x, y, NpcInteraction.RangeTiles));
    }
}
