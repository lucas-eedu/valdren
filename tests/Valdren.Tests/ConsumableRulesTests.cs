using Valdren.Shared.Data;
using Valdren.Shared.Items;

namespace Valdren.Tests;

/// <summary>Regra pura do uso de consumível (<see cref="ConsumableRules"/>, #233).</summary>
public class ConsumableRulesTests
{
    private static GameData Data => TestGameData.Real;

    private static ItemUseRejectReason? Check(
        string? itemId, int count = 1, long? cooldownEnd = null, long now = 0, int hp = 50, int maxHp = 120, int mp = 10, int maxMp = 30) =>
        ConsumableRules.Check(Data, itemId, count, cooldownEnd, now, hp, maxHp, mp, maxMp, out _);

    [Fact]
    public void Accepted_ReturnsNull_WithTheConsumableData()
    {
        Assert.Null(ConsumableRules.Check(Data, "tonico-de-cicatriz", 3, null, 0, 50, 120, 10, 30, out var consumable));
        Assert.Equal(new ConsumableData(60, 0, 10000), consumable);
    }

    [Theory]
    [InlineData("nao-existe")]
    [InlineData("espada-de-desbravador")]
    [InlineData("pedra-com-marca")]
    [InlineData(null)]
    [InlineData("")]
    public void NotAConsumable_IsNotUsable(string? itemId)
    {
        Assert.Equal(ItemUseRejectReason.NotUsable, Check(itemId));
    }

    [Fact]
    public void WithoutTheItem_IsNotInInventory()
    {
        Assert.Equal(ItemUseRejectReason.NotInInventory, Check("tonico-de-cicatriz", count: 0));
    }

    [Fact]
    public void CooldownRunning_IsOnCooldown_AndEndingFreesIt()
    {
        Assert.Equal(ItemUseRejectReason.OnCooldown, Check("tonico-de-cicatriz", cooldownEnd: 5000, now: 4999));
        Assert.Null(Check("tonico-de-cicatriz", cooldownEnd: 5000, now: 5000));
    }

    [Fact]
    public void Order_FirstFailingRuleDecides()
    {
        // Sem item e em recarga: vale o "sem item".
        Assert.Equal(ItemUseRejectReason.NotInInventory, Check("tonico-de-cicatriz", count: 0, cooldownEnd: 9999));

        // Em recarga e de vida cheia: vale a recarga.
        Assert.Equal(ItemUseRejectReason.OnCooldown, Check("tonico-de-cicatriz", cooldownEnd: 9999, hp: 120));
    }

    [Fact]
    public void HpOnlyItem_WithFullHp_IsAlreadyFull_EvenWithManaMissing()
    {
        Assert.Equal(ItemUseRejectReason.AlreadyFull, Check("tonico-de-cicatriz", hp: 120, mp: 0));
    }

    [Fact]
    public void MpOnlyItem_WithFullMp_IsAlreadyFull_EvenWithHpMissing()
    {
        Assert.Equal(ItemUseRejectReason.AlreadyFull, Check("infusao-de-vigilia", hp: 1, mp: 30));
        Assert.Null(Check("infusao-de-vigilia", hp: 120, mp: 29));
    }

    [Fact]
    public void MixedItem_OnlyFullWhenBothAreFull()
    {
        var mixed = new ConsumableData(10, 10, 0);

        Assert.True(ConsumableRules.NothingToRestore(mixed, 120, 120, 30, 30));
        Assert.False(ConsumableRules.NothingToRestore(mixed, 120, 120, 29, 30));
        Assert.False(ConsumableRules.NothingToRestore(mixed, 119, 120, 30, 30));
    }

    [Fact]
    public void Restored_StopsAtTheMaximum()
    {
        Assert.Equal((10, 0), ConsumableRules.Restored(new ConsumableData(60, 0, 0), 110, 120, 0, 30));
        Assert.Equal((60, 30), ConsumableRules.Restored(new ConsumableData(60, 40, 0), 10, 120, 0, 30));
        Assert.Equal((0, 0), ConsumableRules.Restored(new ConsumableData(60, 40, 0), 120, 120, 30, 30));
    }
}
