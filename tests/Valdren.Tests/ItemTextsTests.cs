using Valdren.Shared.Data;
using Valdren.Shared.Items;

namespace Valdren.Tests;

public class ItemTextsTests
{
    [Fact]
    public void EveryRejectReason_HasExplicitNonEmptyText()
    {
        foreach (var reason in Enum.GetValues<EquipmentRejectReason>())
        {
            Assert.True(ItemTexts.TryGetReject(reason, out var text), $"Sem texto para {reason}.");
            Assert.False(string.IsNullOrWhiteSpace(text), $"Texto vazio para {reason}.");
            Assert.Equal(text, ItemTexts.ForReject(reason));
        }
    }

    [Fact]
    public void RejectOutsideEnum_FallsBackToGenericText()
    {
        var outside = (EquipmentRejectReason)250;

        Assert.False(ItemTexts.TryGetReject(outside, out _));
        Assert.Equal(ItemTexts.GenericReject, ItemTexts.ForReject(outside));
        Assert.Equal(ItemTexts.GenericReject, ItemTexts.ForReject(EquipmentRejectReason.None));
    }

    [Fact]
    public void RejectTexts_AreDistinctBesidesNone()
    {
        var texts = Enum.GetValues<EquipmentRejectReason>()
            .Where(r => r != EquipmentRejectReason.None)
            .Select(ItemTexts.ForReject)
            .Append(ItemTexts.GenericReject)
            .ToList();

        Assert.Equal(texts.Count, texts.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void InventoryFull_HasTheProposedText()
    {
        Assert.Equal("Inventário cheio.", ItemTexts.ForReject(EquipmentRejectReason.InventoryFull));
        Assert.Equal("Sua classe não pode usar esse item.", ItemTexts.ForReject(EquipmentRejectReason.WrongClass));
    }

    [Fact]
    public void EverySlot_HasADistinctNonEmptyName()
    {
        var names = Enum.GetValues<EquipmentSlot>().Select(ItemTexts.SlotName).ToList();

        Assert.Equal(8, names.Count);
        Assert.All(names, n => Assert.False(string.IsNullOrWhiteSpace(n)));
        Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal("Mão principal", ItemTexts.SlotName(EquipmentSlot.MainHand));
        Assert.Equal("Capa", ItemTexts.SlotName(EquipmentSlot.Cloak));
    }

    [Fact]
    public void NonZeroBonuses_KeepTheOrderAndSkipZero()
    {
        var bonuses = ItemTexts.NonZeroBonuses(new ItemBonuses(MaxHp: 10, PhysicalDefense: 2, MagicDefense: -1));

        Assert.Equal(
            [("Vida máxima", 10), ("Defesa física", 2), ("Defesa mágica", -1)],
            bonuses);
    }
}
