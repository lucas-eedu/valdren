using Valdren.Shared.Messages;

namespace Valdren.Shared.Trade;

/// <summary>
/// Espelho da troca aberta no cliente (ver
/// <c>docs/tecnico/2026-12-04-troca-entre-jogadores.md</c>): o parceiro, a
/// revisão, as duas ofertas e as duas confirmações, sempre como o servidor
/// mandou. Monta os pedidos (<see cref="TradeSetOffer"/> e
/// <see cref="TradeConfirm"/>) sem mudar o estado: a tela só muda com o
/// <see cref="TradeState"/> do servidor. Classe pura, sem Godot.
/// </summary>
public sealed class ClientTradeState
{
    /// <summary>Se há troca aberta.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Id da entidade do parceiro; 0 sem troca.</summary>
    public int PartnerEntityId { get; private set; }

    /// <summary>Nome do parceiro; vazio sem troca.</summary>
    public string PartnerName { get; private set; } = string.Empty;

    /// <summary>Revisão do último <see cref="TradeState"/>; 0 sem troca.</summary>
    public int Revision { get; private set; }

    /// <summary>Oferta do próprio jogador, como o servidor mandou.</summary>
    public IReadOnlyList<TradeOfferItem> MyOffer { get; private set; } = [];

    /// <summary>Oferta do parceiro, como o servidor mandou.</summary>
    public IReadOnlyList<TradeOfferItem> PartnerOffer { get; private set; } = [];

    /// <summary>Se o próprio jogador confirmou a revisão atual.</summary>
    public bool MyConfirmed { get; private set; }

    /// <summary>Se o parceiro confirmou a revisão atual.</summary>
    public bool PartnerConfirmed { get; private set; }

    /// <summary>Abre a troca com o parceiro (<see cref="TradeOpened"/>), com ofertas vazias.</summary>
    public void Open(TradeOpened opened)
    {
        ArgumentNullException.ThrowIfNull(opened);

        Clear();
        IsOpen = true;
        PartnerEntityId = opened.PartnerEntityId;
        PartnerName = opened.PartnerName ?? string.Empty;
    }

    /// <summary>Aplica o estado mandado pelo servidor. Sem troca aberta: ignorado.</summary>
    public void Apply(TradeState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!IsOpen)
        {
            return;
        }

        Revision = state.Revision;
        MyOffer = (state.MyOffer ?? []).ToArray();
        PartnerOffer = (state.PartnerOffer ?? []).ToArray();
        MyConfirmed = state.MyConfirmed;
        PartnerConfirmed = state.PartnerConfirmed;
    }

    /// <summary>Fecha a troca e esquece tudo.</summary>
    public void Clear()
    {
        IsOpen = false;
        PartnerEntityId = 0;
        PartnerName = string.Empty;
        Revision = 0;
        MyOffer = [];
        PartnerOffer = [];
        MyConfirmed = false;
        PartnerConfirmed = false;
    }

    /// <summary>Quantidade do item na própria oferta atual.</summary>
    public int OfferedQuantity(string itemId) =>
        MyOffer.Where(o => string.Equals(o.ItemId, itemId, StringComparison.Ordinal)).Sum(o => o.Quantity);

    /// <summary>
    /// Monta a oferta nova com o item acrescentado: soma ao que já está
    /// oferecido, limitado ao total do item no inventário que o cliente
    /// conhece.
    /// </summary>
    /// <param name="itemId">Id do item.</param>
    /// <param name="quantity">Quantidade a acrescentar (a do espaço arrastado).</param>
    /// <param name="inventoryTotal">Total do item no inventário conhecido.</param>
    /// <returns>O pedido; <c>null</c> sem troca, com dados inválidos ou se a oferta não muda.</returns>
    public TradeSetOffer? WithItemAdded(string? itemId, int quantity, int inventoryTotal)
    {
        if (!IsOpen || string.IsNullOrEmpty(itemId) || quantity < 1 || inventoryTotal < 1)
        {
            return null;
        }

        var current = OfferedQuantity(itemId);
        var wanted = (int)Math.Min((long)current + quantity, inventoryTotal);
        if (wanted <= current)
        {
            return null;
        }

        var items = MyOffer
            .Where(o => !string.Equals(o.ItemId, itemId, StringComparison.Ordinal))
            .Append(new TradeOfferItem(itemId, wanted))
            .OrderBy(o => o.ItemId, StringComparer.Ordinal)
            .ToArray();
        return new TradeSetOffer(items);
    }

    /// <summary>Monta a oferta nova sem a entrada do item.</summary>
    /// <returns>O pedido; <c>null</c> sem troca ou se o item não está na oferta.</returns>
    public TradeSetOffer? WithItemRemoved(string? itemId)
    {
        if (!IsOpen || string.IsNullOrEmpty(itemId) || OfferedQuantity(itemId) == 0)
        {
            return null;
        }

        return new TradeSetOffer(MyOffer
            .Where(o => !string.Equals(o.ItemId, itemId, StringComparison.Ordinal))
            .ToArray());
    }

    /// <summary>Monta a confirmação com a revisão atual.</summary>
    /// <returns>O pedido; <c>null</c> sem troca ou se já confirmou esta revisão.</returns>
    public TradeConfirm? Confirm() => IsOpen && !MyConfirmed ? new TradeConfirm(Revision) : null;
}
