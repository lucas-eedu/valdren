using Valdren.Shared.Combat;
using Valdren.Shared.Stats;

namespace Valdren.Tests;

/// <summary>
/// Fórmula do dano (<see cref="DamageCalculator"/>), com sorteio fixo.
/// </summary>
public class DamageCalculatorTests
{
    /// <summary>Atributos com só o ataque e a defesa que importam ao dano.</summary>
    private static CharacterStats Stats(int physicalAttack = 0, int magicAttack = 0, int physicalDefense = 0, int magicDefense = 0) =>
        new(100, 10, physicalAttack, magicAttack, physicalDefense, magicDefense, 1000, 1, 0, 0);

    [Fact]
    public void Physical_UsesPhysicalAttackAgainstPhysicalDefense()
    {
        var attacker = Stats(physicalAttack: 30, magicAttack: 100);
        var target = Stats(physicalDefense: 10, magicDefense: 0);

        Assert.Equal(20, DamageCalculator.Compute(AttackType.Physical, attacker, target, new FixedCombatRandom(10)));
    }

    [Fact]
    public void Magic_UsesMagicAttackAgainstMagicDefense()
    {
        var attacker = Stats(physicalAttack: 100, magicAttack: 30);
        var target = Stats(physicalDefense: 0, magicDefense: 5);

        Assert.Equal(25, DamageCalculator.Compute(AttackType.Magic, attacker, target, new FixedCombatRandom(10)));
    }

    [Theory]
    [InlineData(5, 0)]
    [InlineData(5, 20)]
    [InlineData(5, 10)]
    public void BaseZeroOrNegative_IsOne(int defense, int roll)
    {
        var attacker = Stats(physicalAttack: 5);
        var target = Stats(physicalDefense: defense);

        Assert.Equal(1, DamageCalculator.Compute(AttackType.Physical, attacker, target, new FixedCombatRandom(roll)));
        Assert.Equal(1, DamageCalculator.Compute(AttackType.Physical, attacker, Stats(physicalDefense: 50), new FixedCombatRandom(roll)));
    }

    [Theory]
    [InlineData(100, 0, 90)]
    [InlineData(100, 20, 110)]
    [InlineData(100, 10, 100)]
    [InlineData(100, 3, 93)]
    [InlineData(15, 0, 14)] // 13,5 arredonda para 14
    [InlineData(15, 20, 17)] // 16,5 arredonda para 17
    [InlineData(5, 0, 5)] // 4,5 arredonda para 5
    [InlineData(5, 20, 6)] // 5,5 arredonda para 6
    [InlineData(1, 0, 1)] // 0,9 arredonda para 1
    [InlineData(1, 20, 1)] // 1,1 arredonda para 1
    [InlineData(2, 0, 2)]
    [InlineData(2, 20, 2)]
    public void Variation_IsPlusOrMinusTenPercentRoundedToNearest(int baseDamage, int roll, int expected)
    {
        Assert.Equal(expected, DamageCalculator.ApplyVariation(baseDamage, roll));

        var attacker = Stats(physicalAttack: baseDamage + 7);
        var target = Stats(physicalDefense: 7);
        Assert.Equal(expected, DamageCalculator.Compute(AttackType.Physical, attacker, target, new FixedCombatRandom(roll)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(21)]
    public void ApplyVariation_RollOutsideRange_Throws(int roll)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DamageCalculator.ApplyVariation(10, roll));
    }

    [Fact]
    public void Compute_DrawsOnceFromZeroToTwentyInclusive()
    {
        var random = new FixedCombatRandom(7);

        DamageCalculator.Compute(AttackType.Physical, Stats(physicalAttack: 20), Stats(), random);

        Assert.Equal([(0, 21)], random.Calls);
    }

    [Fact]
    public void FixedRandom_IsDeterministic()
    {
        var attacker = Stats(physicalAttack: 47);
        var target = Stats(physicalDefense: 13);

        var first = Enumerable.Range(0, 5)
            .Select(_ => DamageCalculator.Compute(AttackType.Physical, attacker, target, new FixedCombatRandom(4)))
            .ToArray();

        Assert.All(first, d => Assert.Equal(first[0], d));
    }

    [Fact]
    public void SystemRandom_StaysWithinTheLimits()
    {
        var random = new SystemCombatRandom(new Random(1234));
        var attacker = Stats(physicalAttack: 60);
        var target = Stats(physicalDefense: 10);

        var min = DamageCalculator.MinDamage(AttackType.Physical, attacker, target);
        var max = DamageCalculator.MaxDamage(AttackType.Physical, attacker, target);
        Assert.Equal((45, 55), (min, max));

        for (var i = 0; i < 500; i++)
        {
            Assert.InRange(DamageCalculator.Compute(AttackType.Physical, attacker, target, random), min, max);
        }
    }

    /// <summary>
    /// Tabela de <c>docs/design/2026-12-02-valores-provisorios-combate.md</c>:
    /// base, mínimo e máximo de cada classe contra cada classe no nível 1.
    /// </summary>
    [Theory]
    [InlineData("dk", "dk", 2, 2, 2)]
    [InlineData("dk", "arqueiro", 6, 5, 7)]
    [InlineData("dk", "mago", 8, 7, 9)]
    [InlineData("dk", "healer", 6, 5, 7)]
    [InlineData("arqueiro", "dk", 4, 4, 4)]
    [InlineData("arqueiro", "arqueiro", 8, 7, 9)]
    [InlineData("arqueiro", "mago", 10, 9, 11)]
    [InlineData("arqueiro", "healer", 8, 7, 9)]
    [InlineData("mago", "dk", 10, 9, 11)]
    [InlineData("mago", "arqueiro", 11, 10, 12)]
    [InlineData("mago", "mago", 8, 7, 9)]
    [InlineData("mago", "healer", 6, 5, 7)]
    [InlineData("healer", "dk", 4, 4, 4)]
    [InlineData("healer", "arqueiro", 5, 5, 6)]
    [InlineData("healer", "mago", 2, 2, 2)]
    [InlineData("healer", "healer", 0, 1, 1)]
    public void LevelOneTable_MatchesTheDesignDocument(string attackerId, string targetId, int baseDamage, int min, int max)
    {
        Assert.True(TestGameData.Real.TryGetClass(attackerId, out var attackerClass));
        Assert.True(TestGameData.Real.TryGetClass(targetId, out var targetClass));
        var attacker = StatCalculator.Compute(attackerClass, 1);
        var target = StatCalculator.Compute(targetClass, 1);
        var type = attackerClass.BasicAttack;

        Assert.Equal(baseDamage, DamageCalculator.BaseDamage(type, attacker, target));
        Assert.Equal(min, DamageCalculator.MinDamage(type, attacker, target));
        Assert.Equal(max, DamageCalculator.MaxDamage(type, attacker, target));
    }
}

/// <summary>Sorteio fixo do combate: sempre o mesmo valor; registra os pedidos.</summary>
public sealed class FixedCombatRandom(int value) : ICombatRandom
{
    /// <summary>Intervalos pedidos, em ordem.</summary>
    public List<(int Min, int Max)> Calls { get; } = [];

    /// <inheritdoc />
    public int Next(int minInclusive, int maxExclusive)
    {
        Calls.Add((minInclusive, maxExclusive));
        return value;
    }
}
