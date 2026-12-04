using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Items;

/// <summary>
/// Espelho, no cliente, do inventário e do equipamento do próprio personagem,
/// montado só com as mensagens do servidor (<see cref="InventoryState"/>,
/// <see cref="InventorySlotChanged"/> e o <see cref="EntityAppearance"/> da
/// própria entidade). As telas leem daqui e nunca mudam o estado por conta
/// própria: todo gesto vira pedido ao servidor (<see cref="ItemActions"/>).
/// </summary>
public sealed class ClientItemState
{
    private InventorySlot[] _inventory = new InventorySlot[Inventory.SlotCount];
    private readonly string?[] _equipment = new string?[Equipment.SlotCount];

    /// <summary>Quantidade de espaços do inventário (a do último <see cref="InventoryState"/>; 30 antes dele).</summary>
    public int SlotCount => _inventory.Length;

    /// <summary>Conteúdo do espaço do inventário; vazio para espaço fora do intervalo.</summary>
    public InventorySlot SlotAt(int slot) =>
        slot >= 0 && slot < _inventory.Length ? _inventory[slot] : InventorySlot.Empty;

    /// <summary>Id do item no espaço de equipamento; <c>null</c> no espaço vazio ou fora do enum.</summary>
    public string? EquippedAt(EquipmentSlot slot) =>
        Equipment.IsValidSlot(slot) ? _equipment[(int)slot] : null;

    /// <summary>Os 8 ids do equipamento, na ordem de <see cref="EquipmentSlot"/>, com <c>null</c> no espaço vazio.</summary>
    public IReadOnlyList<string?> EquippedIds => _equipment;

    /// <summary>Troca o inventário inteiro pelo recebido. Entrada fora do intervalo ou vazia é ignorada.</summary>
    public void Apply(InventoryState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _inventory = new InventorySlot[Math.Max(0, state.SlotCount)];
        foreach (var entry in state.Slots ?? [])
        {
            if (entry is not null)
            {
                Set(entry.Slot, entry.ItemId, entry.Quantity);
            }
        }
    }

    /// <summary>Troca um espaço; <c>""</c> ou quantidade 0 esvazia. Espaço fora do intervalo é ignorado.</summary>
    public void Apply(InventorySlotChanged change)
    {
        ArgumentNullException.ThrowIfNull(change);
        Set(change.Slot, change.ItemId, change.Quantity);
    }

    /// <summary>
    /// Troca o equipamento pelos ids recebidos, na ordem de
    /// <see cref="EquipmentSlot"/>; <c>""</c> é espaço vazio. Com menos de 8
    /// ids, o resto fica vazio; ids além do oitavo são ignorados.
    /// </summary>
    public void SetEquipment(IReadOnlyList<string>? ids)
    {
        for (var i = 0; i < _equipment.Length; i++)
        {
            var id = ids is not null && i < ids.Count ? ids[i] : null;
            _equipment[i] = string.IsNullOrEmpty(id) ? null : id;
        }
    }

    /// <summary>Soma das pilhas do item no inventário; 0 para id nulo, vazio ou ausente.</summary>
    public int CountOf(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            return 0;
        }

        var total = 0;
        foreach (var slot in _inventory)
        {
            if (!slot.IsEmpty && string.Equals(slot.ItemId, itemId, StringComparison.Ordinal))
            {
                total += slot.Quantity;
            }
        }

        return total;
    }

    /// <summary>Se a mão secundária está bloqueada pela arma de duas mãos na principal.</summary>
    public bool IsOffHandBlocked(GameData? data) =>
        data is not null
        && data.TryGetItem(_equipment[(int)EquipmentSlot.MainHand], out var item)
        && item.Equipment is { TwoHanded: true };

    /// <summary>Volta ao estado inicial: 30 espaços vazios e nada equipado.</summary>
    public void Clear()
    {
        _inventory = new InventorySlot[Inventory.SlotCount];
        Array.Clear(_equipment);
    }

    private void Set(int slot, string? itemId, int quantity)
    {
        if (slot < 0 || slot >= _inventory.Length)
        {
            return;
        }

        _inventory[slot] = string.IsNullOrEmpty(itemId) || quantity <= 0
            ? InventorySlot.Empty
            : new InventorySlot(itemId, quantity);
    }
}
