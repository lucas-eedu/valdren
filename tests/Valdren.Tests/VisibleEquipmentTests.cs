using Valdren.Shared.Data;
using Valdren.Shared.Items;

namespace Valdren.Tests;

/// <summary>Regra dos 8 ids do equipamento visível na lista de personagens.</summary>
public class VisibleEquipmentTests
{
    private static readonly ItemBonuses NoBonus = new();

    /// <summary>Dados com um item visível, um sem <c>visual</c> e um de missão.</summary>
    private static readonly GameData Data = new(
        [],
        [],
        items:
        [
            new ItemData(
                "gibao",
                "Gibão",
                ItemType.Equipment,
                false,
                1,
                new EquipmentData(EquipmentSlot.Chest, ["dk"], 1, false, NoBonus, new ItemVisual("torso/armour/leather/male"))),
            new ItemData(
                "anel-invisivel",
                "Anel",
                ItemType.Equipment,
                false,
                1,
                new EquipmentData(EquipmentSlot.Gloves, ["dk"], 1, false, NoBonus)),
            new ItemData("pedra", "Pedra", ItemType.Quest, true, 10),
        ]);

    [Fact]
    public void FromEntries_NothingEquipped_IsEightEmptyIds()
    {
        Assert.Equal(Enumerable.Repeat("", 8), VisibleEquipment.FromEntries([], Data));
    }

    [Fact]
    public void FromEntries_VisibleItem_GoesToItsSlotInEnumOrder()
    {
        var ids = VisibleEquipment.FromEntries([new EquipmentEntry(EquipmentSlot.Chest, "gibao")], Data);

        Assert.Equal(["", "", "", "gibao", "", "", "", ""], ids);
    }

    [Theory]
    [InlineData("item-sumido")]
    [InlineData("anel-invisivel")]
    [InlineData("pedra")]
    public void FromEntries_MissingItemItemWithoutVisualOrNonEquipment_IsEmpty(string itemId)
    {
        var ids = VisibleEquipment.FromEntries([new EquipmentEntry(EquipmentSlot.Gloves, itemId)], Data);

        Assert.Equal(Enumerable.Repeat("", 8), ids);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(8)]
    public void FromEntries_SlotOutOfRange_IsIgnoredWithoutThrowing(int slot)
    {
        var ids = VisibleEquipment.FromEntries(
            [new EquipmentEntry((EquipmentSlot)slot, "gibao"), new EquipmentEntry(EquipmentSlot.Chest, "gibao")], Data);

        Assert.Equal(["", "", "", "gibao", "", "", "", ""], ids);
    }

    [Fact]
    public void FromEntries_StartingEquipmentOfDk_IsAllVisibleWithRealData()
    {
        EquipmentEntry[] entries =
        [
            new(EquipmentSlot.MainHand, "espada-de-desbravador"),
            new(EquipmentSlot.OffHand, "escudo-de-tabuas"),
            new(EquipmentSlot.Helmet, "elmo-do-recruta"),
            new(EquipmentSlot.Cloak, "capa-do-recruta"),
        ];

        var ids = VisibleEquipment.FromEntries(entries, TestGameData.Real);

        Assert.Equal(
            ["espada-de-desbravador", "escudo-de-tabuas", "elmo-do-recruta", "", "", "", "", "capa-do-recruta"],
            ids);
    }
}
