using Valdren.Shared.ActionBar;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Skills;

namespace Valdren.Tests;

/// <summary>
/// Espelho da barra de ação no cliente (<see cref="ClientActionBar"/>, #233;
/// substitui a antiga barra de skills) e a conta da mira de área
/// (<see cref="AreaAim"/>), com as skills reais.
/// </summary>
public class ClientActionBarTests
{
    private const int Self = 7;

    private static ClientActionBar Bar(params ActionBarEntry[] slots)
    {
        var bar = new ClientActionBar(TestGameData.Real);
        bar.SetLearned(slots.Where(s => s.Kind == ActionBarSlotKind.Skill).Select(s => s.RefId));
        bar.Apply(new ActionBarState(slots));
        return bar;
    }

    private static ActionBarEntry Skill(int slot, string id, bool auto = false) => new(slot, ActionBarSlotKind.Skill, id, auto);

    private static ActionBarEntry Item(int slot, string id, bool auto = false) => new(slot, ActionBarSlotKind.Item, id, auto);

    // Estado

    [Fact]
    public void NewBar_IsEmpty_AndEveryKeyDoesNothing()
    {
        var bar = new ClientActionBar(TestGameData.Real);

        for (var i = -1; i <= ActionBar.SlotCount; i++)
        {
            Assert.True(bar.SlotAt(i).IsEmpty);
            Assert.Null(bar.SkillAt(i));
            Assert.Equal(new ActionBarAction(ActionBarActionKind.None), bar.Press(i, Self, 99, EntityKind.Monster, 5));
        }
    }

    [Fact]
    public void ActionBarState_ReplacesEverything_AndSlotChangedReplacesOne()
    {
        var bar = Bar(Skill(0, "talho-firme"), Item(12, "tonico-de-cicatriz", true));

        Assert.Equal("talho-firme", bar.SkillAt(0)!.Id);
        Assert.Equal("tonico-de-cicatriz", bar.ItemAt(12)!.Id);
        Assert.True(bar.SlotAt(12).AutoUse);

        Assert.True(bar.Apply(new ActionBarSlotChanged(12, ActionBarSlotKind.Empty, string.Empty, false)));
        Assert.True(bar.SlotAt(12).IsEmpty);
        Assert.False(bar.Apply(new ActionBarSlotChanged(24, ActionBarSlotKind.Skill, "talho-firme", false)));

        bar.Apply(new ActionBarState([Item(3, "infusao-de-vigilia")]));
        Assert.True(bar.SlotAt(0).IsEmpty);
        Assert.Equal("infusao-de-vigilia", bar.ItemAt(3)!.Id);
    }

    [Fact]
    public void SlotChanged_WithKindOutsideTheEnumOrEmptyId_EmptiesTheSlot()
    {
        var bar = Bar(Skill(0, "talho-firme"));

        bar.Apply(new ActionBarSlotChanged(0, (ActionBarSlotKind)9, "talho-firme", false));
        Assert.True(bar.SlotAt(0).IsEmpty);

        bar.Apply(new ActionBarSlotChanged(1, ActionBarSlotKind.Skill, string.Empty, false));
        Assert.True(bar.SlotAt(1).IsEmpty);
    }

    [Fact]
    public void Learned_ComesFromLearnedSkillsAndSkillLearned()
    {
        var bar = new ClientActionBar(TestGameData.Real);
        bar.SetLearned(["postura-de-muralha"]);

        Assert.True(bar.AddLearned("talho-firme"));
        Assert.False(bar.AddLearned("talho-firme"));

        Assert.Equal(["postura-de-muralha", "talho-firme"], bar.Learned);
        Assert.True(bar.IsLearned("talho-firme"));
        Assert.False(bar.IsLearned("pancada-de-escudo"));
        Assert.False(bar.IsLearned(null));
    }

    // Recarga

