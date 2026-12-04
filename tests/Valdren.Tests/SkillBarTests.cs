using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Skills;

namespace Valdren.Tests;

/// <summary>
/// Estado da barra de skills do cliente (<see cref="SkillBar"/>) e a conta da
/// mira de área (<see cref="AreaAim"/>), com as skills reais.
/// </summary>
public class SkillBarTests
{
    private const int Self = 7;

    private static SkillBar Bar(params string[] learned)
    {
        var bar = new SkillBar(TestGameData.Real);
        bar.SetLearned(learned);
        return bar;
    }

    private static string[] Ids(SkillBar bar) => bar.Slots.Select(s => s.Id).ToArray();

    // Ordem e limite

    [Fact]
    public void NewBar_IsEmpty_AndEveryKeyDoesNothing()
    {
        var bar = new SkillBar(TestGameData.Real);

        Assert.Empty(bar.Slots);
        for (var i = -1; i <= SkillBar.SlotCount; i++)
        {
            Assert.Null(bar.SkillAt(i));
            Assert.Equal(new SkillBarAction(SkillBarActionKind.None), bar.Press(i, Self, 99, EntityKind.Monster));
        }
    }

    [Fact]
    public void Slots_AreInRequiredLevelOrder()
    {
        var bar = Bar("pancada-de-escudo", "talho-firme", "postura-de-muralha");

        Assert.Equal(["talho-firme", "postura-de-muralha", "pancada-de-escudo"], Ids(bar));
    }

    [Fact]
    public void Slots_StartingSkillsFirst_ThenTieBreakByFileOrder_AndStopAtFive()
    {
        // Só as skills de classe: as de monstro nunca são aprendidas por jogador.
        var bar = Bar(TestGameData.Real.Skills.Where(s => !s.IsMonsterSkill).Select(s => s.Id).Reverse().ToArray());

        Assert.Equal(5, SkillBar.SlotCount);
        Assert.Equal(
            ["talho-firme", "flecha-certeira", "seta-de-brasa", "lampejo-do-cetro", "toque-de-alivio"],
            Ids(bar));
        Assert.Equal(12, bar.Learned.Count);
    }

    [Fact]
    public void Slots_HealerStartingSkill_ComesBeforeTheHealOfTheSameLevel()
    {
        var bar = Bar("toque-de-alivio", "lampejo-do-cetro");

        Assert.Equal(["lampejo-do-cetro", "toque-de-alivio"], Ids(bar));
    }

    [Fact]
    public void UnknownIds_StayOutOfTheBar()
    {
        var bar = Bar("nao-existe", "talho-firme");

        Assert.Equal(["talho-firme"], Ids(bar));
    }

    [Fact]
    public void AddLearned_PutsTheSkillInItsPlace()
    {
        var bar = Bar("postura-de-muralha");

        Assert.True(bar.AddLearned("talho-firme"));
        Assert.False(bar.AddLearned("talho-firme"));

        Assert.Equal(["talho-firme", "postura-de-muralha"], Ids(bar));
    }

    // Recarga e mana

    [Fact]
    public void Cooldown_StartsOnOwnSkillUsed_AndLastsCooldownMs()
    {
        var bar = Bar("talho-firme");

        Assert.False(bar.OnSkillUsed(new SkillUsed(99, "talho-firme", 3, 1, 1), Self, 1000));
        Assert.Equal(0, bar.RemainingCooldownMs("talho-firme", 1000));

        Assert.True(bar.OnSkillUsed(new SkillUsed(Self, "talho-firme", 3, 1, 1), Self, 1000));
        // Recarga provisória de 2000 ms desde a #230.
        Assert.Equal(2000, bar.RemainingCooldownMs("talho-firme", 1000));
        Assert.Equal(2, bar.RemainingCooldownSeconds("talho-firme", 1000));
        Assert.Equal(1, bar.RemainingCooldownSeconds("talho-firme", 2000));
        Assert.Equal(1, bar.RemainingCooldownSeconds("talho-firme", 2999));
        Assert.Equal(0, bar.RemainingCooldownMs("talho-firme", 3000));
        Assert.Equal(0, bar.RemainingCooldownSeconds("talho-firme", 4000));
    }

