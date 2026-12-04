using Valdren.Shared.ActionBar;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>Buffs e debuffs da própria entidade (<see cref="ActiveEffectsView"/>, #233).</summary>
public class ActiveEffectsViewTests
{
    private const int Self = 7;

    [Fact]
    public void Applied_OnSelf_EntersInArrivalOrder_WithTheEndByTheClientClock()
    {
        var view = new ActiveEffectsView();

        Assert.True(view.Apply(new EffectApplied(Self, "postura-de-muralha", 0, false, 20000), Self, 1000));
        Assert.True(view.Apply(new EffectApplied(Self, "marca-da-fraqueza", 0, true, 5000), Self, 2000));

        var active = view.Active(2000);
        Assert.Equal(
            [
                new ActiveEffect("postura-de-muralha", 0, false, 21000, 20000),
                new ActiveEffect("marca-da-fraqueza", 0, true, 7000, 5000),
            ],
            active);
        Assert.Equal(19000, active[0].RemainingMs(2000));
    }

    [Fact]
    public void Applied_OnAnotherEntity_IsIgnored()
    {
        var view = new ActiveEffectsView();

        Assert.False(view.Apply(new EffectApplied(99, "postura-de-muralha", 0, false, 20000), Self, 0));
        Assert.Empty(view.Active(0));
    }

    [Fact]
    public void Renewed_KeepsThePlace_AndUpdatesTheEnd()
    {
        var view = new ActiveEffectsView();
        view.Apply(new EffectApplied(Self, "a", 0, false, 1000), Self, 0);
        view.Apply(new EffectApplied(Self, "b", 0, false, 1000), Self, 0);

        view.Apply(new EffectApplied(Self, "a", 0, false, 5000), Self, 500);

        Assert.Equal(["a", "b"], view.Active(600).Select(e => e.SkillId));
        Assert.Equal(5500, view.Active(600)[0].EndsAtMs);
        Assert.Equal(2, view.Count);
    }

    [Fact]
    public void SameSkill_OtherEffectIndex_IsAnotherEntry()
    {
        var view = new ActiveEffectsView();
        view.Apply(new EffectApplied(Self, "a", 0, false, 1000), Self, 0);
        view.Apply(new EffectApplied(Self, "a", 1, false, 1000), Self, 0);

        Assert.Equal(2, view.Active(0).Count);
    }

    [Fact]
    public void Removed_TakesItOut_OnlyForSelf()
    {
        var view = new ActiveEffectsView();
        view.Apply(new EffectApplied(Self, "a", 0, false, 1000), Self, 0);

        Assert.False(view.Apply(new EffectRemoved(99, "a", 0), Self));
        Assert.False(view.Apply(new EffectRemoved(Self, "a", 1), Self));
        Assert.True(view.Apply(new EffectRemoved(Self, "a", 0), Self));
        Assert.Empty(view.Active(0));
    }

    [Fact]
    public void Expired_IsNotActive()
    {
        var view = new ActiveEffectsView();
        view.Apply(new EffectApplied(Self, "a", 0, false, 1000), Self, 0);

        Assert.Single(view.Active(999));
        Assert.Empty(view.Active(1000));
    }

    [Fact]
    public void Clear_EmptiesTheList()
    {
        var view = new ActiveEffectsView();
        view.Apply(new EffectApplied(Self, "a", 0, false, 1000), Self, 0);

        view.Clear();

        Assert.Equal(0, view.Count);
        Assert.Empty(view.Active(0));
    }
}
