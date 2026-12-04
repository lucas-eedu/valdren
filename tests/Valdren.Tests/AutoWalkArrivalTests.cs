using Valdren.Shared.Combat;
using Valdren.Shared.Dialogs;
using Valdren.Shared.Navigation;

namespace Valdren.Tests;

/// <summary>
/// Escolha do NPC na chegada da caminhada automática (#228): o boneco no tile
/// do ponto ou a 1 tile dele, e só com o jogador ao alcance de conversa.
/// </summary>
public class AutoWalkArrivalTests
{
    [Fact]
    public void NpcOnThePointTile_IsPicked()
    {
        var id = AutoWalkArrival.PickNpc(10, 10, 9, 10, [new TargetCandidate(7, 10, 10)]);

        Assert.Equal(7, id);
    }

    [Fact]
    public void NpcOneTileAway_IsPicked()
    {
        var id = AutoWalkArrival.PickNpc(10, 10, 9, 10, [new TargetCandidate(7, 11, 11)]);

        Assert.Equal(7, id);
    }

    [Fact]
    public void NearestToThePoint_WinsOverOthers()
    {
        var id = AutoWalkArrival.PickNpc(
            10, 10, 9, 10, [new TargetCandidate(3, 11, 10), new TargetCandidate(5, 10, 10), new TargetCandidate(2, 9, 9)]);

        Assert.Equal(5, id);
    }

    [Fact]
    public void NoNpcNearThePoint_IsNull()
    {
        Assert.Null(AutoWalkArrival.PickNpc(10, 10, 9, 10, [new TargetCandidate(7, 12, 10)]));
        Assert.Null(AutoWalkArrival.PickNpc(10, 10, 9, 10, []));
    }

    [Fact]
    public void PlayerOutOfTalkRange_IsNull()
    {
        var far = 10 + NpcInteraction.RangeTiles + 1;

        Assert.Null(AutoWalkArrival.PickNpc(10, 10, far, 10, [new TargetCandidate(7, 10, 10)]));
        Assert.Equal(7, AutoWalkArrival.PickNpc(10, 10, far - 1, 10, [new TargetCandidate(7, 10, 10)]));
    }
}
