using Valdren.Shared.Messages;
using Valdren.Shared.Shops;

namespace Valdren.Tests;

/// <summary>O espelho das lojas de jogador no cliente (#237): a montagem, a loja vista e as placas.</summary>
public class ClientShopStateTests
{
    private const string Tonic = "tonico-de-cicatriz";
    private const string Sword = "espada-de-desbravador";

    private readonly ClientShopState _state = new();

    private static ShopContents Contents(int owner = 7, int shopId = 3) => new(
        owner, shopId, PlayerShopKind.Sell, "Barato", "Ana", [new ShopListing(Tonic, 5, 10), new ShopListing(Sword, 0, 500)]);

    [Fact]
    public void AddItem_UsesTheSlotQuantity_LimitedToTheInventory_AndSumsTheSameItem()
    {
        Assert.True(_state.AddItem(Tonic, 30, 40));
        Assert.Equal([new ShopListing(Tonic, 30, 1)], _state.SetupListings);

        Assert.True(_state.AddItem(Tonic, 30, 40));
        Assert.Equal([new ShopListing(Tonic, 40, 1)], _state.SetupListings);

        // Já no total do inventário: nada muda.
        Assert.False(_state.AddItem(Tonic, 5, 40));
        Assert.False(_state.AddItem(null, 1, 1));
        Assert.False(_state.AddItem(Sword, 0, 1));
        Assert.False(_state.AddItem(Sword, 1, 0));
    }

    [Fact]
    public void AddItem_StopsAtTheMaximumOfEntries()
    {
        for (var i = 0; i < ShopRules.MaxListings; i++)
        {
            Assert.True(_state.AddItem($"item-{i}", 1, 1));
        }

        Assert.False(_state.AddItem("mais-um", 1, 1));
        Assert.Equal(ShopRules.MaxListings, _state.SetupListings.Count);
    }

    [Fact]
    public void QuantityPriceAndRemove_ChangeTheEntry()
    {
        _state.AddItem(Tonic, 5, 5);
        _state.AddItem(Sword, 1, 1);

        Assert.True(_state.SetQuantity(0, 3));
        Assert.False(_state.SetQuantity(0, 0));
        Assert.False(_state.SetQuantity(5, 1));
        Assert.True(_state.SetPrice(1, 250));
        Assert.False(_state.SetPrice(1, 0));
        Assert.False(_state.SetPrice(1, ShopRules.MaxUnitPrice + 1));
        Assert.Equal([new ShopListing(Tonic, 3, 1), new ShopListing(Sword, 1, 250)], _state.SetupListings);

        Assert.True(_state.RemoveAt(0));
        Assert.False(_state.RemoveAt(3));
        Assert.Equal([new ShopListing(Sword, 1, 250)], _state.SetupListings);
    }

    [Fact]
    public void BuildOpen_CarriesKindTitleAndEntries()
    {
        Assert.Null(_state.BuildOpen());

        _state.SetKind(PlayerShopKind.Buy);
        _state.SetTitle("Compro tônicos");
        _state.AddItem(Tonic, 2, 2);
        _state.SetPrice(0, 15);

        Assert.Equal(
            new ShopOpen(PlayerShopKind.Buy, "Compro tônicos", [new ShopListing(Tonic, 2, 15)]),
            _state.BuildOpen());

        _state.ClearSetup();
        Assert.Empty(_state.SetupListings);
        Assert.Equal(PlayerShopKind.Sell, _state.SetupKind);
        Assert.Equal(string.Empty, _state.SetupTitle);
    }

    [Fact]
    public void BuildDeal_UsesTheViewedShopIdIndexAndPrice()
    {
        Assert.Null(_state.BuildDeal(0, 1));

        _state.ApplyContents(Contents());

        Assert.Equal(new ShopDeal(7, 3, 0, 2, 10), _state.BuildDeal(0, 2));
        Assert.Equal(new ShopDeal(7, 3, 1, 1, 500), _state.BuildDeal(1, 1));
        Assert.Null(_state.BuildDeal(2, 1));
        Assert.Null(_state.BuildDeal(-1, 1));
        Assert.Null(_state.BuildDeal(0, 0));
    }

    [Fact]
    public void Signs_AreKeptByEntity_AndAnEmptySignOfTheViewedShopClosesIt()
    {
        _state.ApplyContents(Contents(owner: 7));

        Assert.False(_state.ApplySign(new ShopSign(7, PlayerShopKind.Sell, "Barato")));
        Assert.False(_state.ApplySign(new ShopSign(8, PlayerShopKind.Buy, "Compro")));
        Assert.True(_state.HasSign(7));
        Assert.Equal(PlayerShopKind.Buy, _state.SignOf(8)?.Kind);

        // Placa vazia de outra entidade: a loja vista fica.
        Assert.False(_state.ApplySign(new ShopSign(8, PlayerShopKind.Unknown, string.Empty)));
        Assert.False(_state.HasSign(8));
        Assert.NotNull(_state.Viewed);

        // Placa vazia do dono da loja vista: fecha.
        Assert.True(_state.ApplySign(new ShopSign(7, PlayerShopKind.Unknown, string.Empty)));
        Assert.Null(_state.Viewed);
        Assert.False(_state.HasSign(7));
    }

    [Fact]
    public void ForgetEntityAndClear()
    {
        _state.ApplySign(new ShopSign(7, PlayerShopKind.Sell, "Barato"));
        _state.ApplyContents(Contents());
        _state.AddItem(Tonic, 1, 1);

        _state.ForgetEntity(7);
        Assert.False(_state.HasSign(7));
        Assert.NotNull(_state.Viewed);

        _state.CloseViewed();
        Assert.Null(_state.Viewed);

        _state.ApplySign(new ShopSign(9, PlayerShopKind.Sell, "Outra"));
        _state.ApplyContents(Contents());
        _state.Clear();
        Assert.False(_state.HasSign(9));
        Assert.Null(_state.Viewed);
        Assert.Empty(_state.SetupListings);
    }
}
