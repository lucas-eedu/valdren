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

/// <summary>Lado de <see cref="TradeExchange.TryApply"/> que falhou.</summary>
public enum ExchangeSide
{
    /// <summary>Nenhum (sucesso).</summary>
    None,

    /// <summary>O inventário A.</summary>
    A,

    /// <summary>O inventário B.</summary>
    B,
}

/// <summary>Resultado de <see cref="TradeExchange.TryApply"/>.</summary>
public sealed class ExchangeApplyResult
{
    private ExchangeApplyResult(
        bool success,
        ExchangeSide failedSide,
        InventoryRejectReason reason,
        IReadOnlyList<int> changedA,
        IReadOnlyList<int> changedB)
    {
        Success = success;
        FailedSide = failedSide;
        Reason = reason;
        ChangedSlotsA = changedA;
        ChangedSlotsB = changedB;
    }

    /// <summary>Se a troca foi aplicada aos dois inventários.</summary>
    public bool Success { get; }

    /// <summary>Lado que falhou; <see cref="ExchangeSide.None"/> no sucesso.</summary>
    public ExchangeSide FailedSide { get; }

    /// <summary>
    /// Motivo do inventário que falhou (<see cref="InventoryRejectReason.NotEnough"/>,
    /// <see cref="InventoryRejectReason.Full"/> e os outros de
    /// <see cref="Inventory.TryExchange"/>); <see cref="InventoryRejectReason.None"/> no sucesso.
    /// </summary>
    public InventoryRejectReason Reason { get; }

    /// <summary>Espaços mudados do inventário A, em ordem crescente; vazia na falha.</summary>
    public IReadOnlyList<int> ChangedSlotsA { get; }

    /// <summary>Espaços mudados do inventário B, em ordem crescente; vazia na falha.</summary>
    public IReadOnlyList<int> ChangedSlotsB { get; }

    internal static ExchangeApplyResult Completed(IReadOnlyList<int> changedA, IReadOnlyList<int> changedB) =>
        new(true, ExchangeSide.None, InventoryRejectReason.None, changedA, changedB);

    internal static ExchangeApplyResult Failed(ExchangeSide side, InventoryRejectReason reason) =>
        new(false, side, reason, [], []);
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

        var result = TryApply(a, fromA, fromB, b, fromB, fromA, gameData);
        return result.Success
            ? TradeExchangeResult.Completed(result.ChangedSlotsA, result.ChangedSlotsB)
            : TradeExchangeResult.Failed(ReasonOf(result.Reason));
    }

    /// <summary>
    /// Caminho geral da troca entre dois inventários: A tira
    /// <paramref name="removeA"/> e recebe <paramref name="addA"/>; B tira
    /// <paramref name="removeB"/> e recebe <paramref name="addB"/> (regra de
    /// <see cref="Inventory.TryExchange"/> em cada lado). A conta é feita
    /// primeiro em cópias, A antes de B; só com as duas aceitas o mesmo
    /// cálculo é aplicado às instâncias reais. Na falha, nenhum dos dois muda,
    /// e o resultado diz qual lado falhou e o motivo do inventário. Os dois
    /// lados não precisam ser simétricos (na loja de jogador quem recebe o
    /// ouro recebe o total menos a taxa).
    /// </summary>
    /// <param name="a">Inventário de A (instância real).</param>
    /// <param name="removeA">Itens e quantidades que saem de A.</param>
    /// <param name="addA">Itens e quantidades que entram em A.</param>
    /// <param name="b">Inventário de B (instância real), diferente de A.</param>
    /// <param name="removeB">Itens e quantidades que saem de B.</param>
    /// <param name="addB">Itens e quantidades que entram em B.</param>
    /// <param name="gameData">Dados do jogo: os itens e as pilhas máximas.</param>
    public static ExchangeApplyResult TryApply(
        Inventory a,
        IReadOnlyList<(string ItemId, int Quantity)> removeA,
        IReadOnlyList<(string ItemId, int Quantity)> addA,
        Inventory b,
        IReadOnlyList<(string ItemId, int Quantity)> removeB,
        IReadOnlyList<(string ItemId, int Quantity)> addB,
        GameData gameData)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(removeA);
        ArgumentNullException.ThrowIfNull(addA);
        ArgumentNullException.ThrowIfNull(b);
        ArgumentNullException.ThrowIfNull(removeB);
        ArgumentNullException.ThrowIfNull(addB);
        ArgumentNullException.ThrowIfNull(gameData);

        if (ReferenceEquals(a, b))
        {
            throw new ArgumentException("Os dois lados da troca precisam ser inventários diferentes.", nameof(b));
        }

        // Primeiro nas cópias: nada real muda até as duas passarem.
        if (!Inventory.TryFromEntries(a.ToEntries(), gameData, out var copyA, out _))
        {
            return ExchangeApplyResult.Failed(ExchangeSide.A, InventoryRejectReason.NotEnough);
        }

        if (!Inventory.TryFromEntries(b.ToEntries(), gameData, out var copyB, out _))
        {
            return ExchangeApplyResult.Failed(ExchangeSide.B, InventoryRejectReason.NotEnough);
        }

        var checkA = copyA.TryExchange(removeA, addA);
        if (!checkA.Success)
        {
            return ExchangeApplyResult.Failed(ExchangeSide.A, checkA.Reason);
        }

        var checkB = copyB.TryExchange(removeB, addB);
        if (!checkB.Success)
        {
            return ExchangeApplyResult.Failed(ExchangeSide.B, checkB.Reason);
        }

        // As cópias passaram: o mesmo cálculo nas instâncias reais dá o mesmo resultado.
        var changeA = a.TryExchange(removeA, addA);
        var changeB = b.TryExchange(removeB, addB);
        if (!changeA.Success || !changeB.Success)
        {
            // Não acontece (as cópias são idênticas); por segurança, nada fica pela metade.
            if (changeA.Success)
            {
                a.TryExchange(addA, removeA);
            }

            if (changeB.Success)
            {
                b.TryExchange(addB, removeB);
            }

            return ExchangeApplyResult.Failed(
                changeA.Success ? ExchangeSide.B : ExchangeSide.A, InventoryRejectReason.NotEnough);
        }

        return ExchangeApplyResult.Completed(changeA.ChangedSlots, changeB.ChangedSlots);
    }

    private static (string ItemId, int Quantity)[] ToPairs(IReadOnlyList<TradeOfferItem> offer) =>
        offer.Select(o => (o.ItemId, o.Quantity)).ToArray();

    private static TradeCloseReason ReasonOf(InventoryRejectReason reason) =>
        reason == InventoryRejectReason.Full ? TradeCloseReason.InventoryFull : TradeCloseReason.OfferUnavailable;
}
