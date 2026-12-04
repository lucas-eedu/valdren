using System.Globalization;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Shops;

/// <summary>
/// Textos do cliente para a loja de jogador: o menu, as janelas, os negócios,
/// os fechamentos e as recusas (ver
/// <c>docs/tecnico/2026-12-04-lojas-de-jogador.md</c>). PROVISÓRIO: ver
/// <c>docs/design/2026-12-04-valores-provisorios-lojas.md</c>.
/// </summary>
public static class ShopTexts
{
    /// <summary>Item do menu do botão direito num jogador com loja.</summary>
    public const string ViewShop = "Ver loja";

    /// <summary>Botão de abrir a loja.</summary>
    public const string OpenShop = "Abrir loja";

    /// <summary>Botão de fechar a loja.</summary>
    public const string CloseShop = "Fechar loja";

    /// <summary>Tipo de loja de venda.</summary>
    public const string SellShop = "Loja de venda";

    /// <summary>Tipo de loja de compra.</summary>
    public const string BuyShop = "Loja de compra";

    /// <summary>Rótulo do campo de título.</summary>
    public const string TitleLabel = "Título da loja";

    /// <summary>Botão de comprar (loja de venda).</summary>
    public const string Buy = "Comprar";

    /// <summary>Botão de vender (loja de compra).</summary>
    public const string Sell = "Vender";

    /// <summary>Rótulo de quantidade.</summary>
    public const string Quantity = "Quantidade";

    /// <summary>Rótulo de preço.</summary>
    public const string Price = "Preço";

    /// <summary>Entrada esgotada.</summary>
    public const string SoldOut = "Esgotado";

    /// <summary>A loja vista fechou.</summary>
    public const string ViewedShopClosed = "A loja fechou.";

    /// <summary>Dica da montagem: como pôr e tirar itens.</summary>
    public const string DropHint = "Arraste itens do inventário para cá.";

    /// <summary>Nome do tipo de loja.</summary>
    public static string KindName(PlayerShopKind kind) => kind == PlayerShopKind.Buy ? BuyShop : SellShop;

    /// <summary>Botão de negócio na janela da loja vista: "Comprar" na de venda, "Vender" na de compra.</summary>
    public static string DealButton(PlayerShopKind kind) => kind == PlayerShopKind.Buy ? Sell : Buy;

    /// <summary>Quantidade que resta numa entrada.</summary>
    public static string Remaining(int quantity) => quantity <= 0 ? SoldOut : $"Restam {Number(quantity)}";

    /// <summary>
    /// Linha do chat do negócio feito.
    /// </summary>
    /// <param name="kind">Tipo da loja.</param>
    /// <param name="deal">O negócio, como o servidor mandou.</param>
    /// <param name="itemName">Nome do item para mostrar.</param>
    public static string DealCompleted(PlayerShopKind kind, ShopDealCompleted deal, string itemName)
    {
        ArgumentNullException.ThrowIfNull(deal);
        var q = Number(deal.Quantity);
        var total = Number(deal.Total);
        var tax = Number(deal.Tax);
        var other = deal.OtherName;
        if (deal.IsOwner)
        {
            return kind == PlayerShopKind.Buy
                ? $"{other} vendeu {itemName} x{q} por {total} de ouro."
                : $"{other} comprou {itemName} x{q} por {total} de ouro (taxa {tax}).";
        }

        return kind == PlayerShopKind.Buy
            ? $"Você vendeu {itemName} x{q} a {other} por {total} de ouro (taxa {tax})."
            : $"Você comprou {itemName} x{q} de {other} por {total} de ouro.";
    }

    /// <summary>Linha do chat de cada fechamento da própria loja.</summary>
    public static string Closed(ShopCloseReason reason) => reason switch
    {
        ShopCloseReason.Closed => "Você fechou a loja.",
        ShopCloseReason.Moved => "A loja fechou porque você se moveu.",
        ShopCloseReason.Died => "A loja fechou porque você morreu.",
        ShopCloseReason.Completed => "Tudo negociado: a loja fechou.",
        _ => "A loja fechou.",
    };

    /// <summary>Linha do chat de cada recusa.</summary>
    public static string Rejected(ShopRejectReason reason) => reason switch
    {
        ShopRejectReason.InvalidKind => "Tipo de loja inválido.",
        ShopRejectReason.Dead => "Não é possível abrir loja morto.",
        ShopRejectReason.NotInSafeZone => "Lojas só em zona segura.",
        ShopRejectReason.InCombat => "Não é possível abrir loja em combate.",
        ShopRejectReason.AlreadyOpen => "Sua loja já está aberta.",
        ShopRejectReason.Busy => "Termine a troca antes de abrir a loja.",
        ShopRejectReason.InvalidTitle => $"Título inválido (até {ShopRules.MaxTitleLength} caracteres).",
        ShopRejectReason.NoListings => "Coloque pelo menos um item.",
        ShopRejectReason.TooManyListings => $"Itens demais (máximo de {ShopRules.MaxListings}).",
        ShopRejectReason.InvalidQuantity => "Quantidade inválida.",
        ShopRejectReason.InvalidPrice => "Preço inválido (de 1 a 10.000.000).",
        ShopRejectReason.TotalTooHigh => "Total alto demais.",
        ShopRejectReason.ItemNotTradable => "Esse item não pode ser negociado.",
        ShopRejectReason.DuplicateItem => "Item repetido na loja.",
        ShopRejectReason.NotEnough => "Você não tem essa quantidade.",
        ShopRejectReason.NotEnoughGold => "Ouro insuficiente.",
        ShopRejectReason.ShopNotFound => "Essa loja não existe mais.",
        ShopRejectReason.TooFar => "Longe demais da loja.",
        ShopRejectReason.ShopChanged => "A loja mudou; confira de novo.",
        ShopRejectReason.OwnShop => "Essa loja é sua.",
        ShopRejectReason.SoldOut => "Não há tantas unidades.",
        ShopRejectReason.OwnerUnavailable => "O dono da loja não tem mais isso.",
        ShopRejectReason.InventoryFull => "Inventário cheio.",
        ShopRejectReason.OwnerInventoryFull => "O inventário do dono está cheio.",
        _ => "Não foi possível concluir o pedido da loja.",
    };

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
