using Valdren.Shared.Items;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>Textos provisórios do auto-loot no chat (<see cref="LootTexts"/>).</summary>
public class LootTextsTests
{
    private const string Stone = "pedra-com-marca";

    private static string StoneName()
    {
        Assert.True(TestQuests.Data.TryGetItem(Stone, out var item));
        return item.Name;
    }

    [Fact]
    public void Looted_TheThreeDestinations_UseTheItemName()
    {
        var name = StoneName();

        Assert.Equal(
            $"Recolhido: {name}.",
            LootTexts.Looted(new ItemLooted(Stone, 1, LootDestination.Inventory), TestQuests.Data));
        Assert.Equal(
            $"Inventário cheio: {name} caiu no chão.",
            LootTexts.Looted(new ItemLooted(Stone, 1, LootDestination.GroundInventoryFull), TestQuests.Data));
        Assert.Equal(
            $"{name} caiu no chão.",
            LootTexts.Looted(new ItemLooted(Stone, 1, LootDestination.GroundAutoLootOff), TestQuests.Data));
    }

    [Fact]
    public void Looted_MoreThanOne_ShowsTheQuantity()
    {
        var name = StoneName();

        Assert.Equal(
            $"Recolhido: {name} ×3.",
            LootTexts.Looted(new ItemLooted(Stone, 3, LootDestination.Inventory), TestQuests.Data));
        Assert.Equal(
            $"Inventário cheio: {name} ×2 caiu no chão.",
            LootTexts.Looted(new ItemLooted(Stone, 2, LootDestination.GroundInventoryFull), TestQuests.Data));
    }

    [Fact]
    public void Looted_UnknownItemOrNoData_UsesTheId()
    {
        Assert.Equal(
            "Recolhido: item-sumido.",
            LootTexts.Looted(new ItemLooted("item-sumido", 1, LootDestination.Inventory), TestQuests.Data));
        Assert.Equal(
            $"Recolhido: {Stone}.",
            LootTexts.Looted(new ItemLooted(Stone, 1, LootDestination.Inventory), null));
    }

    [Fact]
    public void Looted_UnknownDestination_IsTheInventoryText()
    {
        Assert.Equal(
            "Recolhido: x.",
            LootTexts.Looted(new ItemLooted("x", 1, LootDestination.Unknown), null));
    }

    [Fact]
    public void AutoLootState_TextsAreTheProvisionalOnes()
    {
        Assert.Equal("Recolher automático ligado.", LootTexts.AutoLootState(true));
        Assert.Equal("Recolher automático desligado.", LootTexts.AutoLootState(false));
    }
}
