using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Stats;

namespace Valdren.Tests;

/// <summary>
/// Fórmulas puras das skills: dano e cura (<see cref="SkillFormulas"/>),
/// modificadores de atributo em valor e porcentagem (<see cref="StatModifier"/>),
/// pisos e duração efetiva do passo.
/// </summary>
public class SkillFormulasTests
{
    private static readonly CharacterStats Caster = new(100, 50, 12, 16, 8, 6, 1500, 1, 20, 10);
    private static readonly CharacterStats Target = new(80, 1, 9, 0, 2, 3, 2000, 1, 0, 0);

    private static SkillEffectData Damage(AttackType type, int power, int percent) =>
        new(SkillEffectType.Damage, type, power, percent);

    [Theory]
    [InlineData(AttackType.Physical, 5, 100, 15)] // 5 + 12 − 2
    [InlineData(AttackType.Physical, 0, 50, 4)] // 0 + 6 − 2
    [InlineData(AttackType.Magic, 0, 100, 13)] // 0 + 16 − 3
    [InlineData(AttackType.Magic, 10, 150, 31)] // 10 + 24 − 3
    [InlineData(AttackType.Physical, 0, 0, -2)]
    public void BaseDamage_IsPowerPlusAttackFractionMinusDefenseOfTheSameType(AttackType type, int power, int percent, int expected)
    {
        Assert.Equal(expected, SkillFormulas.BaseDamage(Damage(type, power, percent), Caster, Target));
    }

    [Fact]
    public void BaseDamage_TruncatesTheAttackFraction()
    {
        // 12 × 33 / 100 = 3,96 → 3.
        Assert.Equal(1, SkillFormulas.BaseDamage(Damage(AttackType.Physical, 0, 33), Caster, Target));
    }

    [Theory]
    [InlineData(0, 14)] // 15 × 0,90 = 13,5 → 14
    [InlineData(10, 15)]
    [InlineData(20, 17)] // 15 × 1,10 = 16,5 → 17
    public void Damage_UsesTheSameVariationAsTheBasicAttack(int roll, int expected)
    {
        var effect = Damage(AttackType.Physical, 5, 100);

        Assert.Equal(expected, SkillFormulas.Damage(effect, Caster, Target, roll));
        Assert.Equal(DamageCalculator.ApplyVariation(15, roll), SkillFormulas.Damage(effect, Caster, Target, roll));
    }

    [Fact]
    public void Damage_HasMinimumOne()
    {
        Assert.Equal(1, SkillFormulas.Damage(Damage(AttackType.Physical, 0, 0), Caster, Target, 20));
        Assert.Equal(1, SkillFormulas.ComputeDamage(Damage(AttackType.Physical, 0, 0), Caster, Target, new FixedCombatRandom(0)));
    }

    [Fact]
    public void ComputeDamage_RollsOnce()
    {
        Assert.Equal(15, SkillFormulas.ComputeDamage(Damage(AttackType.Physical, 5, 100), Caster, Target, new FixedCombatRandom(10)));
    }

    [Theory]
    [InlineData(10, 100, 26)] // 10 + 16
    [InlineData(10, 50, 18)] // 10 + 8
    [InlineData(0, 33, 5)] // 16 × 33 / 100 = 5,28 → 5
    [InlineData(7, 0, 7)]
    public void Heal_IsPowerPlusMagicAttackFractionWithoutVariation(int power, int percent, int expected)
    {
        Assert.Equal(expected, SkillFormulas.Heal(new SkillEffectData(SkillEffectType.Heal, Power: power, AttackPercent: percent), Caster));
    }

    // Modificadores

    [Fact]
    public void ValueModifier_AddsTheValue()
    {
        var effective = StatModifier.Apply(Caster, [new StatModifier(ModifiedStat.PhysicalAttack, StatModifierMode.Value, 8)]);

        Assert.Equal(Caster with { PhysicalAttack = 20 }, effective);
    }

    [Fact]
    public void PercentModifier_UsesTheBaseAndTruncatesTowardZero()
    {
        var up = StatModifier.Apply(Caster, [new StatModifier(ModifiedStat.MaxHp, StatModifierMode.Percent, 15)]);
        var down = StatModifier.Apply(Caster, [new StatModifier(ModifiedStat.PhysicalDefense, StatModifierMode.Percent, -30)]);

        Assert.Equal(115, up.MaxHp);
        Assert.Equal(6, down.PhysicalDefense); // 8 × −30 / 100 = −2,4 → −2
    }

    [Fact]
    public void TwoPercentModifiers_AddUpOnTheBaseInsteadOfMultiplying()
    {
        var effective = StatModifier.Apply(
            Caster,
            [
                new StatModifier(ModifiedStat.MaxHp, StatModifierMode.Percent, 50),
                new StatModifier(ModifiedStat.MaxHp, StatModifierMode.Percent, 50),
            ]);

        Assert.Equal(200, effective.MaxHp);
    }

    [Fact]
    public void ValueAndPercentModifiers_AddTogether()
    {
        var effective = StatModifier.Apply(
            Caster,
            [
                new StatModifier(ModifiedStat.MagicAttack, StatModifierMode.Value, 4),
                new StatModifier(ModifiedStat.MagicAttack, StatModifierMode.Percent, 50),
            ]);

        Assert.Equal(16 + 4 + 8, effective.MagicAttack);
    }

