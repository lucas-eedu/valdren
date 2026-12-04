using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Shops;

namespace Valdren.Tests;

/// <summary>
/// O negócio atômico da loja de jogador (#237), nos dois tipos de loja: os
/// dois inventários mudam juntos ou nenhum muda, a taxa sai de quem recebe o
/// ouro e some.
/// </summary>
public class ShopExchangeTests
{
    private const string Tonic = "tonico-de-cicatriz";
    private const string Gold = "ouro";
    private const string Filler = "gibao-de-tharn";

    private static Inventory InventoryWith(params (string ItemId, int Quantity)[] items)
    {
        var inventory = new Inventory(TestGameData.Real);
        foreach (var (itemId, quantity) in items)
        {
            Assert.True(inventory.TryAdd(itemId, quantity).Success);
        }

        return inventory;
    }

    /// <summary>Inventário com todos os espaços ocupados por itens que não empilham, mais os dados no começo.</summary>
    private static Inventory FullInventoryWith(params (string ItemId, int Quantity)[] items)
    {
        var inventory = InventoryWith(items);
        while (inventory.TryAdd(Filler, 1).Success)
        {
        }

        return inventory;
    }

    private static ShopExchangeResult Execute(
        PlayerShopKind kind, Inventory owner, Inventory customer, int quantity = 2, int unitPrice = 50) =>
        ShopExchange.TryExecute(kind, owner, customer, Tonic, quantity, unitPrice, TestGameData.Real);

    private static int Count(Inventory inventory, string itemId) => inventory.CountOf(itemId);

    [Fact]
    public void Sell_OwnerGivesTheItem_AndReceivesTheTotalMinusTax()
    {
        var owner = InventoryWith((Tonic, 5));
        var customer = InventoryWith((Gold, 150));

        var result = Execute(PlayerShopKind.Sell, owner, customer);

        Assert.True(result.Success);
        Assert.Null(result.Failure);
        Assert.Equal(100, result.Total);
        Assert.Equal(2, result.Tax);
        Assert.Equal(3, Count(owner, Tonic));
        Assert.Equal(98, Count(owner, Gold));
        Assert.Equal(2, Count(customer, Tonic));
        Assert.Equal(50, Count(customer, Gold));
        Assert.Equal([0, 1], result.ChangedOwnerSlots);
        Assert.Equal([0, 1], result.ChangedCustomerSlots);
    }

    [Fact]
    public void Buy_CustomerGivesTheItem_AndReceivesTheTotalMinusTax()
    {
        var owner = InventoryWith((Gold, 150));
        var customer = InventoryWith((Tonic, 5));

        var result = Execute(PlayerShopKind.Buy, owner, customer);

        Assert.True(result.Success);
        Assert.Equal(100, result.Total);
        Assert.Equal(2, result.Tax);
        Assert.Equal(50, Count(owner, Gold));
        Assert.Equal(2, Count(owner, Tonic));
        Assert.Equal(3, Count(customer, Tonic));
        Assert.Equal(98, Count(customer, Gold));
    }

    [Theory]
    [InlineData(PlayerShopKind.Sell)]
    [InlineData(PlayerShopKind.Buy)]
    public void SmallTotal_HasNoTax(PlayerShopKind kind)
    {
        var owner = kind == PlayerShopKind.Sell ? InventoryWith((Tonic, 5)) : InventoryWith((Gold, 100));
        var customer = kind == PlayerShopKind.Sell ? InventoryWith((Gold, 100)) : InventoryWith((Tonic, 5));

        var result = Execute(kind, owner, customer, quantity: 2, unitPrice: 10);

        Assert.True(result.Success);
        Assert.Equal(20, result.Total);
        Assert.Equal(0, result.Tax);
        Assert.Equal(100, Count(owner, Gold) + Count(customer, Gold));
    }

    [Fact]
    public void TotalMinusTaxZero_AddsNoGold()
    {
        // Total 1: taxa 0, então recebe 1. Não há caso real de total − taxa = 0
        // com total ≥ 1 e taxa de 2 %; o caminho sem adição é o do total 0,
        // recusado antes por preço. Conferimos que o ouro recebido nunca falta.
        var owner = InventoryWith((Tonic, 1));
        var customer = InventoryWith((Gold, 1));

        var result = Execute(PlayerShopKind.Sell, owner, customer, quantity: 1, unitPrice: 1);

        Assert.True(result.Success);
        Assert.Equal(0, result.Tax);
        Assert.Equal(1, Count(owner, Gold));
        Assert.Equal(0, Count(customer, Gold));
    }

    [Fact]
    public void ReceiverWithFullInventory_StillSucceeds_WhenTheGoldJoinsAStack()
    {
        // O dono da loja de venda tem o inventário cheio, mas já tem uma pilha de ouro.
        var owner = FullInventoryWith((Tonic, 2), (Gold, 1));
        var customer = InventoryWith((Gold, 100));

        var result = Execute(PlayerShopKind.Sell, owner, customer);

        Assert.True(result.Success);
        Assert.Equal(99, Count(owner, Gold));
    }

