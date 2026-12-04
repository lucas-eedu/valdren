using Valdren.Shared.Data;
using Valdren.Shared.Economy;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Trade;

namespace Valdren.Shared.Shops;

/// <summary>
/// Regras puras da loja de jogador (ver
/// <c>docs/tecnico/2026-12-04-lojas-de-jogador.md</c>): alcance, limites,
/// título, a validação das entradas na abertura, o total e a taxa. Sem
/// relógio, rede nem banco. Os valores são PROVISÓRIOS: ver
/// <c>docs/design/2026-12-04-valores-provisorios-lojas.md</c>.
/// </summary>
public static class ShopRules
{
    /// <summary>Distância máxima (Chebyshev, em tiles, na mesma zona) para ver e negociar. PROVISÓRIO.</summary>
    public const int RangeTiles = 5;

    /// <summary>Máximo de entradas numa loja. PROVISÓRIO.</summary>
    public const int MaxListings = 8;

    /// <summary>Tamanho máximo do título, depois de aparado. PROVISÓRIO.</summary>
    public const int MaxTitleLength = 24;

    /// <summary>Preço unitário mínimo, em ouro. PROVISÓRIO.</summary>
    public const int MinUnitPrice = 1;

    /// <summary>Preço unitário máximo, em ouro. PROVISÓRIO.</summary>
    public const int MaxUnitPrice = 10_000_000;

    /// <summary>Total máximo (preço × quantidade) de uma entrada, em ouro. PROVISÓRIO.</summary>
    public const long MaxListingTotal = 1_000_000_000;

    /// <summary>Taxa de cada negócio, em porcentagem do total, arredondada para baixo. PROVISÓRIO.</summary>
    public const int TaxPercent = 2;

    /// <summary>Diz se o tipo de loja é válido (<see cref="PlayerShopKind.Sell"/> ou <see cref="PlayerShopKind.Buy"/>).</summary>
    public static bool IsValidKind(PlayerShopKind kind) => kind is PlayerShopKind.Sell or PlayerShopKind.Buy;

    /// <summary>
    /// Apara os espaços do título e o confere: vazio, com mais de
    /// <see cref="MaxTitleLength"/> caracteres ou com caractere de controle é
    /// recusado.
    /// </summary>
    /// <param name="title">Título como veio.</param>
    /// <param name="normalized">O título aparado, no sucesso; vazio na recusa.</param>
    /// <returns><c>true</c> se o título é válido.</returns>
    public static bool NormalizeTitle(string? title, out string normalized)
    {
        normalized = string.Empty;
        var trimmed = title?.Trim() ?? string.Empty;
        if (trimmed.Length == 0 || trimmed.Length > MaxTitleLength || trimmed.Any(char.IsControl))
        {
            return false;
        }

        normalized = trimmed;
        return true;
    }

    /// <summary>
    /// Diz se o item pode entrar numa loja: o que pode ser trocado
    /// (<see cref="TradeRules.IsTradable"/>), menos o próprio ouro (a moeda da loja).
    /// </summary>
    public static bool IsListable(ItemData item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return TradeRules.IsTradable(item)
            && item.Type != ItemType.Currency
            && !string.Equals(item.Id, EconomyRules.GoldItemId, StringComparison.Ordinal);
    }

    /// <summary>Total de uma entrada: preço unitário × quantidade, sem estouro.</summary>
    public static long Total(int unitPrice, int quantity) => (long)unitPrice * quantity;

    /// <summary>Taxa do negócio: <see cref="TaxPercent"/>% do total, arredondada para baixo; 0 com total menor ou igual a 0.</summary>
    public static long Tax(long total) => total <= 0 ? 0 : total * TaxPercent / 100;

    /// <summary>
    /// Valida as entradas da abertura contra o inventário do dono. Recusas,
    /// nesta ordem (cada regra conferida em todas as entradas antes da
    /// próxima): <see cref="ShopRejectReason.InvalidKind"/>,
    /// <see cref="ShopRejectReason.NoListings"/>,
    /// <see cref="ShopRejectReason.TooManyListings"/>,
    /// <see cref="ShopRejectReason.InvalidQuantity"/> (quantidade menor que 1
    /// ou entrada nula), <see cref="ShopRejectReason.InvalidPrice"/>,
    /// <see cref="ShopRejectReason.TotalTooHigh"/>,
    /// <see cref="ShopRejectReason.ItemNotTradable"/> (inexistente, de missão
    /// ou o ouro), <see cref="ShopRejectReason.DuplicateItem"/>, e por fim
    /// <see cref="ShopRejectReason.NotEnough"/> (venda: o inventário tem menos
    /// do item que o listado) ou <see cref="ShopRejectReason.NotEnoughGold"/>
    /// (compra: o ouro do inventário não cobre a soma dos totais).
    /// </summary>
    /// <param name="kind">Tipo da loja.</param>
    /// <param name="listings">Entradas como vieram.</param>
    /// <param name="inventory">Inventário do dono.</param>
    /// <param name="gameData">Dados do jogo: os itens.</param>
    /// <returns><c>null</c> no sucesso; senão, o motivo.</returns>
    public static ShopRejectReason? ValidateListings(
        PlayerShopKind kind,
        IReadOnlyList<ShopListing>? listings,
        Inventory inventory,
        GameData gameData)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(gameData);

        if (!IsValidKind(kind))
        {
            return ShopRejectReason.InvalidKind;
        }

        if (listings is null || listings.Count == 0)
        {
            return ShopRejectReason.NoListings;
        }

        if (listings.Count > MaxListings)
        {
            return ShopRejectReason.TooManyListings;
        }

        if (listings.Any(l => l is null || l.Quantity < 1))
        {
            return ShopRejectReason.InvalidQuantity;
        }

        if (listings.Any(l => l.UnitPrice < MinUnitPrice || l.UnitPrice > MaxUnitPrice))
        {
            return ShopRejectReason.InvalidPrice;
        }

        if (listings.Any(l => Total(l.UnitPrice, l.Quantity) > MaxListingTotal))
        {
            return ShopRejectReason.TotalTooHigh;
        }

        if (listings.Any(l => !gameData.TryGetItem(l.ItemId, out var item) || !IsListable(item)))
        {
            return ShopRejectReason.ItemNotTradable;
        }

        if (listings.Select(l => l.ItemId).Distinct(StringComparer.Ordinal).Count() != listings.Count)
        {
            return ShopRejectReason.DuplicateItem;
        }

        if (kind == PlayerShopKind.Sell)
        {
            return listings.Any(l => inventory.CountOf(l.ItemId) < l.Quantity) ? ShopRejectReason.NotEnough : null;
        }

        var needed = listings.Sum(l => Total(l.UnitPrice, l.Quantity));
        return inventory.CountOf(EconomyRules.GoldItemId) < needed ? ShopRejectReason.NotEnoughGold : null;
    }
}