    [Fact]
    public void SkillCooldown_StartsOnOwnSkillUsed_AndLastsCooldownMs()
    {
        var bar = Bar(Skill(0, "talho-firme"));

        Assert.False(bar.OnSkillUsed(new SkillUsed(99, "talho-firme", 3, 1, 1), Self, 1000));
        Assert.Equal(0, bar.RemainingCooldownMs("talho-firme", 1000));

        Assert.True(bar.OnSkillUsed(new SkillUsed(Self, "talho-firme", 3, 1, 1), Self, 1000));

        // Recarga provisória de 2000 ms desde a #230.
        Assert.Equal(2000, bar.RemainingCooldownMs("talho-firme", 1000));
        Assert.Equal(2, bar.RemainingCooldownSeconds("talho-firme", 1000));
        Assert.Equal(1, bar.RemainingCooldownSeconds("talho-firme", 2999));
        Assert.Equal(0, bar.RemainingCooldownMs("talho-firme", 3000));
        Assert.Equal(1000, bar.SlotRemainingMs(0, 2000));
        Assert.Equal(0.5f, bar.SlotCooldownFraction(0, 2000), 3);
        Assert.Equal(0f, bar.SlotCooldownFraction(0, 3000), 3);
    }

    [Fact]
    public void SkillUsed_OfAnUnknownSkill_IsIgnored()
    {
        var bar = Bar(Skill(0, "talho-firme"));

        Assert.False(bar.OnSkillUsed(new SkillUsed(Self, "nao-existe", 0, 1, 1), Self, 0));
    }

    [Fact]
    public void SetLearned_ClearsTheSkillCooldowns_ButNotTheItemOnes()
    {
        var bar = Bar(Skill(0, "talho-firme"), Item(1, "tonico-de-cicatriz"));
        bar.OnSkillUsed(new SkillUsed(Self, "talho-firme", 3, 1, 1), Self, 0);
        bar.OnItemUsed(new ItemUsed("tonico-de-cicatriz", 10000), 0);

        bar.SetLearned(["talho-firme"]);

        Assert.Equal(0, bar.RemainingCooldownMs("talho-firme", 0));
        Assert.Equal(10000, bar.RemainingItemCooldownMs("tonico-de-cicatriz", 0));
    }

    [Fact]
    public void ItemCooldown_StartsOnItemUsed()
    {
        var bar = Bar(Item(12, "tonico-de-cicatriz"));

        Assert.True(bar.OnItemUsed(new ItemUsed("tonico-de-cicatriz", 10000), 500));
        Assert.False(bar.OnItemUsed(new ItemUsed(string.Empty, 10000), 500));

        Assert.Equal(10000, bar.SlotRemainingMs(12, 500));
        Assert.Equal(0.25f, bar.SlotCooldownFraction(12, 8000), 3);
        Assert.Equal(0, bar.SlotRemainingMs(12, 10500));
        Assert.Equal(0, bar.SlotRemainingMs(5, 500));
    }

    [Fact]
    public void Clear_EmptiesEverything()
    {
        var bar = Bar(Skill(0, "talho-firme"), Item(1, "tonico-de-cicatriz"));
        bar.OnItemUsed(new ItemUsed("tonico-de-cicatriz", 10000), 0);

        bar.Clear();

        Assert.True(bar.SlotAt(0).IsEmpty);
        Assert.Empty(bar.Learned);
        Assert.Equal(0, bar.RemainingItemCooldownMs("tonico-de-cicatriz", 0));
    }

    // Mana

    [Fact]
    public void LacksMana_WhenCurrentMpIsBelowTheCost()
    {
        Assert.True(TestGameData.Real.TryGetSkill("talho-firme", out var talho));
        var bar = Bar(Skill(0, "talho-firme"), Item(1, "infusao-de-vigilia"));

        Assert.True(ClientActionBar.LacksMana(talho, talho.ManaCost - 1));
        Assert.False(ClientActionBar.LacksMana(talho, talho.ManaCost));
        Assert.True(bar.SlotLacksMana(0, talho.ManaCost - 1));
        Assert.False(bar.SlotLacksMana(1, 0));
        Assert.False(bar.SlotLacksMana(2, 0));
    }

