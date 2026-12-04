using Valdren.Shared.Data;

namespace Valdren.Shared.Items;

/// <summary>
/// Um espaço ocupado do equipamento, como sai do banco e entra na cópia de
/// salvamento (ver <see cref="Equipment.TryFromEntries"/> e <see cref="Equipment.ToEntries"/>).
/// </summary>
/// <param name="Slot">Espaço de equipamento.</param>
/// <param name="ItemId">Id do item em <c>data/items.json</c>.</param>
public sealed record EquipmentEntry(EquipmentSlot Slot, string ItemId);
