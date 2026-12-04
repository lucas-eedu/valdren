using Valdren.Shared.Data;
using Valdren.Shared.Stats;

namespace Valdren.Tests;

/// <summary>
/// Cálculo dos atributos por classe e nível, com os valores provisórios de
/// <c>docs/design/2026-12-02-valores-provisorios-atributos.md</c>.
/// </summary>
public class StatCalculatorTests
{
    private static ClassData Class(string id)
    {
        Assert.True(TestGameData.Real.TryGetClass(id, out var cls));
        return cls;
    }

    /// <summary>
    /// Tabela do documento: classe, nível, vida, mana, ataque físico, ataque
    /// mágico, defesa física, defesa mágica, regeneração de vida e de mana
    /// (décimos por segundo).
    /// </summary>
    public static TheoryData<string, int, int, int, int, int, int, int, int, int> Table { get; } = new()
    {
        { "dk", 1, 120, 30, 12, 2, 10, 6, 20, 5 },
        { "dk", 5, 176, 42, 24, 6, 22, 14, 32, 9 },
        { "dk", 10, 246, 57, 39, 11, 37, 24, 47, 14 },
        { "dk", 20, 386, 87, 69, 21, 67, 44, 77, 24 },
        { "dk", 30, 526, 117, 99, 31, 97, 64, 107, 34 },
        { "arqueiro", 1, 90, 40, 14, 2, 6, 5, 15, 6 },
        { "arqueiro", 5, 130, 56, 30, 6, 14, 13, 23, 10 },
        { "arqueiro", 10, 180, 76, 50, 11, 24, 23, 33, 15 },
        { "arqueiro", 20, 280, 116, 90, 21, 44, 43, 53, 25 },
        { "arqueiro", 30, 380, 156, 130, 31, 64, 63, 73, 35 },
        { "mago", 1, 70, 80, 4, 16, 4, 8, 10, 15 },
        { "mago", 5, 102, 120, 8, 32, 8, 20, 18, 27 },
        { "mago", 10, 142, 170, 13, 52, 13, 35, 28, 42 },
        { "mago", 20, 222, 270, 23, 92, 23, 65, 48, 72 },
        { "mago", 30, 302, 370, 33, 132, 33, 95, 68, 102 },
        { "healer", 1, 85, 70, 6, 10, 6, 10, 12, 14 },
        { "healer", 5, 121, 106, 14, 22, 14, 26, 20, 26 },
        { "healer", 10, 166, 151, 24, 37, 24, 46, 30, 41 },
        { "healer", 20, 256, 241, 44, 67, 44, 86, 50, 71 },
        { "healer", 30, 346, 331, 64, 97, 64, 126, 70, 101 },
    };

    [Theory]
    [MemberData(nameof(Table))]
    public void Compute_MatchesTheTable(
        string classId, int level, int hp, int mp, int patk, int matk, int pdef, int mdef, int hpRegen, int mpRegen)
    {
        var stats = StatCalculator.Compute(Class(classId), level);

        Assert.Equal(
            (hp, mp, patk, matk, pdef, mdef, hpRegen, mpRegen),
            (stats.MaxHp, stats.MaxMp, stats.PhysicalAttack, stats.MagicAttack, stats.PhysicalDefense,
                stats.MagicDefense, stats.HpRegenTenths, stats.MpRegenTenths));
    }

    [Theory]
    [InlineData("dk", 1500, 3)]
    [InlineData("arqueiro", 1200, 6)]
    [InlineData("mago", 1600, 5)]
    [InlineData("healer", 1400, 4)]
    public void Compute_IntervalAndRange_DoNotGrowWithLevel(string classId, int interval, int range)
    {
        foreach (var level in new[] { 1, 5, 10, 20, 30 })
        {
            var stats = StatCalculator.Compute(Class(classId), level);
            Assert.Equal((interval, range), (stats.AttackIntervalMs, stats.AttackRangeTiles));
        }
    }

