using Valdren.Shared.Data;
using Valdren.Shared.Items;

namespace Valdren.Tests;

public class ItemUsabilityTests
{
    private static ItemData Item(string id)
    {
        Assert.True(TestGameData.Real.TryGetItem(id, out var item), id);
        return item;
    }

    [Fact]
    public void AllowedClass_CanUse()
    {
        Assert.Equal(ItemUseBlock.None, ItemUsability.Check(Item("espada-de-desbravador"), "dk", 1));
        Assert.True(ItemUsability.CanUse(Item("escudo-de-tabuas"), "healer", 1));
    }

    [Fact]
    public void OtherClass_CannotUse()
    {
        Assert.Equal(ItemUseBlock.WrongClass, ItemUsability.Check(Item("espada-de-desbravador"), "arqueiro", 30));
        Assert.False(ItemUsability.CanUse(Item("arco-de-freixo"), "dk", 1));
    }

    [Fact]
    public void ClassIsCheckedBeforeLevel()
    {
        Assert.Equal(ItemUseBlock.WrongClass, ItemUsability.Check(Item("espada-de-desbravador"), "mago", 0));
    }

    [Theory]
    [InlineData(4, ItemUseBlock.LevelTooLow)]
    [InlineData(5, ItemUseBlock.None)]
    [InlineData(6, ItemUseBlock.None)]
    public void Level_BelowEqualAndAbove(int level, ItemUseBlock expected)
    {
        Assert.Equal(expected, ItemUsability.Check(Item("capa-de-viagem"), "mago", level));
    }

    [Theory]
    [InlineData("dk", 1)]
    [InlineData("mago", 30)]
    [InlineData("", 0)]
    public void Consumable_NeverRed(string classId, int level)
    {
        Assert.Equal(ItemUseBlock.None, ItemUsability.Check(Item("tonico-de-cicatriz"), classId, level));
        Assert.True(ItemUsability.CanUse(Item("infusao-de-vigilia"), classId, level));
    }

    [Fact]
    public void QuestItem_AlwaysUsable()
    {
        Assert.True(ItemUsability.CanUse(Item("carta-do-comprador"), "dk", 1));
        Assert.True(ItemUsability.CanUse(Item("pedra-com-marca"), "mago", 0));
    }

    [Theory]
    [InlineData("dk", 1)]
    [InlineData("arqueiro", 0)]
    public void Gold_IsNeverHighlighted(string classId, int level)
    {
        Assert.Equal(ItemUseBlock.None, ItemUsability.Check(Item("ouro"), classId, level));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void EmptyClass_IsNotHighlighted(string? classId)
    {
        Assert.True(ItemUsability.CanUse(Item("arco-de-freixo"), classId, 1));
    }

    [Fact]
    public void ClassComparison_IsExact()
    {
        Assert.False(ItemUsability.CanUse(Item("espada-de-desbravador"), "DK", 1));
    }
}
