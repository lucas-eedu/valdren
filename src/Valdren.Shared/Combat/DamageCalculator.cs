using Valdren.Shared.Stats;

namespace Valdren.Shared.Combat;

/// <summary>
/// Dano do ataque básico, só com inteiros, sem relógio nem rede (ver
/// <c>docs/tecnico/combate.md</c>).
/// </summary>
/// <remarks>
/// PROVISÓRIO (ver <c>docs/design/2026-12-02-valores-provisorios-combate.md</c>):
/// base = ataque do tipo do atacante − defesa do mesmo tipo do alvo; sorteia
/// <c>r</c> inteiro em [0, <see cref="VariationSteps"/>]; dano =
/// <c>(base × (90 + r) + 50) / 100</c> (±10 %, arredondado para o mais
/// próximo); o mínimo <see cref="MinimumDamage"/> vale depois da variação
/// (base ≤ 0 dá 1).
/// </remarks>
public static class DamageCalculator
{
    /// <summary>Dano mínimo de qualquer ataque, depois da variação. PROVISÓRIO.</summary>
    public const int MinimumDamage = 1;

    /// <summary>Maior valor de <c>r</c>: o sorteio é em [0, 20], 21 resultados. PROVISÓRIO (±10 %).</summary>
    public const int VariationSteps = 20;

    /// <summary>Percentual aplicado quando <c>r</c> = 0 (−10 %).</summary>
    public const int LowestPercent = 90;

    /// <summary>Base do ataque antes da variação: ataque do tipo − defesa do mesmo tipo (pode ser ≤ 0).</summary>
    public static int BaseDamage(AttackType type, CharacterStats attacker, CharacterStats target)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(target);

        return type switch
        {
            AttackType.Magic => attacker.MagicAttack - target.MagicDefense,
            _ => attacker.PhysicalAttack - target.PhysicalDefense,
        };
    }

    /// <summary>Dano com um <c>r</c> já sorteado.</summary>
    /// <param name="baseDamage">Base de <see cref="BaseDamage"/>.</param>
    /// <param name="roll"><c>r</c>, de 0 a <see cref="VariationSteps"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="roll"/> fora de [0, 20].</exception>
    public static int ApplyVariation(int baseDamage, int roll)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(roll);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(roll, VariationSteps);

        if (baseDamage <= 0)
        {
            return MinimumDamage;
        }

        var value = (((long)baseDamage * (LowestPercent + roll)) + 50) / 100;
        return (int)Math.Max(MinimumDamage, value);
    }

    /// <summary>Menor dano possível (r = 0).</summary>
    public static int MinDamage(AttackType type, CharacterStats attacker, CharacterStats target) =>
        ApplyVariation(BaseDamage(type, attacker, target), 0);

    /// <summary>Maior dano possível (r = 20).</summary>
    public static int MaxDamage(AttackType type, CharacterStats attacker, CharacterStats target) =>
        ApplyVariation(BaseDamage(type, attacker, target), VariationSteps);

    /// <summary>Calcula o dano de um ataque básico, sorteando a variação.</summary>
    /// <param name="type">Tipo do ataque do atacante.</param>
    /// <param name="attacker">Atributos do atacante.</param>
    /// <param name="target">Atributos do alvo.</param>
    /// <param name="random">Sorteio; chamado uma vez com <c>Next(0, 21)</c>.</param>
    /// <returns>Dano, pelo menos <see cref="MinimumDamage"/>.</returns>
    public static int Compute(AttackType type, CharacterStats attacker, CharacterStats target, ICombatRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);

        var baseDamage = BaseDamage(type, attacker, target);
        var roll = Math.Clamp(random.Next(0, VariationSteps + 1), 0, VariationSteps);
        return ApplyVariation(baseDamage, roll);
    }
}