    public static TheoryData<PlayerShopKind, string, ShopRejectReason> Failures() => new()
    {
        { PlayerShopKind.Sell, "cliente-sem-ouro", ShopRejectReason.NotEnoughGold },
        { PlayerShopKind.Sell, "dono-sem-item", ShopRejectReason.OwnerUnavailable },
        { PlayerShopKind.Sell, "cliente-cheio", ShopRejectReason.InventoryFull },
        { PlayerShopKind.Sell, "dono-cheio", ShopRejectReason.OwnerInventoryFull },
        { PlayerShopKind.Buy, "cliente-sem-item", ShopRejectReason.NotEnough },
        { PlayerShopKind.Buy, "dono-sem-ouro", ShopRejectReason.OwnerUnavailable },
        { PlayerShopKind.Buy, "cliente-cheio", ShopRejectReason.InventoryFull },
        { PlayerShopKind.Buy, "dono-cheio", ShopRejectReason.OwnerInventoryFull },
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public void EachFailure_ChangesNeither(PlayerShopKind kind, string scenario, ShopRejectReason expected)
    {
        var sell = kind == PlayerShopKind.Sell;
        var (owner, customer) = scenario switch
        {
            "cliente-sem-ouro" => (InventoryWith((Tonic, 5)), InventoryWith((Gold, 99))),
            "dono-sem-item" => (InventoryWith((Tonic, 1)), InventoryWith((Gold, 100))),
            "cliente-sem-item" => (InventoryWith((Gold, 100)), InventoryWith((Tonic, 1))),
            "dono-sem-ouro" => (InventoryWith((Gold, 99)), InventoryWith((Tonic, 5))),
            // Cheio de verdade: o que sai não esvazia o espaço, e o que entra não tem pilha.
            "cliente-cheio" => sell
                ? (InventoryWith((Tonic, 5)), FullInventoryWith((Gold, 150)))
                : (InventoryWith((Gold, 100)), FullInventoryWith((Tonic, 5))),
            "dono-cheio" => sell
                ? (FullInventoryWith((Tonic, 5)), InventoryWith((Gold, 100)))
                : (FullInventoryWith((Gold, 150)), InventoryWith((Tonic, 5))),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
        };
        var ownerBefore = owner.ToEntries();
        var customerBefore = customer.ToEntries();

        var result = Execute(kind, owner, customer);

        Assert.False(result.Success);
        Assert.Equal(expected, result.Failure);
        Assert.Empty(result.ChangedOwnerSlots);
        Assert.Empty(result.ChangedCustomerSlots);
        Assert.Equal(ownerBefore, owner.ToEntries());
        Assert.Equal(customerBefore, customer.ToEntries());
    }

    [Fact]
    public void TheSameInstances_AreChanged()
    {
        var owner = InventoryWith((Tonic, 5));
        var customer = InventoryWith((Gold, 150));
        var sameOwner = owner;
        var sameCustomer = customer;

        Assert.True(Execute(PlayerShopKind.Sell, owner, customer).Success);

        Assert.Same(sameOwner, owner);
        Assert.Same(sameCustomer, customer);
        Assert.Equal(3, sameOwner.CountOf(Tonic));
        Assert.Equal(2, sameCustomer.CountOf(Tonic));
    }

    [Theory]
    [InlineData(PlayerShopKind.Sell, 3, 333)]
    [InlineData(PlayerShopKind.Buy, 4, 77)]
    [InlineData(PlayerShopKind.Sell, 1, 49)]
    public void Conservation_ItemsKept_AndGoldBeforeIsGoldAfterPlusTax(PlayerShopKind kind, int quantity, int unitPrice)
    {
        var owner = kind == PlayerShopKind.Sell
            ? InventoryWith((Tonic, 10), (Gold, 7))
            : InventoryWith((Gold, 5000), (Tonic, 1));
        var customer = kind == PlayerShopKind.Sell
            ? InventoryWith((Gold, 5000), (Tonic, 2))
            : InventoryWith((Tonic, 10), (Gold, 3));
        var tonicBefore = Count(owner, Tonic) + Count(customer, Tonic);
        var goldBefore = Count(owner, Gold) + Count(customer, Gold);

        var result = Execute(kind, owner, customer, quantity, unitPrice);

        Assert.True(result.Success);
        Assert.Equal(tonicBefore, Count(owner, Tonic) + Count(customer, Tonic));
        Assert.Equal(goldBefore, Count(owner, Gold) + Count(customer, Gold) + result.Tax);
        Assert.Equal((int)ShopRules.Tax((long)quantity * unitPrice), result.Tax);
    }

    [Fact]
    public void InvalidArguments_AreRejectedWithoutChange()
    {
        var owner = InventoryWith((Tonic, 5));
        var customer = InventoryWith((Gold, 150));

        Assert.Equal(ShopRejectReason.InvalidKind, Execute(PlayerShopKind.Unknown, owner, customer).Failure);
        Assert.Equal(ShopRejectReason.InvalidQuantity, Execute(PlayerShopKind.Sell, owner, customer, quantity: 0).Failure);
        Assert.Equal(ShopRejectReason.InvalidPrice, Execute(PlayerShopKind.Sell, owner, customer, unitPrice: 0).Failure);
        Assert.Equal(
            ShopRejectReason.TotalTooHigh,
            Execute(PlayerShopKind.Sell, owner, customer, quantity: 101, unitPrice: 10_000_000).Failure);
        Assert.Equal(5, Count(owner, Tonic));
        Assert.Equal(150, Count(customer, Gold));
    }
}
