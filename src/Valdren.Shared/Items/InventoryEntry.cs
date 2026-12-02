namespace Valdren.Shared.Items;

/// <summary>
/// Um espaço ocupado do inventário, como sai do banco e entra na cópia de
/// salvamento (ver <see cref="Inventory.TryFromEntries"/> e <see cref="Inventory.ToEntries"/>).
/// </summary>
/// <param name="Slot">Espaço (0 a <see cref="Inventory.SlotCount"/> − 1).</param>
/// <param name="ItemId">Id do item em <c>data/items.json</c>.</param>
/// <param name="Quantity">Quantidade (1 até a pilha máxima do item).</param>
public sealed record InventoryEntry(int Slot, string ItemId, int Quantity);
