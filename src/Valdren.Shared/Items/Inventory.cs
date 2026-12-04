using System.Diagnostics.CodeAnalysis;
using Valdren.Shared.Data;

namespace Valdren.Shared.Items;

/// <summary>Um espaço do inventário: vazio, ou um item com a quantidade.</summary>
/// <param name="ItemId">Id do item; <c>null</c> no espaço vazio.</param>
/// <param name="Quantity">Quantidade; 0 no espaço vazio.</param>
public readonly record struct InventorySlot(string? ItemId, int Quantity)
{
    /// <summary>Espaço vazio.</summary>
    public static InventorySlot Empty => default;

    /// <summary>Se o espaço está vazio.</summary>
    [MemberNotNullWhen(false, nameof(ItemId))]
    public bool IsEmpty => ItemId is null;
}

/// <summary>Motivo da recusa de uma operação do inventário.</summary>
public enum InventoryRejectReason
{
    /// <summary>Sem recusa (a operação deu certo).</summary>
    None,

    /// <summary>Item que não existe em <c>data/items.json</c>.</summary>
    UnknownItem,

    /// <summary>Quantidade menor que 1.</summary>
    InvalidQuantity,

    /// <summary>A quantidade inteira não cabe no inventário.</summary>
    Full,

    /// <summary>O inventário tem menos do item que a quantidade pedida.</summary>
    NotEnough,

    /// <summary>Espaço fora de 0 a <see cref="Inventory.SlotCount"/> − 1.</summary>
    InvalidSlot,

    /// <summary>Espaço de origem vazio.</summary>
    EmptySource,

    /// <summary>Origem igual ao destino.</summary>
    SameSlot,
}

/// <summary>Resultado de uma operação do inventário.</summary>
public sealed class InventoryChange
{
    private InventoryChange(bool success, InventoryRejectReason reason, IReadOnlyList<int> changedSlots)
    {
        Success = success;
        Reason = reason;
        ChangedSlots = changedSlots;
    }

    /// <summary>Se a operação deu certo.</summary>
    public bool Success { get; }

    /// <summary>Motivo da recusa; <see cref="InventoryRejectReason.None"/> no sucesso.</summary>
    public InventoryRejectReason Reason { get; }

    /// <summary>Espaços cujo conteúdo mudou, em ordem crescente; vazia na recusa.</summary>
    public IReadOnlyList<int> ChangedSlots { get; }

    internal static InventoryChange Accepted(IEnumerable<int> changedSlots) =>
        new(true, InventoryRejectReason.None, changedSlots.Distinct().Order().ToArray());

    internal static InventoryChange Rejected(InventoryRejectReason reason) => new(false, reason, []);
}

/// <summary>
/// Inventário de um personagem (ver <c>docs/tecnico/inventario.md</c>):
/// <see cref="SlotCount"/> espaços, cada um vazio ou com um item e uma
/// quantidade de 1 até a pilha máxima do item. Classe pura, sem rede nem
/// banco; no servidor, uso exclusivo da thread do ciclo. Toda operação
/// recusada deixa o inventário exatamente como estava.
/// </summary>
public sealed class Inventory
{
    /// <summary>
    /// Quantidade de espaços. PROVISÓRIO: fixado na issue 5.1 (ver
    /// <c>docs/design/2026-12-02-valores-provisorios-itens.md</c>).
    /// </summary>
    public const int SlotCount = 30;

    private readonly GameData _gameData;
    private readonly InventorySlot[] _slots = new InventorySlot[SlotCount];

    /// <summary>Cria um inventário vazio.</summary>
    /// <param name="gameData">Dados do jogo: os itens e as pilhas máximas.</param>
    public Inventory(GameData gameData)
    {
        ArgumentNullException.ThrowIfNull(gameData);
        _gameData = gameData;
    }

