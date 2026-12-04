using Valdren.Shared.Messages;

namespace Valdren.Shared.Shops;

/// <summary>
/// Espelho das lojas de jogador no cliente (ver
/// <c>docs/tecnico/2026-12-04-lojas-de-jogador.md</c>): a montagem da
/// própria loja, a loja vista (o último <see cref="ShopContents"/>) e as
/// placas por entidade, sempre como o servidor mandou. Monta os pedidos
/// (<see cref="ShopOpen"/> e <see cref="ShopDeal"/>) sem mudar o que veio do
/// servidor. Classe pura, sem Godot.
/// </summary>
public sealed class ClientShopState
{
    private readonly List<ShopListing> _setup = [];
    private readonly Dictionary<int, ShopSign> _signs = new();

    /// <summary>Tipo da loja em montagem.</summary>
    public PlayerShopKind SetupKind { get; private set; } = PlayerShopKind.Sell;

    /// <summary>Título da loja em montagem, como digitado.</summary>
    public string SetupTitle { get; private set; } = string.Empty;

    /// <summary>Entradas da loja em montagem, na ordem em que entraram.</summary>
    public IReadOnlyList<ShopListing> SetupListings => _setup;

    /// <summary>A loja vista (ou a própria), como o servidor mandou; <c>null</c> sem loja vista.</summary>
    public ShopContents? Viewed { get; private set; }

    /// <summary>Muda o tipo da loja em montagem.</summary>
    public void SetKind(PlayerShopKind kind) => SetupKind = kind;

    /// <summary>Muda o título da loja em montagem (nulo vira vazio).</summary>
    public void SetTitle(string? title) => SetupTitle = title ?? string.Empty;

    /// <summary>
    /// Acrescenta um item arrastado à montagem: a quantidade do espaço,
    /// somada à da entrada do mesmo item se já existe, limitada ao total do
    /// item no inventário conhecido. Item novo entra com preço 1, no fim.
    /// </summary>
    /// <param name="itemId">Id do item.</param>
    /// <param name="quantity">Quantidade do espaço arrastado.</param>
    /// <param name="inventoryTotal">Total do item no inventário conhecido.</param>
    /// <returns><c>true</c> se a montagem mudou.</returns>
    public bool AddItem(string? itemId, int quantity, int inventoryTotal)
    {
        if (string.IsNullOrEmpty(itemId) || quantity < 1 || inventoryTotal < 1)
        {
            return false;
        }

        var index = _setup.FindIndex(l => string.Equals(l.ItemId, itemId, StringComparison.Ordinal));
        if (index >= 0)
        {
            var current = _setup[index];
            var wanted = (int)Math.Min((long)current.Quantity + quantity, inventoryTotal);
            if (wanted <= current.Quantity)
            {
                return false;
            }

            _setup[index] = current with { Quantity = wanted };
            return true;
        }

        if (_setup.Count >= ShopRules.MaxListings)
        {
            return false;
        }

        _setup.Add(new ShopListing(itemId, Math.Min(quantity, inventoryTotal), ShopRules.MinUnitPrice));
        return true;
    }

    /// <summary>Muda a quantidade da entrada (mínimo 1).</summary>
    /// <returns><c>true</c> se a montagem mudou.</returns>
    public bool SetQuantity(int index, int quantity)
    {
        if (index < 0 || index >= _setup.Count || quantity < 1 || _setup[index].Quantity == quantity)
        {
            return false;
        }

        _setup[index] = _setup[index] with { Quantity = quantity };
        return true;
    }

    /// <summary>Muda o preço unitário da entrada (de <see cref="ShopRules.MinUnitPrice"/> a <see cref="ShopRules.MaxUnitPrice"/>).</summary>
    /// <returns><c>true</c> se a montagem mudou.</returns>
    public bool SetPrice(int index, int unitPrice)
    {
        if (index < 0
            || index >= _setup.Count
            || unitPrice < ShopRules.MinUnitPrice
            || unitPrice > ShopRules.MaxUnitPrice
            || _setup[index].UnitPrice == unitPrice)
        {
            return false;
        }

        _setup[index] = _setup[index] with { UnitPrice = unitPrice };
        return true;
    }

    /// <summary>Tira a entrada da montagem.</summary>
    /// <returns><c>true</c> se a montagem mudou.</returns>
    public bool RemoveAt(int index)
    {
        if (index < 0 || index >= _setup.Count)
        {
            return false;
        }

        _setup.RemoveAt(index);
        return true;
    }

    /// <summary>Monta o pedido de abertura com o tipo, o título e as entradas da montagem.</summary>
    /// <returns>O pedido; <c>null</c> sem entradas (o servidor confere o resto).</returns>
    public ShopOpen? BuildOpen() =>
        _setup.Count == 0 ? null : new ShopOpen(SetupKind, SetupTitle, _setup.ToArray());

    /// <summary>Aplica o conteúdo de uma loja mandado pelo servidor.</summary>
    public void ApplyContents(ShopContents contents)
    {
        ArgumentNullException.ThrowIfNull(contents);
        Viewed = contents;
    }

    /// <summary>
    /// Aplica a placa mandada pelo servidor: título vazio desliga a placa da
    /// entidade e, se ela é a dona da loja vista, fecha a loja vista.
    /// </summary>
    /// <returns><c>true</c> se a loja vista fechou por causa desta placa.</returns>
    public bool ApplySign(ShopSign sign)
    {
        ArgumentNullException.ThrowIfNull(sign);
        if (!string.IsNullOrEmpty(sign.Title))
        {
            _signs[sign.EntityId] = sign;
            return false;
        }

        _signs.Remove(sign.EntityId);
        if (Viewed is { } viewed && viewed.OwnerEntityId == sign.EntityId)
        {
            Viewed = null;
            return true;
        }

        return false;
    }

    /// <summary>Esquece a placa de uma entidade que saiu da visão (sem fechar a loja vista).</summary>
    public void ForgetEntity(int entityId) => _signs.Remove(entityId);

    /// <summary>Diz se a entidade tem placa de loja.</summary>
    public bool HasSign(int entityId) => _signs.ContainsKey(entityId);

    /// <summary>A placa da entidade; <c>null</c> sem placa.</summary>
    public ShopSign? SignOf(int entityId) => _signs.GetValueOrDefault(entityId);

    /// <summary>Fecha a loja vista (a janela fechou), sem mexer nas placas nem na montagem.</summary>
    public void CloseViewed() => Viewed = null;

    /// <summary>
    /// Monta o negócio com a loja vista: o id da loja, o índice, a quantidade
    /// e o preço vistos.
    /// </summary>
    /// <returns>O pedido; <c>null</c> sem loja vista, índice fora da lista ou quantidade menor que 1.</returns>
    public ShopDeal? BuildDeal(int index, int quantity)
    {
        if (Viewed is not { } viewed || index < 0 || index >= (viewed.Listings?.Length ?? 0) || quantity < 1)
        {
            return null;
        }

        var listing = viewed.Listings![index];
        return new ShopDeal(viewed.OwnerEntityId, viewed.ShopId, index, quantity, listing.UnitPrice);
    }

    /// <summary>Esquece a montagem.</summary>
    public void ClearSetup()
    {
        _setup.Clear();
        SetupKind = PlayerShopKind.Sell;
        SetupTitle = string.Empty;
    }

    /// <summary>Esquece tudo (volta ao login e troca de zona).</summary>
    public void Clear()
    {
        ClearSetup();
        _signs.Clear();
        Viewed = null;
    }
}
