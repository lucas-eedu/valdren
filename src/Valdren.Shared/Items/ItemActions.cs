using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Items;

/// <summary>Onde fica um espaço das telas de itens.</summary>
public enum ItemArea
{
    /// <summary>Um espaço do inventário (o índice é o espaço, 0 a 29).</summary>
    Inventory,

    /// <summary>Um espaço de equipamento (o índice é o valor de <see cref="EquipmentSlot"/>).</summary>
    Equipment,

    /// <summary>O fundo da janela de inventário, fora dos espaços (o índice não conta).</summary>
    InventoryBackground,
}

/// <summary>Um ponto das telas de itens: a área e o índice do espaço.</summary>
/// <param name="Area">Área.</param>
/// <param name="Index">Espaço do inventário ou valor de <see cref="EquipmentSlot"/>.</param>
public readonly record struct ItemSlotRef(ItemArea Area, int Index)
{
    /// <summary>Espaço do inventário.</summary>
    public static ItemSlotRef InInventory(int slot) => new(ItemArea.Inventory, slot);

    /// <summary>Espaço de equipamento.</summary>
    public static ItemSlotRef InEquipment(EquipmentSlot slot) => new(ItemArea.Equipment, (int)slot);

    /// <summary>Fundo da janela de inventário.</summary>
    public static ItemSlotRef InventoryBackground => new(ItemArea.InventoryBackground, -1);
}

/// <summary>
/// Qual pedido cada gesto das telas de itens envia ao servidor, ou
/// <c>null</c> quando nada é enviado. Nenhum gesto muda a tela: ela só muda
/// com a resposta do servidor (ver <c>docs/tecnico/telas-de-itens.md</c>).
/// </summary>
public static class ItemActions
{
    /// <summary>
    /// Clique duplo num espaço do inventário: equipamento vira
    /// <see cref="EquipItem"/> no espaço do item; consumível vira
    /// <see cref="UseItem"/> com o id do item; vazio, item de missão, moeda
    /// (o ouro) ou id desconhecido não envia nada.
    /// </summary>
    public static IClientMessage? InventoryDoubleClick(ClientItemState state, int slot, GameData? data)
    {
        ArgumentNullException.ThrowIfNull(state);
        var content = state.SlotAt(slot);
        if (content.IsEmpty
            || data is null
            || !data.TryGetItem(content.ItemId, out var item))
        {
            return null;
        }

        if (item.Type == ItemType.Consumable)
        {
            return new UseItem(item.Id);
        }

        if (item.Type != ItemType.Equipment || item.Equipment is not { } equipment)
        {
            return null;
        }

        return new EquipItem(slot, equipment.Slot);
    }

    /// <summary>Clique duplo num espaço de equipamento: ocupado vira <see cref="UnequipItem"/>; vazio não envia nada.</summary>
    public static IClientMessage? EquipmentDoubleClick(ClientItemState state, EquipmentSlot slot)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.EquippedAt(slot) is null ? null : new UnequipItem(slot);
    }

    /// <summary>
    /// Soltar o que foi arrastado de <paramref name="from"/> em
    /// <paramref name="to"/>: inventário para outro espaço do inventário vira
    /// <see cref="MoveInventoryItem"/>; inventário para um espaço de
    /// equipamento vira <see cref="EquipItem"/> (mesmo que o servidor vá
    /// recusar, para a recusa aparecer); equipamento para o inventário (espaço
    /// ou fundo) vira <see cref="UnequipItem"/>. Soltar no mesmo lugar, de
    /// equipamento para equipamento ou a partir do fundo não envia nada.
    /// </summary>
    public static IClientMessage? Drop(ItemSlotRef from, ItemSlotRef to) => (from.Area, to.Area) switch
    {
        (ItemArea.Inventory, ItemArea.Inventory) when from.Index != to.Index => new MoveInventoryItem(from.Index, to.Index),
        (ItemArea.Inventory, ItemArea.Equipment) => new EquipItem(from.Index, (EquipmentSlot)to.Index),
        (ItemArea.Equipment, ItemArea.Inventory or ItemArea.InventoryBackground) => new UnequipItem((EquipmentSlot)from.Index),
        _ => null,
    };
}