    [Fact]
    public void Modifiers_KeepTheFloors()
    {
        var effective = StatModifier.Apply(
            Caster,
            [
                new StatModifier(ModifiedStat.MaxHp, StatModifierMode.Percent, -100),
                new StatModifier(ModifiedStat.PhysicalAttack, StatModifierMode.Value, -50),
                new StatModifier(ModifiedStat.AttackRangeTiles, StatModifierMode.Value, -3),
                new StatModifier(ModifiedStat.AttackIntervalMs, StatModifierMode.Percent, -100),
            ]);

        Assert.Equal((1, 0, 1, 1), (effective.MaxHp, effective.PhysicalAttack, effective.AttackRangeTiles, effective.AttackIntervalMs));
    }

    [Fact]
    public void NoModifier_IsTheBase()
    {
        Assert.Equal(Caster, StatModifier.Apply(Caster, []));
    }

    [Theory]
    [InlineData(ModifiedStat.MaxMp, 5)]
    [InlineData(ModifiedStat.HpRegenTenths, 5)]
    [InlineData(ModifiedStat.MpRegenTenths, -5)]
    [InlineData(ModifiedStat.MagicDefense, 2)]
    [InlineData(ModifiedStat.AttackIntervalMs, -100)]
    public void EachCharacterStat_IsMappedToItsOwnField(ModifiedStat stat, int value)
    {
        var bonus = new StatModifier(stat, StatModifierMode.Value, value).ToStats(Caster);

        Assert.Equal(value, stat switch
        {
            ModifiedStat.MaxMp => bonus.MaxMp,
            ModifiedStat.HpRegenTenths => bonus.HpRegenTenths,
            ModifiedStat.MpRegenTenths => bonus.MpRegenTenths,
            ModifiedStat.MagicDefense => bonus.MagicDefense,
            _ => bonus.AttackIntervalMs,
        });
        Assert.Equal(value, new[] { bonus.MaxHp, bonus.MaxMp, bonus.PhysicalAttack, bonus.MagicAttack, bonus.PhysicalDefense, bonus.MagicDefense, bonus.AttackIntervalMs, bonus.AttackRangeTiles, bonus.HpRegenTenths, bonus.MpRegenTenths }.Sum());
    }

    // Passo

    [Fact]
    public void StepModifier_DoesNotTouchCharacterStats()
    {
        var slow = new StatModifier(ModifiedStat.StepDurationMs, StatModifierMode.Percent, 100);

        Assert.Equal(CharacterStats.Zero, slow.ToStats(Caster));
        Assert.Equal(Caster, StatModifier.Apply(Caster, [slow]));
    }

    [Theory]
    [InlineData(StatModifierMode.Percent, 100, 600)]
    [InlineData(StatModifierMode.Percent, 50, 450)]
    [InlineData(StatModifierMode.Value, 120, 420)]
    [InlineData(StatModifierMode.Value, -200, 100)]
    [InlineData(StatModifierMode.Value, -1000, StatModifier.MinStepDurationMs)]
    [InlineData(StatModifierMode.Percent, -100, StatModifier.MinStepDurationMs)]
    public void ApplyToStepDuration_UsesTheBaseAndFloor(StatModifierMode mode, int value, int expected)
    {
        Assert.Equal(expected, StatModifier.ApplyToStepDuration(300, [new StatModifier(ModifiedStat.StepDurationMs, mode, value)]));
    }

    [Fact]
    public void ApplyToStepDuration_IgnoresOtherStatsAndWithoutModifierIsTheBase()
    {
        Assert.Equal(300, StatModifier.ApplyToStepDuration(300, []));
        Assert.Equal(300, StatModifier.ApplyToStepDuration(300, [new StatModifier(ModifiedStat.MaxHp, StatModifierMode.Value, 50)]));
        Assert.False(StatModifier.AffectsStep([new StatModifier(ModifiedStat.MaxHp, StatModifierMode.Value, 50)]));
        Assert.True(StatModifier.AffectsStep([new StatModifier(ModifiedStat.StepDurationMs, StatModifierMode.Value, 50)]));
        Assert.Equal(50, StatModifier.MinStepDurationMs);
    }

    [Theory]
    [InlineData(SkillTargetType.Self, SkillEffectType.Heal, true)]
    [InlineData(SkillTargetType.Self, SkillEffectType.Buff, true)]
    [InlineData(SkillTargetType.Ally, SkillEffectType.Damage, false)]
    [InlineData(SkillTargetType.Ally, SkillEffectType.Debuff, false)]
    [InlineData(SkillTargetType.Enemy, SkillEffectType.Damage, true)]
    [InlineData(SkillTargetType.Enemy, SkillEffectType.Buff, false)]
    [InlineData(SkillTargetType.GroundArea, SkillEffectType.Debuff, true)]
    [InlineData(SkillTargetType.GroundArea, SkillEffectType.Heal, false)]
    public void Fits_MatchesEffectsToTargets(SkillTargetType target, SkillEffectType effect, bool expected)
    {
        Assert.Equal(expected, SkillData.Fits(target, effect));
    }
}
