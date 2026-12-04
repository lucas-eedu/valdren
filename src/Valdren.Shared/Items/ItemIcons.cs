using Valdren.Shared.Data;

namespace Valdren.Shared.Items;

/// <summary>
/// Chave do ícone de cada item nas telas de itens: o nome JSON do espaço
/// (<see cref="GameDataLoader.EquipmentSlotNames"/>) para equipamento,
/// <see cref="QuestKey"/> para item de missão, <see cref="ConsumableKey"/>
/// para consumível e <see cref="CurrencyKey"/> para moeda. O ícone é o arquivo
/// <c>client/assets/provisorio/icones/&lt;chave&gt;.png</c>, PROVISÓRIO, de
/// cor sólida, gerado por <c>tools/gerar-icones-provisorios.cs</c> (as cores
/// ficam no script).
/// </summary>
public static class ItemIcons
{
    /// <summary>Chave do ícone de item de missão.</summary>
    public const string QuestKey = "missao";

    /// <summary>Chave do ícone de consumível.</summary>
    public const string ConsumableKey = "consumivel";

    /// <summary>Chave do ícone de moeda (o ouro).</summary>
    public const string CurrencyKey = "moeda";

    /// <summary>
    /// Todas as chaves: os 8 espaços, na ordem de <see cref="EquipmentSlot"/>,
    /// a de missão, a de consumível e a de moeda.
    /// </summary>
    public static IReadOnlyList<string> AllKeys { get; } =
        [.. GameDataLoader.EquipmentSlotNames, QuestKey, ConsumableKey, CurrencyKey];

    /// <summary>Chave do ícone do item.</summary>
    public static string KeyFor(ItemData item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Type == ItemType.Consumable)
        {
            return ConsumableKey;
        }

        if (item.Type == ItemType.Currency)
        {
            return CurrencyKey;
        }

        return item.Type == ItemType.Equipment
            && item.Equipment is { } equipment
            && Equipment.IsValidSlot(equipment.Slot)
            ? GameDataLoader.EquipmentSlotNames[(int)equipment.Slot]
            : QuestKey;
    }
}
