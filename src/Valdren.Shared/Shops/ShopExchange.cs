using Valdren.Shared.Data;
using Valdren.Shared.Economy;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Trade;

namespace Valdren.Shared.Shops;

/// <summary>Resultado de <see cref="ShopExchange.TryExecute"/>.</summary>
public sealed class ShopExchangeResult
{
    private ShopExchangeResult(
        ShopRejectReason? failure,
        int total,
        int tax,
        IReadOnlyList<int> changedOwner,
        IReadOnlyList<int> changedCustomer)
    {
        Failure = failure;
        Total = total;
        Tax = tax;
        ChangedOwnerSlots = changedOwner;
        ChangedCustomerSlots = changedCustomer;
    }

    /// <summary>Se o negócio foi aplicado aos dois inventários.</summary>
    public bool Success => Failure is null;

    /// <summary>Motivo da falha; <c>null</c> no sucesso.</summary>
    public ShopRejectReason? Failure { get; }

    /// <summary>Preço × quantidade, em ouro (o que quem paga perdeu).</summary>
    public int Total { get; }

    /// <summary>Taxa descontada de quem recebeu o ouro (some do jogo).</summary>
    public int Tax { get; }

    /// <summary>Espaços mudados do inventário do dono, em ordem crescente; vazia na falha.</summary>
    public IReadOnlyList<int> ChangedOwnerSlots { get; }

    /// <summary>Espaços mudados do inventário do cliente, em ordem crescente; vazia na falha.</summary>
    public IReadOnlyList<int> ChangedCustomerSlots { get; }

    internal static ShopExchangeResult Completed(
        int total, int tax, IReadOnlyList<int> changedOwner, IReadOnlyList<int> changedCustomer) =>
        new(null, total, tax, changedOwner, changedCustomer);

    internal static ShopExchangeResult Failed(ShopRejectReason reason) => new(reason, 0, 0, [], []);
}

/// <summary>
/// Negócio atômico numa loja de jogador (ver
/// <c>docs/tecnico/2026-12-04-lojas-de-jogador.md</c>), entre o inventário do
/// dono e o do cliente: os dois mudam juntos ou nenhum muda, pelo caminho
/// geral <see cref="TradeExchange.TryApply"/>. Na loja de venda o dono
/// entrega o item e recebe o ouro; na de compra, o contrário. Quem paga perde
/// o total; quem entrega o item recebe o total menos a taxa
/// (<see cref="ShopRules.Tax"/>), que some. Classe pura; no servidor, uso
/// exclusivo da thread do ciclo.
/// </summary>
public static class ShopExchange
{
    /// <summary>
    /// Aplica o negócio. Falhas, nesta ordem, sem mudar nenhum dos dois:
    /// cliente sem o ouro (<see cref="ShopRejectReason.NotEnoughGold"/>),
    /// cliente sem o item na loja de compra (<see cref="ShopRejectReason.NotEnough"/>),
    /// dono sem o item ou sem o ouro (<see cref="ShopRejectReason.OwnerUnavailable"/>),
    /// inventário do cliente cheio (<see cref="ShopRejectReason.InventoryFull"/>)
    /// e inventário do dono cheio (<see cref="ShopRejectReason.OwnerInventoryFull"/>).
    /// Quantidade ou preço menor que 1: <see cref="ShopRejectReason.InvalidQuantity"/>
    /// ou <see cref="ShopRejectReason.InvalidPrice"/>; total acima de
    /// <see cref="ShopRules.MaxListingTotal"/>: <see cref="ShopRejectReason.TotalTooHigh"/>.
    /// </summary>
    /// <param name="kind">Tipo da loja.</param>
    /// <param name="owner">Inventário do dono (instância real).</param>
    /// <param name="customer">Inventário do cliente (instância real), diferente do dono.</param>
    /// <param name="itemId">Item negociado.</param>
    /// <param name="quantity">Quantidade.</param>
    /// <param name="unitPrice">Preço unitário em ouro.</param>
    /// <param name="gameData">Dados do jogo: os itens e as pilhas máximas.</param>
    public static ShopExchangeResult TryExecute(
        PlayerShopKind kind,
        Inventory owner,
        Inventory customer,
        string itemId,
        int quantity,
        int unitPrice,
        GameData gameData)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(itemId);
        ArgumentNullException.ThrowIfNull(gameData);

        if (!ShopRules.IsValidKind(kind))
        {
            return ShopExchangeResult.Failed(ShopRejectReason.InvalidKind);
        }

        if (quantity < 1)
        {
            return ShopExchangeResult.Failed(ShopRejectReason.InvalidQuantity);
        }

        if (unitPrice < ShopRules.MinUnitPrice)
        {
            return ShopExchangeResult.Failed(ShopRejectReason.InvalidPrice);
        }

        var total = ShopRules.Total(unitPrice, quantity);
        if (total > ShopRules.MaxListingTotal)
        {
            return ShopExchangeResult.Failed(ShopRejectReason.TotalTooHigh);
        }

        var tax = ShopRules.Tax(total);
        var received = total - tax;
        const string gold = EconomyRules.GoldItemId;

        // Quem paga e quem entrega o item, conferidos antes de mexer (cliente primeiro).
        var sell = kind == PlayerShopKind.Sell;
        if (sell)
        {
            if (customer.CountOf(gold) < total)
            {
                return ShopExchangeResult.Failed(ShopRejectReason.NotEnoughGold);
            }

            if (owner.CountOf(itemId) < quantity)
            {
                return ShopExchangeResult.Failed(ShopRejectReason.OwnerUnavailable);
            }
        }
        else
        {
            if (customer.CountOf(itemId) < quantity)
            {
                return ShopExchangeResult.Failed(ShopRejectReason.NotEnough);
            }

            if (owner.CountOf(gold) < total)
            {
                return ShopExchangeResult.Failed(ShopRejectReason.OwnerUnavailable);
            }
        }

        (string ItemId, int Quantity)[] item = [(itemId, quantity)];
        (string ItemId, int Quantity)[] paid = [(gold, (int)total)];
        (string ItemId, int Quantity)[] got = received > 0 ? [(gold, (int)received)] : [];

        // Cliente é o lado A (o inventário cheio dele vem antes do do dono).
        var result = sell
            ? TradeExchange.TryApply(customer, paid, item, owner, item, got, gameData)
            : TradeExchange.TryApply(customer, item, got, owner, paid, item, gameData);
        if (!result.Success)
        {
            return ShopExchangeResult.Failed(ReasonOf(sell, result.FailedSide, result.Reason));
        }

        return ShopExchangeResult.Completed((int)total, (int)tax, result.ChangedSlotsB, result.ChangedSlotsA);
    }

    private static ShopRejectReason ReasonOf(bool sell, ExchangeSide side, InventoryRejectReason reason)
    {
        var customer = side == ExchangeSide.A;
        return reason switch
        {
            InventoryRejectReason.Full => customer ? ShopRejectReason.InventoryFull : ShopRejectReason.OwnerInventoryFull,
            InventoryRejectReason.UnknownItem => ShopRejectReason.ItemNotTradable,
            InventoryRejectReason.InvalidQuantity => ShopRejectReason.InvalidQuantity,
            _ when !customer => ShopRejectReason.OwnerUnavailable,
            _ => sell ? ShopRejectReason.NotEnoughGold : ShopRejectReason.NotEnough,
        };
    }
}
