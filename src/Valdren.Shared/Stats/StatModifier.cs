using Valdren.Shared.Data;

namespace Valdren.Shared.Stats;

/// <summary>
/// Modificador de um atributo (efeito de <c>buff</c> ou <c>debuff</c>), só
/// com inteiros, sem relógio nem rede.
/// </summary>
/// <remarks>
/// PROVISÓRIO (ver <c>docs/design/2026-12-02-valores-provisorios-skills.md</c>):
/// em <see cref="StatModifierMode.Value"/> o valor é somado; em
/// <see cref="StatModifierMode.Percent"/> soma <c>base × valor / 100</c>,
/// truncado em direção a zero, sempre sobre o atributo <b>base</b> (classe,
/// nível e equipamento do jogador, ou monstro no nível; ver
/// <c>docs/design/2026-12-02-valores-provisorios-equipamento.md</c>): dois
/// efeitos em porcentagem não se multiplicam. Depois da soma valem os pisos de
/// <see cref="StatCalculator.WithModifiers"/>; a duração do passo tem piso
/// <see cref="MinStepDurationMs"/>.
/// </remarks>
/// <param name="Stat">Atributo mudado.</param>
/// <param name="Mode">Valor ou porcentagem.</param>
/// <param name="Value">Quanto muda (negativo reduz).</param>
public sealed record StatModifier(ModifiedStat Stat, StatModifierMode Mode, int Value)
{
    /// <summary>
    /// Menor duração de passo depois dos modificadores, em milissegundos.
    /// PROVISÓRIO: o mesmo mínimo de <c>stepDurationMs</c> em <c>data/monsters.json</c>.
    /// </summary>
    public const int MinStepDurationMs = 50;

    /// <summary>Quanto o modificador soma a um atributo com o valor base dado.</summary>
    public int AmountFor(int baseValue) =>
        Mode == StatModifierMode.Percent ? (int)((long)baseValue * Value / 100) : Value;

    /// <summary>
    /// O modificador como bônus de <see cref="CharacterStats"/>: zero em todos
    /// os atributos menos o mudado. Modificador de
    /// <see cref="ModifiedStat.StepDurationMs"/> vira <see cref="CharacterStats.Zero"/>.
    /// </summary>
    /// <param name="baseStats">Atributos base (para a porcentagem).</param>
    public CharacterStats ToStats(CharacterStats baseStats)
    {
        ArgumentNullException.ThrowIfNull(baseStats);

        var zero = CharacterStats.Zero;
        return Stat switch
        {
            ModifiedStat.MaxHp => zero with { MaxHp = AmountFor(baseStats.MaxHp) },
            ModifiedStat.MaxMp => zero with { MaxMp = AmountFor(baseStats.MaxMp) },
            ModifiedStat.PhysicalAttack => zero with { PhysicalAttack = AmountFor(baseStats.PhysicalAttack) },
            ModifiedStat.MagicAttack => zero with { MagicAttack = AmountFor(baseStats.MagicAttack) },
            ModifiedStat.PhysicalDefense => zero with { PhysicalDefense = AmountFor(baseStats.PhysicalDefense) },
            ModifiedStat.MagicDefense => zero with { MagicDefense = AmountFor(baseStats.MagicDefense) },
            ModifiedStat.AttackIntervalMs => zero with { AttackIntervalMs = AmountFor(baseStats.AttackIntervalMs) },
            ModifiedStat.AttackRangeTiles => zero with { AttackRangeTiles = AmountFor(baseStats.AttackRangeTiles) },
            ModifiedStat.HpRegenTenths => zero with { HpRegenTenths = AmountFor(baseStats.HpRegenTenths) },
            ModifiedStat.MpRegenTenths => zero with { MpRegenTenths = AmountFor(baseStats.MpRegenTenths) },
            _ => zero,
        };
    }

    /// <summary>
    /// Atributos efetivos: a base somada a cada modificador (porcentagem sobre
    /// a base), com os pisos de <see cref="StatCalculator.WithModifiers"/>.
    /// Sem modificador, é a base com os pisos.
    /// </summary>
    public static CharacterStats Apply(CharacterStats baseStats, IEnumerable<StatModifier> modifiers)
    {
        ArgumentNullException.ThrowIfNull(baseStats);
        ArgumentNullException.ThrowIfNull(modifiers);

        var bonuses = modifiers.Select(m => m.ToStats(baseStats)).ToArray();
        return StatCalculator.WithModifiers(baseStats, bonuses);
    }

    /// <summary>Se algum modificador muda a duração do passo.</summary>
    public static bool AffectsStep(IEnumerable<StatModifier> modifiers)
    {
        ArgumentNullException.ThrowIfNull(modifiers);
        return modifiers.Any(m => m.Stat == ModifiedStat.StepDurationMs);
    }

    /// <summary>
    /// Duração efetiva do passo: a base somada aos modificadores de
    /// <see cref="ModifiedStat.StepDurationMs"/> (porcentagem sobre a base),
    /// com piso <see cref="MinStepDurationMs"/>. Lentidão é valor positivo.
    /// </summary>
    /// <param name="baseMs">Duração base do passo, em milissegundos.</param>
    /// <param name="modifiers">Modificadores ativos (os de outros atributos são ignorados).</param>
    public static int ApplyToStepDuration(int baseMs, IEnumerable<StatModifier> modifiers)
    {
        ArgumentNullException.ThrowIfNull(modifiers);

        long total = baseMs;
        foreach (var modifier in modifiers)
        {
            if (modifier.Stat == ModifiedStat.StepDurationMs)
            {
                total += modifier.AmountFor(baseMs);
            }
        }

        return (int)Math.Clamp(total, MinStepDurationMs, int.MaxValue);
    }
}
