using Valdren.Shared.Messages;
using Valdren.Shared.Shops;

namespace Valdren.Tests;

/// <summary>Textos provisórios da loja de jogador (#237).</summary>
public class ShopTextsTests
{
    public static TheoryData<ShopRejectReason> RejectReasons() => new(Enum.GetValues<ShopRejectReason>());

    public static TheoryData<ShopCloseReason> CloseReasons() => new(Enum.GetValues<ShopCloseReason>());

    [Theory]
    [MemberData(nameof(RejectReasons))]
    public void EveryRejectReason_HasAText(ShopRejectReason reason)
    {
        Assert.False(string.IsNullOrWhiteSpace(ShopTexts.Rejected(reason)));
    }

    [Theory]
    [MemberData(nameof(CloseReasons))]
    public void EveryCloseReason_HasAText(ShopCloseReason reason)
    {
        Assert.False(string.IsNullOrWhiteSpace(ShopTexts.Closed(reason)));
    }

    [Fact]
    public void KnownReasons_HaveTheirOwnText()
    {
        var generic = ShopTexts.Rejected(ShopRejectReason.Unknown);
        foreach (var reason in Enum.GetValues<ShopRejectReason>().Where(r => r != ShopRejectReason.Unknown))
        {
            Assert.NotEqual(generic, ShopTexts.Rejected(reason));
        }

        Assert.Equal("Lojas só em zona segura.", ShopTexts.Rejected(ShopRejectReason.NotInSafeZone));
        Assert.Equal("Título inválido (até 24 caracteres).", ShopTexts.Rejected(ShopRejectReason.InvalidTitle));
        Assert.Equal("Itens demais (máximo de 8).", ShopTexts.Rejected(ShopRejectReason.TooManyListings));
        Assert.Equal("Preço inválido (de 1 a 10.000.000).", ShopTexts.Rejected(ShopRejectReason.InvalidPrice));
        Assert.Equal("A loja fechou porque você se moveu.", ShopTexts.Closed(ShopCloseReason.Moved));
        Assert.Equal("Tudo negociado: a loja fechou.", ShopTexts.Closed(ShopCloseReason.Completed));
    }

    [Fact]
    public void DealLines_ForCustomerAndOwner_InBothKinds()
    {
        var asCustomer = new ShopDealCompleted(7, "tonico-de-cicatriz", 2, 100, 2, "Ana", false);
        var asOwner = new ShopDealCompleted(7, "tonico-de-cicatriz", 2, 100, 2, "Brann", true);

        Assert.Equal(
            "Você comprou Tônico x2 de Ana por 100 de ouro.",
            ShopTexts.DealCompleted(PlayerShopKind.Sell, asCustomer, "Tônico"));
        Assert.Equal(
            "Brann comprou Tônico x2 por 100 de ouro (taxa 2).",
            ShopTexts.DealCompleted(PlayerShopKind.Sell, asOwner, "Tônico"));
        Assert.Equal(
            "Você vendeu Tônico x2 a Ana por 100 de ouro (taxa 2).",
            ShopTexts.DealCompleted(PlayerShopKind.Buy, asCustomer, "Tônico"));
        Assert.Equal(
            "Brann vendeu Tônico x2 por 100 de ouro.",
            ShopTexts.DealCompleted(PlayerShopKind.Buy, asOwner, "Tônico"));
    }

    [Fact]
    public void MenuAndWindowTexts()
    {
        Assert.Equal("Ver loja", ShopTexts.ViewShop);
        Assert.Equal("Comprar", ShopTexts.DealButton(PlayerShopKind.Sell));
        Assert.Equal("Vender", ShopTexts.DealButton(PlayerShopKind.Buy));
        Assert.Equal("Loja de venda", ShopTexts.KindName(PlayerShopKind.Sell));
        Assert.Equal("Loja de compra", ShopTexts.KindName(PlayerShopKind.Buy));
        Assert.Equal("Restam 3", ShopTexts.Remaining(3));
        Assert.Equal("Esgotado", ShopTexts.Remaining(0));
    }
}
