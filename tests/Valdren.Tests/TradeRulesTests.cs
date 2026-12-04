using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Trade;

namespace Valdren.Tests;

/// <summary>Regras puras da troca: o que pode ser trocado, a normalização e a validação da oferta.</summary>
public class TradeRulesTests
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

    [Fact]
    public void ProvisionalValues_AreTheProposedOnes()
    {
        Assert.Equal(5, TradeRules.RangeTiles);
        Assert.Equal(10, TradeRules.MaxOfferEntries);
        Assert.Equal(TimeSpan.FromSeconds(30), TradeRules.RequestTimeout);
    }

    [Theory]
    [InlineData("espada-de-desbravador", true)]
    [InlineData("tonico-de-cicatriz", true)]
    [InlineData("pedra-com-marca", false)]
    [InlineData("carta-do-comprador", false)]
    [InlineData("ouro", true)]
    public void IsTradable_EverythingButQuestItems(string itemId, bool tradable)
    {
        Assert.True(TestGameData.Real.TryGetItem(itemId, out var item));
        Assert.Equal(tradable, TradeRules.IsTradable(item));
    }

    [Fact]
    public void NormalizeOffer_MergesById_InOrdinalOrder()
    {
        TradeOfferItem[] items =
        [
            new("tonico-de-cicatriz", 2),
            new("espada-de-desbravador", 1),
            new("tonico-de-cicatriz", 3),
        ];

        Assert.Null(TradeRules.NormalizeOffer(items, out var normalized));
        Assert.Equal(
            new[] { new TradeOfferItem("espada-de-desbravador", 1), new TradeOfferItem("tonico-de-cicatriz", 5) },
            normalized);
    }

    [Fact]
    public void NormalizeOffer_NullOrEmpty_IsAnEmptyOffer()
    {
        Assert.Null(TradeRules.NormalizeOffer(null, out var fromNull));
        Assert.Empty(fromNull);
        Assert.Null(TradeRules.NormalizeOffer([], out var fromEmpty));
        Assert.Empty(fromEmpty);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void NormalizeOffer_QuantityBelowOne_IsInvalidQuantity(int quantity)
    {
        Assert.Equal(
            TradeRejectReason.InvalidQuantity,
            TradeRules.NormalizeOffer([new TradeOfferItem("tonico-de-cicatriz", 1), new("espada-de-desbravador", quantity)], out var normalized));
        Assert.Empty(normalized);
    }

    [Fact]
    public void NormalizeOffer_NullEntryOrId_OrOverflow_IsInvalidQuantity()
    {
        Assert.Equal(TradeRejectReason.InvalidQuantity, TradeRules.NormalizeOffer([null!], out _));
        Assert.Equal(TradeRejectReason.InvalidQuantity, TradeRules.NormalizeOffer([new TradeOfferItem(null!, 1)], out _));
        Assert.Equal(
            TradeRejectReason.InvalidQuantity,
            TradeRules.NormalizeOffer([new("tonico-de-cicatriz", int.MaxValue), new("tonico-de-cicatriz", 1)], out _));
    }

    [Fact]
    public void ValidateOffer_Accepts_AndReturnsTheNormalizedOffer()
    {
        var inventory = InventoryWith(("tonico-de-cicatriz", 5), ("espada-de-desbravador", 1));

        Assert.Null(TradeRules.ValidateOffer(
            [new("tonico-de-cicatriz", 2), new("espada-de-desbravador", 1), new("tonico-de-cicatriz", 3)],
            inventory,
            TestGameData.Real,
            out var normalized));
        Assert.Equal(
            new[] { new TradeOfferItem("espada-de-desbravador", 1), new TradeOfferItem("tonico-de-cicatriz", 5) },
            normalized);
    }

    [Fact]
    public void ValidateOffer_EmptyOffer_IsAccepted()
    {
        Assert.Null(TradeRules.ValidateOffer([], new Inventory(TestGameData.Real), TestGameData.Real, out var normalized));
        Assert.Empty(normalized);
    }

    [Fact]
    public void ValidateOffer_RejectsInOrder()
    {
        var inventory = InventoryWith(("tonico-de-cicatriz", 5), ("pedra-com-marca", 3));

        // Quantidade inválida vem antes do item de missão.
        Assert.Equal(
            TradeRejectReason.InvalidQuantity,
            TradeRules.ValidateOffer([new("pedra-com-marca", 1), new("tonico-de-cicatriz", 0)], inventory, TestGameData.Real, out _));

        // Item de missão e item inexistente.
        Assert.Equal(
            TradeRejectReason.ItemNotTradable,
            TradeRules.ValidateOffer([new("pedra-com-marca", 1)], inventory, TestGameData.Real, out _));
        Assert.Equal(
            TradeRejectReason.ItemNotTradable,
            TradeRules.ValidateOffer([new("nao-existe", 1)], inventory, TestGameData.Real, out _));

        // O item não trocável vem antes da falta: o inventário não tem a espada.
        Assert.Equal(
            TradeRejectReason.ItemNotTradable,
            TradeRules.ValidateOffer([new("espada-de-desbravador", 1), new("pedra-com-marca", 1)], inventory, TestGameData.Real, out _));

        // Falta.
        Assert.Equal(
            TradeRejectReason.NotEnough,
            TradeRules.ValidateOffer([new("tonico-de-cicatriz", 6)], inventory, TestGameData.Real, out var normalized));
        Assert.Empty(normalized);
    }

    [Fact]
    public void ValidateOffer_MoreThanTenDistinctEntries_IsOfferTooLarge_BeforeNotEnough()
    {
        var ids = TestGameData.Real.Items
            .Where(TradeRules.IsTradable)
            .Select(i => i.Id)
            .Take(TradeRules.MaxOfferEntries + 1)
            .ToArray();
        Assert.Equal(TradeRules.MaxOfferEntries + 1, ids.Length);

        // O inventário está vazio: o tamanho vem antes da falta.
        Assert.Equal(
            TradeRejectReason.OfferTooLarge,
            TradeRules.ValidateOffer(
                ids.Select(id => new TradeOfferItem(id, 1)).ToArray(), new Inventory(TestGameData.Real), TestGameData.Real, out _));

        // Dez entradas distintas, com o inventário certo, passam.
        var inventory = InventoryWith(ids.Take(TradeRules.MaxOfferEntries).Select(id => (id, 1)).ToArray());
        Assert.Null(TradeRules.ValidateOffer(
            ids.Take(TradeRules.MaxOfferEntries).Select(id => new TradeOfferItem(id, 1)).ToArray(),
            inventory,
            TestGameData.Real,
            out var normalized));
        Assert.Equal(TradeRules.MaxOfferEntries, normalized.Length);
    }

    [Fact]
    public void ValidateOffer_RepeatedEntriesCountOnceTowardsTheLimit_AndSumForTheInventory()
    {
        var inventory = InventoryWith(("tonico-de-cicatriz", 4));

        Assert.Equal(
            TradeRejectReason.NotEnough,
            TradeRules.ValidateOffer([new("tonico-de-cicatriz", 3), new("tonico-de-cicatriz", 2)], inventory, TestGameData.Real, out _));
        Assert.Null(TradeRules.ValidateOffer(
            Enumerable.Repeat(new TradeOfferItem("tonico-de-cicatriz", 1), 4).ToArray(), inventory, TestGameData.Real, out var normalized));
        Assert.Equal(new TradeOfferItem("tonico-de-cicatriz", 4), Assert.Single(normalized));
    }
}