    /// <summary>Conteúdo do espaço.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Espaço fora do intervalo.</exception>
    public InventorySlot this[int slot]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(slot);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(slot, SlotCount);
            return _slots[slot];
        }
    }

    /// <summary>
    /// Troca o conteúdo de um espaço sem conferir nada. Só para o
    /// <see cref="Equipment"/>, que já validou a operação inteira antes de
    /// mudar qualquer espaço.
    /// </summary>
    internal void SetSlot(int slot, InventorySlot content) => _slots[slot] = content;

    /// <summary>Primeiro espaço vazio, na ordem; -1 se o inventário está cheio.</summary>
    /// <param name="except">Espaço que não conta como vazio (-1 para nenhum).</param>
    internal int FirstEmptySlot(int except = -1)
    {
        for (var i = 0; i < SlotCount; i++)
        {
            if (i != except && _slots[i].IsEmpty)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Tira a pilha inteira do espaço (a queda do item na morte com karma, ver
    /// <c>docs/tecnico/pvp.md</c>). Espaço fora do intervalo ou vazio: nada muda.
    /// </summary>
    /// <param name="slot">Espaço.</param>
    /// <param name="taken">O conteúdo tirado, no sucesso; vazio na recusa.</param>
    /// <returns><c>false</c> se o espaço não existe ou está vazio.</returns>
    public bool TryTakeSlot(int slot, out InventorySlot taken)
    {
        if (!IsValidSlot(slot) || _slots[slot].IsEmpty)
        {
            taken = InventorySlot.Empty;
            return false;
        }

        taken = _slots[slot];
        _slots[slot] = InventorySlot.Empty;
        return true;
    }

    /// <summary>Diz se o número é um espaço válido (0 a <see cref="SlotCount"/> − 1).</summary>
    public static bool IsValidSlot(int slot) => slot is >= 0 and < SlotCount;

    /// <summary>Quantidade total do item somando todos os espaços.</summary>
    public int CountOf(string itemId)
    {
        var total = 0;
        foreach (var slot in _slots)
        {
            if (string.Equals(slot.ItemId, itemId, StringComparison.Ordinal))
            {
                total += slot.Quantity;
            }
        }

        return total;
    }

    /// <summary>
    /// Dá a quantidade do item: primeiro completa as pilhas do mesmo item, na
    /// ordem dos espaços; depois ocupa os espaços vazios, na ordem, com pilhas
    /// de até a pilha máxima. Se a quantidade inteira não cabe, recusa sem
    /// mudar nada.
    /// </summary>
    public InventoryChange TryAdd(string? itemId, int quantity)
    {
        if (quantity < 1)
        {
            return InventoryChange.Rejected(InventoryRejectReason.InvalidQuantity);
        }

        if (!_gameData.TryGetItem(itemId, out var item))
        {
            return InventoryChange.Rejected(InventoryRejectReason.UnknownItem);
        }

        long room = 0;
        foreach (var slot in _slots)
        {
            if (slot.IsEmpty)
            {
                room += item.MaxStack;
            }
            else if (string.Equals(slot.ItemId, item.Id, StringComparison.Ordinal))
            {
                room += Math.Max(0, item.MaxStack - slot.Quantity);
            }
        }

        if (room < quantity)
        {
            return InventoryChange.Rejected(InventoryRejectReason.Full);
        }

        var changed = new List<int>();
        var left = quantity;
        for (var i = 0; i < SlotCount && left > 0; i++)
        {
            var slot = _slots[i];
            if (!slot.IsEmpty && string.Equals(slot.ItemId, item.Id, StringComparison.Ordinal) && slot.Quantity < item.MaxStack)
            {
                var put = Math.Min(left, item.MaxStack - slot.Quantity);
                _slots[i] = slot with { Quantity = slot.Quantity + put };
                left -= put;
                changed.Add(i);
            }
        }

        for (var i = 0; i < SlotCount && left > 0; i++)
        {
            if (_slots[i].IsEmpty)
            {
                var put = Math.Min(left, item.MaxStack);
                _slots[i] = new InventorySlot(item.Id, put);
                left -= put;
                changed.Add(i);
            }
        }

        return InventoryChange.Accepted(changed);
    }

    /// <summary>
    /// Tira a quantidade do item, dos espaços do item do último para o
    /// primeiro, esvaziando os que chegam a 0. Se o inventário tem menos que
    /// a quantidade, recusa sem mudar nada.
    /// </summary>
    public InventoryChange TryRemove(string? itemId, int quantity)
    {
        if (quantity < 1)
        {
            return InventoryChange.Rejected(InventoryRejectReason.InvalidQuantity);
        }

        if (itemId is null || CountOf(itemId) < quantity)
        {
            return InventoryChange.Rejected(InventoryRejectReason.NotEnough);
        }

        var changed = new List<int>();
        var left = quantity;
        for (var i = SlotCount - 1; i >= 0 && left > 0; i--)
        {
            var slot = _slots[i];
            if (!string.Equals(slot.ItemId, itemId, StringComparison.Ordinal))
            {
                continue;
            }

            var take = Math.Min(left, slot.Quantity);
            _slots[i] = slot.Quantity == take ? InventorySlot.Empty : slot with { Quantity = slot.Quantity - take };
            left -= take;
            changed.Add(i);
        }

        return InventoryChange.Accepted(changed);
    }

    /// <summary>
    /// Troca atômica: aplica as retiradas (regra de <see cref="TryRemove"/>),
    /// na ordem, e depois as adições (regra de <see cref="TryAdd"/>), na
    /// ordem, sobre o estado atual; o espaço liberado pelas retiradas conta
    /// para as adições. Se qualquer passo falha, o inventário volta
    /// exatamente ao que era e a recusa traz o motivo do passo
    /// (<see cref="InventoryRejectReason.NotEnough"/>,
    /// <see cref="InventoryRejectReason.Full"/>,
    /// <see cref="InventoryRejectReason.UnknownItem"/> ou
    /// <see cref="InventoryRejectReason.InvalidQuantity"/>). No sucesso,
    /// <see cref="InventoryChange.ChangedSlots"/> traz os espaços cujo
    /// conteúdo final difere do inicial. Listas vazias: sucesso sem mudança.
    /// </summary>
    /// <param name="remove">Itens e quantidades a tirar.</param>
    /// <param name="add">Itens e quantidades a dar.</param>
    public InventoryChange TryExchange(
        IReadOnlyList<(string ItemId, int Quantity)> remove,
        IReadOnlyList<(string ItemId, int Quantity)> add)
    {
        ArgumentNullException.ThrowIfNull(remove);
        ArgumentNullException.ThrowIfNull(add);

        var before = (InventorySlot[])_slots.Clone();
        foreach (var (itemId, quantity) in remove)
        {
            var change = TryRemove(itemId, quantity);
            if (!change.Success)
            {
                return Restore(before, change.Reason);
            }
        }

        foreach (var (itemId, quantity) in add)
        {
            var change = TryAdd(itemId, quantity);
            if (!change.Success)
            {
                return Restore(before, change.Reason);
            }
        }

        var changed = new List<int>();
        for (var i = 0; i < SlotCount; i++)
        {
            if (_slots[i] != before[i])
            {
                changed.Add(i);
            }
        }

        return InventoryChange.Accepted(changed);
    }

    private InventoryChange Restore(InventorySlot[] before, InventoryRejectReason reason)
    {
        Array.Copy(before, _slots, SlotCount);
        return InventoryChange.Rejected(reason);
    }

    /// <summary>
    /// Move o conteúdo de um espaço para outro. Destino vazio: o conteúdo
    /// passa para lá. Destino com o mesmo item empilhável e espaço na pilha:
    /// junta até a pilha máxima e o que sobra fica na origem. Destino com
    /// outro item, com o mesmo item não empilhável ou com a pilha cheia:
    /// troca os dois espaços. Espaço fora do intervalo, origem vazia ou
    /// origem igual ao destino: recusa sem mudar nada.
    /// </summary>
    public InventoryChange TryMove(int fromSlot, int toSlot)
    {
        if (!IsValidSlot(fromSlot) || !IsValidSlot(toSlot))
        {
            return InventoryChange.Rejected(InventoryRejectReason.InvalidSlot);
        }

        if (fromSlot == toSlot)
        {
            return InventoryChange.Rejected(InventoryRejectReason.SameSlot);
        }

        var source = _slots[fromSlot];
        if (source.IsEmpty)
        {
            return InventoryChange.Rejected(InventoryRejectReason.EmptySource);
        }

        var target = _slots[toSlot];
        if (!target.IsEmpty
            && string.Equals(source.ItemId, target.ItemId, StringComparison.Ordinal)
            && _gameData.TryGetItem(source.ItemId, out var item)
            && item.Stackable
            && target.Quantity < item.MaxStack)
        {
            var moved = Math.Min(source.Quantity, item.MaxStack - target.Quantity);
            _slots[toSlot] = target with { Quantity = target.Quantity + moved };
            _slots[fromSlot] = source.Quantity == moved
                ? InventorySlot.Empty
                : source with { Quantity = source.Quantity - moved };
        }
        else
        {
            _slots[toSlot] = source;
            _slots[fromSlot] = target;
        }

        var changed = new List<int>(2);
        if (_slots[fromSlot] != source)
        {
            changed.Add(fromSlot);
        }

        if (_slots[toSlot] != target)
        {
            changed.Add(toSlot);
        }

        return InventoryChange.Accepted(changed);
    }

    /// <summary>Só os espaços ocupados, em ordem de espaço.</summary>
    public InventoryEntry[] ToEntries()
    {
        var entries = new List<InventoryEntry>();
        for (var i = 0; i < SlotCount; i++)
        {
            var slot = _slots[i];
            if (!slot.IsEmpty)
            {
                entries.Add(new InventoryEntry(i, slot.ItemId, slot.Quantity));
            }
        }

        return entries.ToArray();
    }

    /// <summary>
    /// Monta o inventário a partir das entradas salvas, conferindo cada uma
    /// contra os dados do jogo. Nunca descarta entrada inválida: recusa o
    /// conjunto inteiro com o primeiro problema.
    /// </summary>
    /// <param name="entries">Entradas salvas.</param>
    /// <param name="gameData">Dados do jogo.</param>
    /// <param name="inventory">O inventário montado, no sucesso.</param>
    /// <param name="problem">O problema encontrado, na recusa.</param>
    /// <returns><c>false</c> para item inexistente, espaço fora do intervalo, espaço repetido ou quantidade fora de 1 até a pilha máxima.</returns>
    public static bool TryFromEntries(
        IEnumerable<InventoryEntry> entries,
        GameData gameData,
        [NotNullWhen(true)] out Inventory? inventory,
        [NotNullWhen(false)] out string? problem)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(gameData);

        var result = new Inventory(gameData);
        foreach (var entry in entries)
        {
            if (entry is null)
            {
                inventory = null;
                problem = "entrada nula";
                return false;
            }

            if (!IsValidSlot(entry.Slot))
            {
                inventory = null;
                problem = $"espaço {entry.Slot} fora do intervalo 0 a {SlotCount - 1}";
                return false;
            }

            if (!result._slots[entry.Slot].IsEmpty)
            {
                inventory = null;
                problem = $"espaço {entry.Slot} repetido";
                return false;
            }

            if (!gameData.TryGetItem(entry.ItemId, out var item))
            {
                inventory = null;
                problem = $"item '{entry.ItemId}' no espaço {entry.Slot} não existe em items.json";
                return false;
            }

            if (entry.Quantity < 1 || entry.Quantity > item.MaxStack)
            {
                inventory = null;
                problem = $"quantidade {entry.Quantity} do item '{item.Id}' no espaço {entry.Slot} fora de 1 a {item.MaxStack}";
                return false;
            }

            result._slots[entry.Slot] = new InventorySlot(item.Id, entry.Quantity);
        }

        inventory = result;
        problem = null;
        return true;
    }
}