    // Ação de cada tecla

    [Fact]
    public void Enemy_WithAMonsterTarget_UsesOnIt_ElseRejectsLocally()
    {
        var bar = Bar(Skill(0, "talho-firme"));
        var talho = bar.SkillAt(0);

        Assert.Equal(new ActionBarAction(ActionBarActionKind.UseOnEntity, talho, 42), bar.Press(0, Self, 42, EntityKind.Monster));
        Assert.Equal(new ActionBarAction(ActionBarActionKind.RejectNoTarget, talho), bar.Press(0, Self, null, null));
        Assert.Equal(new ActionBarAction(ActionBarActionKind.RejectNoTarget, talho), bar.Press(0, Self, 42, EntityKind.Npc));
        Assert.Equal(new ActionBarAction(ActionBarActionKind.RejectNoTarget, talho), bar.Press(0, Self, 42, EntityKind.Player));
    }

    [Fact]
    public void Ally_UsesOnTheTargetPlayer_ElseOnSelf()
    {
        var bar = Bar(Skill(4, "toque-de-alivio"));
        var toque = bar.SkillAt(4);

        Assert.Equal(new ActionBarAction(ActionBarActionKind.UseOnEntity, toque, 42), bar.Press(4, Self, 42, EntityKind.Player));
        Assert.Equal(new ActionBarAction(ActionBarActionKind.UseOnEntity, toque, Self), bar.Press(4, Self, null, null));
        Assert.Equal(new ActionBarAction(ActionBarActionKind.UseOnEntity, toque, Self), bar.Press(4, Self, 42, EntityKind.Monster));
    }

    [Fact]
    public void Self_AlwaysUsesOnTheOwnEntity()
    {
        var bar = Bar(Skill(23, "postura-de-muralha"));

        Assert.Equal(
            new ActionBarAction(ActionBarActionKind.UseOnEntity, bar.SkillAt(23), Self),
            bar.Press(23, Self, 42, EntityKind.Monster));
    }

    [Fact]
    public void GroundArea_StartsTheAim()
    {
        var bar = Bar(Skill(0, "seta-de-brasa"), Skill(1, "circulo-de-brasas"));
        var circulo = bar.SkillAt(1);

        Assert.Equal(SkillTargetType.GroundArea, circulo!.TargetType);
        Assert.Equal(new ActionBarAction(ActionBarActionKind.StartAreaAim, circulo), bar.Press(1, Self, null, null));
    }

    [Fact]
    public void Item_WithStock_UsesIt_WithoutStock_RejectsLocally()
    {
        var bar = Bar(Item(12, "tonico-de-cicatriz"));

        Assert.Equal(
            new ActionBarAction(ActionBarActionKind.UseItem, ItemId: "tonico-de-cicatriz"),
            bar.Press(12, Self, null, null, itemCount: 3));
        Assert.Equal(
            new ActionBarAction(ActionBarActionKind.RejectNoItem, ItemId: "tonico-de-cicatriz"),
            bar.Press(12, Self, null, null, itemCount: 0));
    }

    [Fact]
    public void UnknownIds_DoNothing()
    {
        var bar = Bar(Skill(0, "nao-existe"), Item(1, "nao-existe"));

        Assert.Null(bar.SkillAt(0));
        Assert.Null(bar.ItemAt(1));
        Assert.Equal(new ActionBarAction(ActionBarActionKind.None), bar.Press(0, Self, 42, EntityKind.Monster, 3));
        Assert.Equal(new ActionBarAction(ActionBarActionKind.None), bar.Press(1, Self, 42, EntityKind.Monster, 3));
    }

    [Fact]
    public void EmptySlot_DoesNothing()
    {
        var bar = Bar(Skill(0, "talho-firme"));

        Assert.Equal(new ActionBarAction(ActionBarActionKind.None), bar.Press(7, Self, 42, EntityKind.Monster, 3));
    }

    // Mira de área (vinda da antiga SkillBarTests, sem mudar)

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