    [Fact]
    public void Compute_IsLevel1PlusPerLevelTimesLevelMinusOne()
    {
        var cls = new ClassData(
            "teste", "Teste", "Papel", "Arma",
            new CharacterStats(10, 20, 3, 4, 5, 6, 1000, 2, 7, 8),
            new CharacterStats(1, 2, 3, 4, 5, 6, 7, 8, 9, 10));

        Assert.Equal(
            new CharacterStats(13, 26, 12, 16, 20, 24, 1021, 26, 34, 38),
            StatCalculator.Compute(cls, 4));
    }

    [Fact]
    public void Compute_AddsModifiers()
    {
        var bonus = new CharacterStats(10, 5, 3, 0, 2, 1, -100, 1, 4, 2);
        var other = new CharacterStats(1, 1, 1, 1, 1, 1, 0, 0, 0, 0);

        var stats = StatCalculator.Compute(Class("dk"), 1, [bonus, other]);

        Assert.Equal(new CharacterStats(131, 36, 16, 3, 13, 8, 1400, 4, 24, 7), stats);
    }

    [Fact]
    public void Compute_EmptyOrNullModifiers_ChangeNothing()
    {
        var plain = StatCalculator.Compute(Class("mago"), 7);

        Assert.Equal(plain, StatCalculator.Compute(Class("mago"), 7, []));
        Assert.Equal(plain, StatCalculator.Compute(Class("mago"), 7, null));
        Assert.Equal(plain, StatCalculator.Compute(Class("mago"), 7, [CharacterStats.Zero]));
    }

    [Fact]
    public void Compute_NegativeModifiers_AreFloored()
    {
        var curse = new CharacterStats(-9999, -9999, -9999, -9999, -9999, -9999, -9999, -9999, -9999, -9999);

        var stats = StatCalculator.Compute(Class("healer"), 30, [curse]);

        Assert.Equal(new CharacterStats(1, 1, 0, 0, 0, 0, 1, 1, 0, 0), stats);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    [InlineData(-1)]
    public void Compute_LevelOutOfRange_Throws(int level)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StatCalculator.Compute(Class("dk"), level));
    }

    [Fact]
    public void Levels_AreOneToThirty()
    {
        Assert.Equal((1, 30), (StatCalculator.MinLevel, StatCalculator.MaxLevel));
        Assert.True(StatCalculator.IsValidLevel(1));
        Assert.True(StatCalculator.IsValidLevel(30));
        Assert.False(StatCalculator.IsValidLevel(0));
        Assert.False(StatCalculator.IsValidLevel(31));
    }

    [Fact]
    public void CharacterStats_SumAndTimes()
    {
        var a = new CharacterStats(1, 2, 3, 4, 5, 6, 7, 8, 9, 10);

        Assert.Equal(a.Times(2), a + a);
        Assert.Equal(a, CharacterStats.Add(a, CharacterStats.Zero));
        Assert.Equal(CharacterStats.Zero, a.Times(0));
    }

    [Theory]
    [InlineData("dk", 1)]
    [InlineData("mago", 17)]
    [InlineData("healer", 30)]
    public void WithModifiers_WithoutModifiers_IsTheSameAsCompute(string classId, int level)
    {
        var cls = Class(classId);
        var raw = cls.Level1 + cls.PerLevel.Times(level - 1);

        Assert.Equal(StatCalculator.Compute(cls, level), StatCalculator.WithModifiers(raw, null));
        Assert.Equal(StatCalculator.Compute(cls, level), StatCalculator.WithModifiers(raw, []));
    }

    [Fact]
    public void WithModifiers_SumsAndAppliesTheFloors()
    {
        var baseStats = new CharacterStats(100, 50, 10, 5, 8, 6, 1500, 1, 20, 10);
        var malus = new CharacterStats(-200, -60, -20, 0, -9, 0, -2000, -5, -30, 0);

        Assert.Equal(
            new CharacterStats(1, 1, 0, 5, 0, 6, 1, 1, 0, 10),
            StatCalculator.WithModifiers(baseStats, [malus]));
        Assert.Equal(
            new CharacterStats(110, 50, 12, 5, 8, 6, 1500, 1, 20, 10),
            StatCalculator.WithModifiers(baseStats, [CharacterStats.Zero with { MaxHp = 10 }, CharacterStats.Zero with { PhysicalAttack = 2 }]));
    }
}
