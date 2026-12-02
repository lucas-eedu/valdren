using System.Globalization;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Stats;

/// <summary>
/// Linhas do painel de atributos da tela de equipamento: os totais do último
/// <see cref="PlayerStatus"/> (que já trazem os bônus) e, nos 6 atributos que
/// o equipamento muda, quanto vem dos itens equipados ("(+N)" quando N &gt; 0).
/// Números com vírgula decimal, sem depender da cultura da máquina. Formato
/// PROVISÓRIO (ver <c>docs/design/2026-12-02-valores-provisorios-telas-de-itens.md</c>).
/// </summary>
public static class StatsPanelText
{
    /// <summary>PROVISÓRIO: nome do intervalo de ataque.</summary>
    public const string AttackInterval = "Intervalo de ataque";

    /// <summary>PROVISÓRIO: nome do alcance.</summary>
    public const string AttackRange = "Alcance";

    /// <summary>PROVISÓRIO: nome da regeneração de vida.</summary>
    public const string HpRegen = "Regeneração de vida";

    /// <summary>PROVISÓRIO: nome da regeneração de mana.</summary>
    public const string MpRegen = "Regeneração de mana";

    /// <summary>
    /// Soma dos bônus dos itens equipados (ids desconhecidos, vazios ou que não
    /// são equipamento contam 0).
    /// </summary>
    public static ItemBonuses SumBonuses(IEnumerable<string?> equippedIds, GameData? data)
    {
        ArgumentNullException.ThrowIfNull(equippedIds);
        var total = new ItemBonuses();
        if (data is null)
        {
            return total;
        }

        foreach (var id in equippedIds)
        {
            if (data.TryGetItem(id, out var item) && item.Equipment is { } equipment)
            {
                var b = equipment.Bonuses;
                total = new ItemBonuses(
                    total.MaxHp + b.MaxHp,
                    total.MaxMp + b.MaxMp,
                    total.PhysicalAttack + b.PhysicalAttack,
                    total.MagicAttack + b.MagicAttack,
                    total.PhysicalDefense + b.PhysicalDefense,
                    total.MagicDefense + b.MagicDefense);
            }
        }

        return total;
    }

    /// <summary>As 10 linhas do painel, na ordem de <see cref="PlayerStatus"/>.</summary>
    /// <param name="status">Último estado do personagem.</param>
    /// <param name="equippedIds">Ids equipados (vazio ou <c>null</c> no espaço vazio).</param>
    /// <param name="data">Dados do jogo, para os bônus; <c>null</c> mostra os totais sem "(+N)".</param>
    public static IReadOnlyList<string> Lines(PlayerStatus status, IEnumerable<string?> equippedIds, GameData? data)
    {
        ArgumentNullException.ThrowIfNull(status);
        var bonus = SumBonuses(equippedIds, data);
        return
        [
            WithBonus(ItemTexts.MaxHp, status.MaxHp, bonus.MaxHp),
            WithBonus(ItemTexts.MaxMp, status.MaxMp, bonus.MaxMp),
            WithBonus(ItemTexts.PhysicalAttack, status.PhysicalAttack, bonus.PhysicalAttack),
            WithBonus(ItemTexts.MagicAttack, status.MagicAttack, bonus.MagicAttack),
            WithBonus(ItemTexts.PhysicalDefense, status.PhysicalDefense, bonus.PhysicalDefense),
            WithBonus(ItemTexts.MagicDefense, status.MagicDefense, bonus.MagicDefense),
            $"{AttackInterval} {Decimal(status.AttackIntervalMs, 1000)} s",
            $"{AttackRange} {Integer(status.AttackRangeTiles)} tiles",
            $"{HpRegen} {Decimal(status.HpRegenTenths, 10)}/s",
            $"{MpRegen} {Decimal(status.MpRegenTenths, 10)}/s",
        ];
    }

    private static string WithBonus(string name, int total, int bonus) =>
        bonus > 0 ? $"{name} {Integer(total)} (+{Integer(bonus)})" : $"{name} {Integer(total)}";

    private static string Integer(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>O valor dividido pelo divisor, com até 3 casas, sem zeros à direita e com vírgula decimal.</summary>
    private static string Decimal(int value, int divisor) =>
        ((decimal)value / divisor).ToString("0.###", CultureInfo.InvariantCulture).Replace('.', ',');
}
