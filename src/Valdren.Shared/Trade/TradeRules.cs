using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Trade;

/// <summary>
/// Regras puras da troca direta entre jogadores (ver
/// <c>docs/tecnico/2026-12-04-troca-entre-jogadores.md</c>): alcance, prazo
/// do pedido, tamanho da oferta, o que pode ser trocado e a validação da
/// oferta contra o inventário. Sem relógio, rede nem banco.
/// </summary>
public static class TradeRules
{
    /// <summary>
    /// Distância máxima (Chebyshev, em tiles, na mesma zona) para pedir e
    /// manter a troca aberta. PROVISÓRIO: ver
    /// <c>docs/design/2026-12-04-valores-provisorios-troca.md</c>.
    /// </summary>
    public const int RangeTiles = 5;

    /// <summary>Máximo de entradas distintas (por id de item) numa oferta. PROVISÓRIO.</summary>
    public const int MaxOfferEntries = 10;

    /// <summary>Tempo até um pedido de troca sem resposta expirar. PROVISÓRIO (igual ao convite de grupo).</summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Diz se o item pode entrar numa troca: todo item que não é de missão
    /// (equipamento, consumível e o resto). Itens presos ao personagem, quando
    /// existirem, entram nesta regra.
    /// </summary>
    public static bool IsTradable(ItemData item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Type != ItemType.Quest;
    }

    /// <summary>
    /// Normaliza a oferta: junta as entradas do mesmo id (somando as
    /// quantidades) e ordena pelo id, em ordem ordinal.
    /// </summary>
    /// <param name="items">Entradas como vieram; nulo é oferta vazia.</param>
    /// <param name="normalized">A oferta normalizada; vazia quando recusada.</param>
    /// <returns>
    /// <c>null</c> no sucesso; <see cref="TradeRejectReason.InvalidQuantity"/>
    /// se alguma entrada é nula, tem id nulo ou quantidade menor que 1 (ou a
    /// soma estoura).
    /// </returns>
    public static TradeRejectReason? NormalizeOffer(
        IReadOnlyList<TradeOfferItem>? items, out TradeOfferItem[] normalized)
    {
        normalized = [];
        if (items is null || items.Count == 0)
        {
            return null;
        }

        var totals = new SortedDictionary<string, long>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (item is null || item.ItemId is null || item.Quantity < 1)
            {
                return TradeRejectReason.InvalidQuantity;
            }

            totals.TryGetValue(item.ItemId, out var current);
            totals[item.ItemId] = current + item.Quantity;
        }

        if (totals.Values.Any(total => total > int.MaxValue))
        {
            return TradeRejectReason.InvalidQuantity;
        }

        normalized = totals.Select(pair => new TradeOfferItem(pair.Key, (int)pair.Value)).ToArray();
        return null;
    }

    /// <summary>
    /// Valida a oferta (já normalizada ou não) contra o inventário de quem
    /// oferece. Recusas, nesta ordem: <see cref="TradeRejectReason.InvalidQuantity"/>
    /// (quantidade menor que 1), <see cref="TradeRejectReason.ItemNotTradable"/>
    /// (item inexistente ou de missão), <see cref="TradeRejectReason.OfferTooLarge"/>
    /// (mais de <see cref="MaxOfferEntries"/> entradas distintas) e
    /// <see cref="TradeRejectReason.NotEnough"/> (o inventário tem menos que o
    /// oferecido). Só o inventário conta: o equipamento vestido fica fora.
    /// </summary>
    /// <param name="items">Oferta.</param>
    /// <param name="inventory">Inventário de quem oferece.</param>
    /// <param name="gameData">Dados do jogo: os itens.</param>
    /// <param name="normalized">A oferta normalizada, no sucesso; vazia na recusa.</param>
    /// <returns><c>null</c> no sucesso; senão, o motivo.</returns>
    public static TradeRejectReason? ValidateOffer(
        IReadOnlyList<TradeOfferItem>? items,
        Inventory inventory,
        GameData gameData,
        out TradeOfferItem[] normalized)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(gameData);

        if (NormalizeOffer(items, out var merged) is { } invalid)
        {
            normalized = [];
            return invalid;
        }

        foreach (var entry in merged)
        {
            if (!gameData.TryGetItem(entry.ItemId, out var item) || !IsTradable(item))
            {
                normalized = [];
                return TradeRejectReason.ItemNotTradable;
            }
        }

        if (merged.Length > MaxOfferEntries)
        {
            normalized = [];
            return TradeRejectReason.OfferTooLarge;
        }

        foreach (var entry in merged)
        {
            if (inventory.CountOf(entry.ItemId) < entry.Quantity)
            {
                normalized = [];
                return TradeRejectReason.NotEnough;
            }
        }

        normalized = merged;
        return null;
    }
}
