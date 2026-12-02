using Valdren.Shared.Data;
using Valdren.Shared.Stats;

namespace Valdren.Shared.Combat;

/// <summary>
/// Dano e cura de skill, só com inteiros, sem relógio nem rede (ver
/// <c>docs/tecnico/skills.md</c>).
/// </summary>
/// <remarks>
/// PROVISÓRIO (ver <c>docs/design/2026-12-02-valores-provisorios-skills.md</c>):
/// dano = <c>power + ataque do tipo × attackPercent / 100 − defesa do mesmo
/// tipo do alvo</c>, depois a mesma variação ±10 % e o mínimo 1 do ataque
/// básico (<see cref="DamageCalculator.ApplyVariation"/>); cura =
/// <c>power + ataque mágico × attackPercent / 100</c>, sem variação. As
/// divisões são inteiras (truncadas).
/// </remarks>
public static class SkillFormulas
{
    /// <summary>Base do dano antes da variação (pode ser ≤ 0).</summary>
    /// <param name="effect">Efeito de <c>dano</c>.</param>
    /// <param name="attacker">Atributos efetivos de quem usa.</param>
    /// <param name="target">Atributos efetivos do alvo.</param>
    public static int BaseDamage(SkillEffectData effect, CharacterStats attacker, CharacterStats target)
    {
        ArgumentNullException.ThrowIfNull(effect);
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(target);

        var (attack, defense) = effect.AttackType == AttackType.Magic
            ? (attacker.MagicAttack, target.MagicDefense)
            : (attacker.PhysicalAttack, target.PhysicalDefense);
        var total = effect.Power + ((long)attack * effect.AttackPercent / 100) - defense;
        return (int)Math.Clamp(total, int.MinValue, int.MaxValue);
    }

    /// <summary>Dano com um <c>r</c> já sorteado (de 0 a <see cref="DamageCalculator.VariationSteps"/>).</summary>
    public static int Damage(SkillEffectData effect, CharacterStats attacker, CharacterStats target, int roll) =>
        DamageCalculator.ApplyVariation(BaseDamage(effect, attacker, target), roll);

    /// <summary>Calcula o dano de um efeito de <c>dano</c>, sorteando a variação.</summary>
    /// <param name="effect">Efeito de <c>dano</c>.</param>
    /// <param name="attacker">Atributos efetivos de quem usa.</param>
    /// <param name="target">Atributos efetivos do alvo.</param>
    /// <param name="random">Sorteio; chamado uma vez com <c>Next(0, 21)</c>.</param>
    /// <returns>Dano, pelo menos <see cref="DamageCalculator.MinimumDamage"/>.</returns>
    public static int ComputeDamage(SkillEffectData effect, CharacterStats attacker, CharacterStats target, ICombatRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);

        var roll = Math.Clamp(random.Next(0, DamageCalculator.VariationSteps + 1), 0, DamageCalculator.VariationSteps);
        return Damage(effect, attacker, target, roll);
    }

    /// <summary>Cura de um efeito de <c>cura</c>: <c>power + ataque mágico × attackPercent / 100</c>, pelo menos 0.</summary>
    /// <param name="effect">Efeito de <c>cura</c>.</param>
    /// <param name="healer">Atributos efetivos de quem cura.</param>
    public static int Heal(SkillEffectData effect, CharacterStats healer)
    {
        ArgumentNullException.ThrowIfNull(effect);
        ArgumentNullException.ThrowIfNull(healer);

        var total = effect.Power + ((long)healer.MagicAttack * effect.AttackPercent / 100);
        return (int)Math.Clamp(total, 0, int.MaxValue);
    }
}
