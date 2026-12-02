using System.Globalization;
using Valdren.Shared.Data;

namespace Valdren.Shared.Items;

/// <summary>
/// Textos em pt-BR das telas de inventário e equipamento: o nome de cada
/// espaço de equipamento, o nome de cada bônus de atributo e o texto de cada
/// <see cref="EquipmentRejectReason"/>. PROVISÓRIO: textos de interface (não
/// de jogo), reunidos aqui para a redação ser trocada num só lugar e para o
/// teste garantir que todo valor tem texto. Ver
/// <c>docs/design/2026-12-02-valores-provisorios-telas-de-itens.md</c>.
/// </summary>
public static class ItemTexts
{
    /// <summary>PROVISÓRIO: recusa sem motivo conhecido (<see cref="EquipmentRejectReason.None"/> e valor fora do enum).</summary>
    public const string GenericReject = "O servidor recusou o pedido.";

    /// <summary>PROVISÓRIO: marca da mão secundária ocupada pela arma de duas mãos.</summary>
    public const string OffHandBlocked = "(bloqueada)";

    /// <summary>PROVISÓRIO: nome do bônus de vida máxima.</summary>
    public const string MaxHp = "Vida máxima";

    /// <summary>PROVISÓRIO: nome do bônus de mana máxima.</summary>
    public const string MaxMp = "Mana máxima";

    /// <summary>PROVISÓRIO: nome do bônus de ataque físico.</summary>
    public const string PhysicalAttack = "Ataque físico";

    /// <summary>PROVISÓRIO: nome do bônus de ataque mágico.</summary>
    public const string MagicAttack = "Ataque mágico";

    /// <summary>PROVISÓRIO: nome do bônus de defesa física.</summary>
    public const string PhysicalDefense = "Defesa física";

    /// <summary>PROVISÓRIO: nome do bônus de defesa mágica.</summary>
    public const string MagicDefense = "Defesa mágica";

    /// <summary>
    /// Nome de exibição do espaço de equipamento (PROVISÓRIO, os nomes de
    /// <c>docs/tecnico/equipamento.md</c>); valor fora do enum vira o número.
    /// </summary>
    public static string SlotName(EquipmentSlot slot) => slot switch
    {
        EquipmentSlot.MainHand => "Mão principal",
        EquipmentSlot.OffHand => "Mão secundária",
        EquipmentSlot.Helmet => "Elmo",
        EquipmentSlot.Chest => "Torso",
        EquipmentSlot.Legs => "Perna",
        EquipmentSlot.Gloves => "Luva",
        EquipmentSlot.Boots => "Bota",
        EquipmentSlot.Cloak => "Capa",
        _ => ((int)slot).ToString(CultureInfo.InvariantCulture),
    };

    /// <summary>
    /// Os bônus do item diferentes de 0, com o nome de exibição, na ordem dos
    /// parâmetros de <see cref="ItemBonuses"/>.
    /// </summary>
    public static IReadOnlyList<(string Name, int Value)> NonZeroBonuses(ItemBonuses bonuses)
    {
        ArgumentNullException.ThrowIfNull(bonuses);
        (string Name, int Value)[] all =
        [
            (MaxHp, bonuses.MaxHp),
            (MaxMp, bonuses.MaxMp),
            (PhysicalAttack, bonuses.PhysicalAttack),
            (MagicAttack, bonuses.MagicAttack),
            (PhysicalDefense, bonuses.PhysicalDefense),
            (MagicDefense, bonuses.MagicDefense),
        ];
        return all.Where(b => b.Value != 0).ToArray();
    }

    /// <summary>
    /// Texto da recusa; valor sem texto explícito (fora do enum) cai em
    /// <see cref="GenericReject"/>.
    /// </summary>
    public static string ForReject(EquipmentRejectReason reason) => TryGetReject(reason, out var text) ? text : GenericReject;

    /// <summary>
    /// Devolve <c>true</c> só para os motivos com texto explícito (todos os
    /// valores do enum); para valor fora do enum devolve <c>false</c>.
    /// </summary>
    public static bool TryGetReject(EquipmentRejectReason reason, out string text)
    {
        string? found = reason switch
        {
            EquipmentRejectReason.None => GenericReject,
            EquipmentRejectReason.InvalidSlot => "Espaço inválido.",
            EquipmentRejectReason.EmptySource => "Não há item nesse espaço.",
            EquipmentRejectReason.NotEquipment => "Esse item não pode ser equipado.",
            EquipmentRejectReason.WrongSlot => "Esse item não vai nesse espaço.",
            EquipmentRejectReason.WrongClass => "Sua classe não pode usar esse item.",
            EquipmentRejectReason.LevelTooLow => "Seu nível é baixo para esse item.",
            EquipmentRejectReason.OffHandBlocked => "A arma de duas mãos ocupa a mão secundária.",
            EquipmentRejectReason.InventoryFull => "Inventário cheio.",
            EquipmentRejectReason.Dead => "Não é possível trocar de equipamento enquanto morto.",
            _ => null,
        };

        text = found ?? string.Empty;
        return found is not null;
    }
}
