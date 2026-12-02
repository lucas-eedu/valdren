using Valdren.Shared.Data;

namespace Valdren.Shared.Items;

/// <summary>
/// Chave do ícone de cada item nas telas de itens: o nome JSON do espaço
/// (<see cref="GameDataLoader.EquipmentSlotNames"/>) para equipamento e
/// <see cref="QuestKey"/> para item de missão. O ícone é o arquivo
/// <c>client/assets/provisorio/icones/&lt;chave&gt;.png</c>, PROVISÓRIO, de
/// cor sólida, gerado por <c>tools/gerar-icones-provisorios.cs</c> (as cores
/// ficam no script).
/// </summary>
public static class ItemIcons
{
    /// <summary>Chave do ícone de item de missão.</summary>
    public const string QuestKey = "missao";

    /// <summary>Todas as chaves: os 8 espaços, na ordem de <see cref="EquipmentSlot"/>, e a de missão.</summary>
    public static IReadOnlyList<string> AllKeys { get; } = [.. GameDataLoader.EquipmentSlotNames, QuestKey];

    /// <summary>Chave do ícone do item.</summary>
    public static string KeyFor(ItemData item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Type == ItemType.Equipment
            && item.Equipment is { } equipment
            && Equipment.IsValidSlot(equipment.Slot)
            ? GameDataLoader.EquipmentSlotNames[(int)equipment.Slot]
            : QuestKey;
    }
}
