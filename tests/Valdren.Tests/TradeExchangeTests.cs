using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Trade;

namespace Valdren.Tests;

/// <summary>Troca atômica entre dois inventários: os dois mudam juntos ou nenhum muda.</summary>
public class TradeExchangeTests
{
    private static Inventory InventoryWith(params (string ItemId, int Quantity)[] items)
    {
        var inventory = new Inventory(TestGameData.Real);
        foreach (var (itemId, quantity) in items)
        {
            Assert.True(inventory.TryAdd(itemId, quantity).Success);
        }

        return inventory;
    }

    /// <summary>Soma de cada item nos dois inventários.</summary>
    private static Dictionary<string, int> Totals(params Inventory[] inventories)
    {
        var totals = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var inventory in inventories)
        {
            foreach (var entry in inventory.ToEntries())
            {
                totals[entry.ItemId] = totals.GetValueOrDefault(entry.ItemId) + entry.Quantity;
            }
        }

        return totals;
    }

    private static TradeExchangeResult Execute(Inventory a, TradeOfferItem[] offerA, Inventory b, TradeOfferItem[] offerB) =>
        TradeExchange.TryExecute(a, offerA, b, offerB, TestGameData.Real);

    [Fact]
    public void SimpleTrade_SwapsTheItems_AndReportsTheChangedSlots()
    {
        var a = InventoryWith(("espada-de-desbravador", 1));
        var b = InventoryWith(("escudo-de-tabuas", 1));

        var result = Execute(a, [new("espada-de-desbravador", 1)], b, [new("escudo-de-tabuas", 1)]);

        Assert.True(result.Success);
        Assert.Equal(TradeCloseReason.Completed, result.Failure);
        Assert.Equal(new InventorySlot("escudo-de-tabuas", 1), a[0]);
        Assert.Equal(new InventorySlot("espada-de-desbravador", 1), b[0]);
        Assert.Equal([0], result.ChangedSlotsA);
        Assert.Equal([0], result.ChangedSlotsB);
    }

    [Fact]
    public void Stacks_AreSplitAndJoined()
    {
        var a = InventoryWith(("tonico-de-cicatriz", 10));
        var b = InventoryWith(("tonico-de-cicatriz", 45), ("infusao-de-vigilia", 3));
        var before = Totals(a, b);

        var result = Execute(a, [new("tonico-de-cicatriz", 8)], b, [new("infusao-de-vigilia", 3)]);

        Assert.True(result.Success);
        Assert.Equal(2, a.CountOf("tonico-de-cicatriz"));
        Assert.Equal(3, a.CountOf("infusao-de-vigilia"));
        Assert.Equal(53, b.CountOf("tonico-de-cicatriz"));
        Assert.Equal(0, b.CountOf("infusao-de-vigilia"));
        Assert.Equal(before, Totals(a, b));
    }

    [Fact]
    public void OneSideEmpty_IsAGift()
    {
        var a = InventoryWith(("tonico-de-cicatriz", 5));
        var b = new Inventory(TestGameData.Real);

        var result = Execute(a, [new("tonico-de-cicatriz", 5)], b, []);

        Assert.True(result.Success);
        Assert.Empty(a.ToEntries());
        Assert.Equal(5, b.CountOf("tonico-de-cicatriz"));
    }

    [Fact]
    public void SlotFreedByTheRemoval_IsUsedByTheAddition()
    {
        // A tem o inventário cheio; a espada que sai abre o espaço do escudo que entra.
        var a = new Inventory(TestGameData.Real);
        Assert.True(a.TryAdd("espada-de-desbravador", 1).Success);
        for (var i = 1; i < Inventory.SlotCount; i++)
        {
            Assert.True(a.TryAdd("gibao-de-tharn", 1).Success);
        }

        var b = InventoryWith(("escudo-de-tabuas", 1));

        var result = Execute(a, [new("espada-de-desbravador", 1)], b, [new("escudo-de-tabuas", 1)]);

        Assert.True(result.Success);
        Assert.Equal(new InventorySlot("escudo-de-tabuas", 1), a[0]);
        Assert.Equal(new InventorySlot("espada-de-desbravador", 1), b[0]);
    }

    [Fact]
    public void InventoryFullOnOneSide_ChangesNeither()
    {
        var a = InventoryWith(("espada-de-desbravador", 1));
        var b = new Inventory(TestGameData.Real);
        for (var i = 0; i < Inventory.SlotCount; i++)
        {
            Assert.True(b.TryAdd("gibao-de-tharn", 1).Success);
        }

        var entriesA = a.ToEntries();
        var entriesB = b.ToEntries();

        var result = Execute(a, [new("espada-de-desbravador", 1)], b, []);

        Assert.False(result.Success);
        Assert.Equal(TradeCloseReason.InventoryFull, result.Failure);
        Assert.Empty(result.ChangedSlotsA);
        Assert.Empty(result.ChangedSlotsB);
        Assert.Equal(entriesA, a.ToEntries());
        Assert.Equal(entriesB, b.ToEntries());
    }

    [Fact]
    public void InventoryFullOnTheFirstSide_ChangesNeither()
    {
        var a = new Inventory(TestGameData.Real);
        for (var i = 0; i < Inventory.SlotCount; i++)
        {
            Assert.True(a.TryAdd("gibao-de-tharn", 1).Success);
        }

        var b = InventoryWith(("escudo-de-tabuas", 1));
        var entriesA = a.ToEntries();
        var entriesB = b.ToEntries();

        var result = Execute(a, [], b, [new("escudo-de-tabuas", 1)]);

        Assert.Equal(TradeCloseReason.InventoryFull, result.Failure);
        Assert.Equal(entriesA, a.ToEntries());
        Assert.Equal(entriesB, b.ToEntries());
    }

    [Fact]
    public void MissingItem_IsOfferUnavailable_AndChangesNeither()
    {
        var a = InventoryWith(("tonico-de-cicatriz", 2));
        var b = InventoryWith(("escudo-de-tabuas", 1));
        var entriesA = a.ToEntries();
        var entriesB = b.ToEntries();

        var result = Execute(a, [new("tonico-de-cicatriz", 3)], b, [new("escudo-de-tabuas", 1)]);

        Assert.False(result.Success);
        Assert.Equal(TradeCloseReason.OfferUnavailable, result.Failure);
        Assert.Equal(entriesA, a.ToEntries());
        Assert.Equal(entriesB, b.ToEntries());

        // Do lado B também.
        result = Execute(a, [new("tonico-de-cicatriz", 1)], b, [new("espada-de-desbravador", 1)]);
        Assert.Equal(TradeCloseReason.OfferUnavailable, result.Failure);
        Assert.Equal(entriesA, a.ToEntries());
        Assert.Equal(entriesB, b.ToEntries());
    }

    [Fact]
    public void TheSameInventoryInstances_AreChanged()
    {
        var a = InventoryWith(("tonico-de-cicatriz", 5));
        var b = new Inventory(TestGameData.Real);
        var sameA = a;
        var sameB = b;

        Assert.True(Execute(a, [new("tonico-de-cicatriz", 5)], b, []).Success);

        Assert.Same(sameA, a);
        Assert.Same(sameB, b);
        Assert.Equal(0, sameA.CountOf("tonico-de-cicatriz"));
        Assert.Equal(5, sameB.CountOf("tonico-de-cicatriz"));
    }

    [Fact]
    public void TotalsOfEachItem_AreKeptInEveryCase()
    {
        var a = InventoryWith(("tonico-de-cicatriz", 30), ("espada-de-desbravador", 1), ("infusao-de-vigilia", 7));
        var b = InventoryWith(("tonico-de-cicatriz", 40), ("escudo-de-tabuas", 1));
        var before = Totals(a, b);

        Assert.True(Execute(
            a, [new("tonico-de-cicatriz", 25), new("espada-de-desbravador", 1)],
            b, [new("tonico-de-cicatriz", 3), new("escudo-de-tabuas", 1)]).Success);
        Assert.Equal(before, Totals(a, b));

        Assert.False(Execute(a, [new("infusao-de-vigilia", 99)], b, []).Success);
        Assert.Equal(before, Totals(a, b));
    }

    [Fact]
    public void BothEmpty_SucceedsWithoutChange()
    {
        var a = InventoryWith(("tonico-de-cicatriz", 1));
        var b = new Inventory(TestGameData.Real);

        var result = Execute(a, [], b, []);

        Assert.True(result.Success);
        Assert.Empty(result.ChangedSlotsA);
        Assert.Empty(result.ChangedSlotsB);
    }

    [Fact]
    public void SameInventoryOnBothSides_Throws()
    {
        var a = new Inventory(TestGameData.Real);

        Assert.Throws<ArgumentException>(() => Execute(a, [], a, []));
    }

    [Fact]
    public void TryApply_AsymmetricSides_ChangeBoth()
    {
        // A paga 100 de ouro e recebe 2 tônicos; B entrega os tônicos e recebe só 98 (a taxa some).
        var a = InventoryWith(("ouro", 150));
        var b = InventoryWith(("tonico-de-cicatriz", 5));

        var result = TradeExchange.TryApply(
            a, [("ouro", 100)], [("tonico-de-cicatriz", 2)],
            b, [("tonico-de-cicatriz", 2)], [("ouro", 98)],
            TestGameData.Real);

        Assert.True(result.Success);
        Assert.Equal(ExchangeSide.None, result.FailedSide);
        Assert.Equal(InventoryRejectReason.None, result.Reason);
        Assert.Equal(50, a.CountOf("ouro"));
        Assert.Equal(2, a.CountOf("tonico-de-cicatriz"));
        Assert.Equal(3, b.CountOf("tonico-de-cicatriz"));
        Assert.Equal(98, b.CountOf("ouro"));
        Assert.Equal([0, 1], result.ChangedSlotsA);
        Assert.Equal([0, 1], result.ChangedSlotsB);
    }

    [Fact]
    public void TryApply_TellsTheFailedSideAndReason_AndChangesNeither()
    {
        var a = InventoryWith(("ouro", 10));
        var b = new Inventory(TestGameData.Real);
        for (var i = 0; i < Inventory.SlotCount; i++)
        {
            Assert.True(b.TryAdd("gibao-de-tharn", 1).Success);
        }

        var entriesA = a.ToEntries();
        var entriesB = b.ToEntries();

        var missing = TradeExchange.TryApply(a, [("ouro", 11)], [], b, [], [], TestGameData.Real);
        Assert.False(missing.Success);
        Assert.Equal(ExchangeSide.A, missing.FailedSide);
        Assert.Equal(InventoryRejectReason.NotEnough, missing.Reason);

        var full = TradeExchange.TryApply(a, [("ouro", 5)], [], b, [], [("ouro", 5)], TestGameData.Real);
        Assert.False(full.Success);
        Assert.Equal(ExchangeSide.B, full.FailedSide);
        Assert.Equal(InventoryRejectReason.Full, full.Reason);
        Assert.Empty(full.ChangedSlotsA);
        Assert.Empty(full.ChangedSlotsB);

        Assert.Equal(entriesA, a.ToEntries());
        Assert.Equal(entriesB, b.ToEntries());
    }

    [Fact]
    public void TryApply_SameInventoryOnBothSides_Throws()
    {
        var a = new Inventory(TestGameData.Real);

        Assert.Throws<ArgumentException>(() => TradeExchange.TryApply(a, [], [], a, [], [], TestGameData.Real));
    }
}