    [Fact]
    public void SkillUsed_OfAnUnknownSkill_IsIgnored()
    {
        var bar = Bar("talho-firme");

        Assert.False(bar.OnSkillUsed(new SkillUsed(Self, "nao-existe", 0, 1, 1), Self, 0));
    }

    [Fact]
    public void SetLearned_ClearsTheCooldowns()
    {
        var bar = Bar("talho-firme");
        bar.OnSkillUsed(new SkillUsed(Self, "talho-firme", 3, 1, 1), Self, 0);

        bar.SetLearned(["talho-firme"]);

        Assert.Equal(0, bar.RemainingCooldownMs("talho-firme", 0));
    }

    [Fact]
    public void LacksMana_WhenCurrentMpIsBelowTheCost()
    {
        Assert.True(TestGameData.Real.TryGetSkill("talho-firme", out var talho));

        Assert.True(SkillBar.LacksMana(talho, talho.ManaCost - 1));
        Assert.False(SkillBar.LacksMana(talho, talho.ManaCost));
    }

    // Ação de cada tecla

    [Fact]
    public void Enemy_WithAMonsterTarget_UsesOnIt_ElseRejectsLocally()
    {
        var bar = Bar("talho-firme");
        var talho = bar.SkillAt(0);

        Assert.Equal(new SkillBarAction(SkillBarActionKind.UseOnEntity, talho, 42), bar.Press(0, Self, 42, EntityKind.Monster));
        Assert.Equal(new SkillBarAction(SkillBarActionKind.RejectNoTarget, talho), bar.Press(0, Self, null, null));
        Assert.Equal(new SkillBarAction(SkillBarActionKind.RejectNoTarget, talho), bar.Press(0, Self, 42, EntityKind.Npc));
        Assert.Equal(new SkillBarAction(SkillBarActionKind.RejectNoTarget, talho), bar.Press(0, Self, 42, EntityKind.Player));
    }

    [Fact]
    public void Ally_UsesOnTheTargetPlayer_ElseOnSelf()
    {
        var bar = Bar("toque-de-alivio");
        var toque = bar.SkillAt(0);

        Assert.Equal(new SkillBarAction(SkillBarActionKind.UseOnEntity, toque, 42), bar.Press(0, Self, 42, EntityKind.Player));
        Assert.Equal(new SkillBarAction(SkillBarActionKind.UseOnEntity, toque, Self), bar.Press(0, Self, null, null));
        Assert.Equal(new SkillBarAction(SkillBarActionKind.UseOnEntity, toque, Self), bar.Press(0, Self, 42, EntityKind.Monster));
    }

    [Fact]
    public void Self_AlwaysUsesOnTheOwnEntity()
    {
        var bar = Bar("postura-de-muralha");

        Assert.Equal(
            new SkillBarAction(SkillBarActionKind.UseOnEntity, bar.SkillAt(0), Self),
            bar.Press(0, Self, 42, EntityKind.Monster));
    }

    [Fact]
    public void GroundArea_StartsTheAim()
    {
        var bar = Bar("seta-de-brasa", "circulo-de-brasas");
        var circulo = bar.SkillAt(1);

        Assert.Equal(SkillTargetType.GroundArea, circulo!.TargetType);
        Assert.Equal(new SkillBarAction(SkillBarActionKind.StartAreaAim, circulo), bar.Press(1, Self, null, null));
    }

    // Mira de área

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 3)]
    [InlineData(2, 5)]
    [InlineData(-1, 1)]
    public void AreaSide_Is2rPlus1(int radius, int side)
    {
        Assert.Equal(side, AreaAim.SideTiles(radius));
        Assert.Equal(side * side, AreaAim.CoveredTiles(0, 0, radius).Count);
    }

    [Fact]
    public void CoveredTiles_AreTheChebyshevSquareRowByRow()
    {
        Assert.Equal(
            [(4, 9), (5, 9), (6, 9), (4, 10), (5, 10), (6, 10), (4, 11), (5, 11), (6, 11)],
            AreaAim.CoveredTiles(5, 10, 1));
    }

    [Theory]
    [InlineData(16, 10, true)]
    [InlineData(16, 16, true)]
    [InlineData(17, 10, false)]
    [InlineData(10, 17, false)]
    public void IsInRange_IsChebyshev(int x, int y, bool expected)
    {
        Assert.Equal(expected, AreaAim.IsInRange(10, 10, x, y, 6));
    }
}
