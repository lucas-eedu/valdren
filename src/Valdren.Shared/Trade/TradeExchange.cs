using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Trade;

/// <summary>Resultado de <see cref="TradeExchange.TryExecute"/>.</summary>
public sealed class TradeExchangeResult
{
    private TradeExchangeResult(
        bool success, TradeCloseReason failure, IReadOnlyList<int> changedA, IReadOnlyList<int> changedB)
    {
        Success = success;
        Failure = failure;
        ChangedSlotsA = changedA;
        ChangedSlotsB = changedB;
    }

    /// <summary>Se a troca foi aplicada aos dois inventários.</summary>
    public bool Success { get; }

    /// <summary>
    /// Motivo da falha (<see cref="TradeCloseReason.InventoryFull"/> ou
    /// <see cref="TradeCloseReason.OfferUnavailable"/>);
    /// <see cref="TradeCloseReason.Completed"/> no sucesso.
    /// </summary>
    public TradeCloseReason Failure { get; }

    /// <summary>Espaços mudados do inventário A, em ordem crescente; vazia na falha.</summary>
    public IReadOnlyList<int> ChangedSlotsA { get; }

    /// <summary>Espaços mudados do inventário B, em ordem crescente; vazia na falha.</summary>
    public IReadOnlyList<int> ChangedSlotsB { get; }

    internal static TradeExchangeResult Completed(IReadOnlyList<int> changedA, IReadOnlyList<int> changedB) =>
        new(true, TradeCloseReason.Completed, changedA, changedB);

    internal static TradeExchangeResult Failed(TradeCloseReason reason) => new(false, reason, [], []);
}

/// <summary>
/// Troca atômica entre dois inventários: os dois mudam juntos ou nenhum muda.
/// A conta é feita primeiro em cópias; só com as duas cópias aceitas o mesmo
/// <see cref="Inventory.TryExchange"/> é aplicado às instâncias reais, sem
/// trocar a instância (a zona e o personagem em jogo compartilham a mesma).
/// Classe pura; no servidor, uso exclusivo da thread do ciclo.
/// </summary>
public static class TradeExchange
{
    /// <summary>
    /// Aplica a troca: A tira a própria oferta e recebe a de B; B tira a
    /// própria oferta e recebe a de A. Falta de item em qualquer lado:
    /// <see cref="TradeCloseReason.OfferUnavailable"/>; o que entra não cabe:
    /// <see cref="TradeCloseReason.InventoryFull"/>. Na falha, nenhum dos
    /// dois muda.
    /// </summary>
    /// <param name="a">Inventário de A (instância real).</param>
    /// <param name="offerA">Oferta de A.</param>
    /// <param name="b">Inventário de B (instância real).</param>
    /// <param name="offerB">Oferta de B.</param>
    /// <param name="gameData">Dados do jogo: os itens e as pilhas máximas.</param>
    public static TradeExchangeResult TryExecute(
        Inventory a,
        IReadOnlyList<TradeOfferItem> offerA,
        Inventory b,
        IReadOnlyList<TradeOfferItem> offerB,
        GameData gameData)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(offerA);
        ArgumentNullException.ThrowIfNull(b);
        ArgumentNullException.ThrowIfNull(offerB);
        ArgumentNullException.ThrowIfNull(gameData);

        if (ReferenceEquals(a, b))
        {
            throw new ArgumentException("Os dois lados da troca precisam ser inventários diferentes.", nameof(b));
        }

        var fromA = ToPairs(offerA);
        var fromB = ToPairs(offerB);

        // Primeiro nas cópias: nada real muda até as duas passarem.
        if (!Inventory.TryFromEntries(a.ToEntries(), gameData, out var copyA, out _)
            || !Inventory.TryFromEntries(b.ToEntries(), gameData, out var copyB, out _))
        {
            return TradeExchangeResult.Failed(TradeCloseReason.OfferUnavailable);
        }

        var checkA = copyA.TryExchange(fromA, fromB);
        if (!checkA.Success)
        {
            return TradeExchangeResult.Failed(ReasonOf(checkA.Reason));
        }

        var checkB = copyB.TryExchange(fromB, fromA);
        if (!checkB.Success)
        {
            return TradeExchangeResult.Failed(ReasonOf(checkB.Reason));
        }

        // As cópias passaram: o mesmo cálculo nas instâncias reais dá o mesmo resultado.
        var changeA = a.TryExchange(fromA, fromB);
        var changeB = b.TryExchange(fromB, fromA);
        if (!changeA.Success || !changeB.Success)
        {
            // Não acontece (as cópias são idênticas); por segurança, nada fica pela metade.
            if (changeA.Success)
            {
                a.TryExchange(fromB, fromA);
            }

            if (changeB.Success)
            {
                b.TryExchange(fromA, fromB);
            }

            return TradeExchangeResult.Failed(TradeCloseReason.OfferUnavailable);
        }

        return TradeExchangeResult.Completed(changeA.ChangedSlots, changeB.ChangedSlots);
    }

    private static (string ItemId, int Quantity)[] ToPairs(IReadOnlyList<TradeOfferItem> offer) =>
        offer.Select(o => (o.ItemId, o.Quantity)).ToArray();

    private static TradeCloseReason ReasonOf(InventoryRejectReason reason) =>
        reason == InventoryRejectReason.Full ? TradeCloseReason.InventoryFull : TradeCloseReason.OfferUnavailable;
}
