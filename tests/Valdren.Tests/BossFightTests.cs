using Valdren.Server.World.Bosses;
using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Comportamento de chefe sem rede e sem zona (tarefa 8.7, ver
/// <c>docs/tecnico/chefes.md</c>): o estado da luta (<see cref="BossFight"/>),
/// as decisões de cada chefe (<see cref="BraskBehavior"/> e
/// <see cref="HeraldBehavior"/>) e o registro <see cref="BossBehaviors"/>.
/// </summary>
public class BossFightTests
{
    private static readonly BossPhaseData Half = new(50, "saqueador", 2, 5, "furia-do-meio-nome");
    private static readonly BossPhaseData TwoThirds = new(66, "morto-das-granjas", 2, 8);
    private static readonly BossPhaseData OneThird = new(33, "morto-das-granjas", 2, 8);

    // BossFight

    [Fact]
    public void Phase_FiresExactlyAtTheThreshold()
    {
        var fight = new BossFight([Half]);

        Assert.Empty(fight.CheckPhases(131, 260));
        Assert.False(fight.IsTriggered(0));

        Assert.Equal([Half], fight.CheckPhases(130, 260));
        Assert.True(fight.IsTriggered(0));
    }

    [Fact]
    public void Phase_FiresOnlyOncePerFight()
    {
        var fight = new BossFight([Half]);

        Assert.Equal([Half], fight.CheckPhases(100, 260));
        Assert.Empty(fight.CheckPhases(100, 260));
        Assert.Empty(fight.CheckPhases(10, 260));
        Assert.Empty(fight.CheckPhases(200, 260));
    }

    [Fact]
    public void OneHitAcrossTwoThresholds_FiresBothInDataOrder()
    {
        var fight = new BossFight([TwoThirds, OneThird]);

        Assert.Equal([TwoThirds, OneThird], fight.CheckPhases(300, 1200));
        Assert.True(fight.IsTriggered(0));
        Assert.True(fight.IsTriggered(1));
        Assert.Empty(fight.CheckPhases(100, 1200));
    }

    [Fact]
    public void Phases_FireOneByOne_AsTheHpGoesDown()
    {
        var fight = new BossFight([TwoThirds, OneThird]);

        // 66 % de 1 200 = 792; 33 % = 396.
        Assert.Empty(fight.CheckPhases(793, 1200));
        Assert.Equal([TwoThirds], fight.CheckPhases(792, 1200));
        Assert.Empty(fight.CheckPhases(397, 1200));
        Assert.Equal([OneThird], fight.CheckPhases(396, 1200));
    }

    [Fact]
    public void Reset_MakesThePhasesAvailableAgain_AndTheAreaSkillReady()
    {
        var fight = new BossFight([TwoThirds, OneThird]);
        fight.CheckPhases(300, 1200);
        fight.NextAreaSkillAt = TimeSpan.FromSeconds(8);
        fight.AddHelper(7);

        fight.Reset();

        Assert.False(fight.IsTriggered(0));
        Assert.False(fight.IsTriggered(1));
        Assert.Null(fight.NextAreaSkillAt);
        Assert.Equal([TwoThirds], fight.CheckPhases(700, 1200));

        // Os ajudantes não saem no Reset: quem chama os faz sumir.
        Assert.Equal([7], fight.HelperIds);
    }

    [Fact]
    public void Helpers_AreAddedAndRemovedInOrder()
    {
        var fight = new BossFight(null);

        fight.AddHelper(3);
        fight.AddHelper(5);
        Assert.Equal([3, 5], fight.HelperIds);
        Assert.True(fight.RemoveHelper(3));
        Assert.False(fight.RemoveHelper(3));
        Assert.Equal([5], fight.HelperIds);
    }

    [Fact]
    public void BossWithoutPhases_NeverFires()
    {
        var fight = new BossFight(null);

        Assert.Empty(fight.Phases);
        Assert.Empty(fight.CheckPhases(0, 100));
        Assert.Empty(fight.CheckPhases(1, 100));
        Assert.False(fight.IsTriggered(0));
    }

    // HeraldBehavior

    private static readonly HeraldBehavior Herald = new();

    private static bool Everyone(int id) => true;

    [Fact]
    public void Herald_TargetsTheMostDamage()
    {
        (int, long)[] damage = [(1, 30), (2, 80), (3, 50)];

        Assert.Equal(2, Herald.ChooseTarget(damage, Everyone, 1));
    }

    [Fact]
    public void Herald_Tie_GoesToWhoHitFirst()
    {
        (int, long)[] damage = [(4, 60), (2, 60), (3, 10)];

        Assert.Equal(4, Herald.ChooseTarget(damage, Everyone, 3));
    }

    [Fact]
    public void Herald_SkipsPlayersThatAreNotEligible()
    {
        (int, long)[] damage = [(1, 30), (2, 80), (3, 50)];

        Assert.Equal(3, Herald.ChooseTarget(damage, id => id != 2, 1));
    }

    [Fact]
    public void Herald_EmptyTable_KeepsTheCurrentTarget()
    {
        Assert.Equal(9, Herald.ChooseTarget([], Everyone, 9));
        Assert.Null(Herald.ChooseTarget([], Everyone, null));
        Assert.Equal(9, Herald.ChooseTarget([(1, 40)], _ => false, 9));
    }

    [Fact]
    public void Herald_TargetDied_GoesToTheNextByDamage_OrBackHomeWithNobody()
    {
        (int, long)[] damage = [(1, 30), (2, 80), (3, 50)];

        Assert.Equal(3, Herald.ChooseTargetAfterDeath(damage, id => id != 2));
        Assert.Null(Herald.ChooseTargetAfterDeath(damage, _ => false));
        Assert.Null(Herald.ChooseTargetAfterDeath([], Everyone));
    }

    [Fact]
    public void Herald_AreaTile_IsDrawnAmongTheCandidates()
    {
        (int, int)[] candidates = [(10, 10), (12, 11), (14, 9)];

        Assert.Equal<(int X, int Y)?>((10, 10), Herald.ChooseAreaTile(candidates, new FixedCombatRandom(0)));
        Assert.Equal<(int X, int Y)?>((12, 11), Herald.ChooseAreaTile(candidates, new FixedCombatRandom(1)));
        Assert.Equal<(int X, int Y)?>((14, 9), Herald.ChooseAreaTile(candidates, new FixedCombatRandom(2)));

        var random = new FixedCombatRandom(1);
        Herald.ChooseAreaTile(candidates, random);
        Assert.Equal([(0, 3)], random.Calls);
    }

    [Fact]
    public void Herald_WithoutCandidates_DoesNotCast()
    {
        var random = new FixedCombatRandom(0);

        Assert.Null(Herald.ChooseAreaTile([], random));
        Assert.Empty(random.Calls);
        Assert.True(Herald.UsesAreaSkill);
    }

    // BraskBehavior e o registro

    [Fact]
    public void Brask_FollowsTheCommonAi()
    {
        var brask = new BraskBehavior();
        (int, long)[] damage = [(1, 30), (2, 80)];

        Assert.Equal(1, brask.ChooseTarget(damage, Everyone, 1));
        Assert.Null(brask.ChooseTargetAfterDeath(damage, Everyone));
        Assert.False(brask.UsesAreaSkill);
        Assert.Null(brask.ChooseAreaTile([(1, 1)], new FixedCombatRandom(0)));
    }

    [Fact]
    public void Registry_LinksTheMonsterIdToTheBehavior()
    {
        Assert.Equal(["arauto-cinzento", "brask-o-meio-nome"], BossBehaviors.MonsterIds);
        Assert.True(BossBehaviors.TryGet("brask-o-meio-nome", out var brask));
        Assert.IsType<BraskBehavior>(brask);
        Assert.True(BossBehaviors.TryGet("arauto-cinzento", out var herald));
        Assert.IsType<HeraldBehavior>(herald);
        Assert.False(BossBehaviors.TryGet("chefe-de-teste", out _));
        Assert.False(BossBehaviors.TryGet(null, out _));
    }

    [Fact]
    public void Registry_CoversExactlyTheRealBosses()
    {
        Assert.Equal(
            TestGameData.Real.Monsters.Where(m => m.Boss).Select(m => m.Id).Order(StringComparer.Ordinal),
            BossBehaviors.MonsterIds);
    }
}
