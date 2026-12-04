using System.Globalization;
using Valdren.Shared.Data;

namespace Valdren.Shared.Items;

/// <summary>
/// Texto da dica de um item nas telas de inventário e equipamento, uma
/// informação por linha (separadas por <c>\n</c>). Formato PROVISÓRIO (ver
/// <c>docs/design/2026-12-02-valores-provisorios-telas-de-itens.md</c>):
/// nome; tipo e espaço (com "duas mãos"); nível exigido; classes; um bônus por
/// linha; quantidade só em item empilhável; e o aviso quando o personagem não
/// pode usar o item.
/// </summary>
public static class ItemTooltip
{
    /// <summary>PROVISÓRIO: tipo de item de missão.</summary>
    public const string QuestType = "Item de missão";

    /// <summary>PROVISÓRIO: tipo de consumível.</summary>
    public const string ConsumableType = "Consumível";

    /// <summary>
    /// PROVISÓRIO: tipo de moeda (o ouro). Ver
    /// <c>docs/design/2026-12-04-valores-provisorios-lojas.md</c>.
    /// </summary>
    public const string CurrencyType = "Moeda";

    /// <summary>PROVISÓRIO: vida restaurada por um consumível.</summary>
    public static string RestoresHp(int amount) => $"Restaura {Number(amount)} de vida";

    /// <summary>PROVISÓRIO: mana restaurada por um consumível.</summary>
    public static string RestoresMp(int amount) => $"Restaura {Number(amount)} de mana";

    /// <summary>PROVISÓRIO: recarga de um consumível, em segundos arredondados para cima.</summary>
    public static string Cooldown(int cooldownMs) => $"Recarga: {Number((Math.Max(0, cooldownMs) + 999) / 1000)} s";

    /// <summary>PROVISÓRIO: aviso de classe que não pode usar o item.</summary>
    public const string WrongClassWarning = "Sua classe não pode usar este item.";

    /// <summary>PROVISÓRIO: tipo e espaço de um equipamento.</summary>
    public static string EquipmentType(EquipmentSlot slot, bool twoHanded) =>
        $"Equipamento — {ItemTexts.SlotName(slot)}" + (twoHanded ? ", duas mãos" : string.Empty);

    /// <summary>PROVISÓRIO: nível exigido.</summary>
    public static string RequiredLevel(int level) => $"Nível exigido: {Number(level)}";

    /// <summary>PROVISÓRIO: classes que podem usar.</summary>
    public static string Classes(IEnumerable<string> names) => "Classes: " + string.Join(", ", names);

    /// <summary>PROVISÓRIO: um bônus, com sinal.</summary>
    public static string Bonus(string name, int value) => $"{name} {(value > 0 ? "+" : string.Empty)}{Number(value)}";

    /// <summary>PROVISÓRIO: quantidade de uma pilha.</summary>
    public static string Quantity(int quantity, int maxStack) => $"Quantidade: {Number(quantity)} / {Number(maxStack)}";

    /// <summary>PROVISÓRIO: aviso de nível abaixo do exigido.</summary>
    public static string LevelWarning(int level) => $"Requer o nível {Number(level)}.";

    /// <summary>Monta a dica do item.</summary>
    /// <param name="item">O item.</param>
    /// <param name="quantity">Quantidade no espaço (só aparece em item empilhável).</param>
    /// <param name="classId">Classe do personagem; <c>null</c> ou vazia quando ainda não é conhecida (sem aviso de classe).</param>
    /// <param name="level">Nível do personagem.</param>
    /// <param name="data">Dados do jogo, para os nomes das classes.</param>
    public static string Build(ItemData item, int quantity, string? classId, int level, GameData data)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(data);

        var lines = new List<string> { item.Name };
        if (item.Type == ItemType.Equipment && item.Equipment is { } equipment)
        {
            lines.Add(EquipmentType(equipment.Slot, equipment.TwoHanded));
            lines.Add(RequiredLevel(equipment.RequiredLevel));
            lines.Add(Classes(equipment.AllowedClasses.Select(data.ClassDisplayName)));
            foreach (var (name, value) in ItemTexts.NonZeroBonuses(equipment.Bonuses))
            {
                lines.Add(Bonus(name, value));
            }
        }
        else if (item.Type == ItemType.Consumable && item.Consumable is { } consumable)
        {
            lines.Add(ConsumableType);
            if (consumable.RestoreHp > 0)
            {
                lines.Add(RestoresHp(consumable.RestoreHp));
            }

            if (consumable.RestoreMp > 0)
            {
                lines.Add(RestoresMp(consumable.RestoreMp));
            }

            lines.Add(Cooldown(consumable.CooldownMs));
        }
        else if (item.Type == ItemType.Currency)
        {
            lines.Add(CurrencyType);
        }
        else
        {
            lines.Add(QuestType);
        }

        if (item.Stackable)
        {
            lines.Add(Quantity(quantity, item.MaxStack));
        }

        switch (ItemUsability.Check(item, classId, level))
        {
            case ItemUseBlock.WrongClass:
                lines.Add(WrongClassWarning);
                break;
            case ItemUseBlock.LevelTooLow:
                lines.Add(LevelWarning(item.Equipment!.RequiredLevel));
                break;
        }

        return string.Join("\n", lines);
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
