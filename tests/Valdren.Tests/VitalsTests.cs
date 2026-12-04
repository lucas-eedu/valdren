using Valdren.Shared.Stats;

namespace Valdren.Tests;

/// <summary>Vida e mana atuais e a regeneração em pulsos, só com inteiros.</summary>
public class VitalsTests
{
    /// <summary>Vida 100 e mana 50; regeneração de 2,0/s de vida e 0,5/s de mana.</summary>
    private static readonly CharacterStats Stats = new(100, 50, 0, 0, 0, 0, 1000, 1, 20, 5);

    [Fact]
    public void New_NullValues_AreFull()
    {
        var vitals = Vitals.FromStats(Stats);

        Assert.Equal((100, 100, 50, 50), (vitals.CurrentHp, vitals.MaxHp, vitals.CurrentMp, vitals.MaxMp));
    }

    [Fact]
    public void New_ValuesAboveMax_AreCut_AndNegativeBecomeZero()
    {
        Assert.Equal((100, 50), Current(Vitals.FromStats(Stats, 500, 51)));
        Assert.Equal((0, 0), Current(Vitals.FromStats(Stats, -5, 0)));
    }

    [Fact]
    public void Regen_OutOfCombat_GainsTenthsOverTenPerPulse()
    {
        var vitals = Vitals.FromStats(Stats, 10, 10);

        Assert.True(vitals.ApplyRegenPulse(Stats, inCombat: false));
        Assert.Equal((12, 10), Current(vitals));
        Assert.Equal(20, vitals.MpRegenUnits);

        Assert.True(vitals.ApplyRegenPulse(Stats, inCombat: false));
        Assert.Equal((14, 11), Current(vitals));

        for (var i = 0; i < 8; i++)
        {
            vitals.ApplyRegenPulse(Stats, inCombat: false);
        }

        // Dez pulsos: 20 de vida (2,0/s) e 5 de mana (0,5/s).
        Assert.Equal((30, 15), Current(vitals));
    }

    [Fact]
    public void Regen_InCombat_IsAQuarterWithFractionsAccumulated()
    {
        var vitals = Vitals.FromStats(Stats, 10, 10);

        // Em combate: vida 0,5/s e mana 0,125/s.
        Assert.False(vitals.ApplyRegenPulse(Stats, inCombat: true));
        Assert.Equal((10, 10), Current(vitals));
        Assert.Equal((20, 5), (vitals.HpRegenUnits, vitals.MpRegenUnits));

        Assert.True(vitals.ApplyRegenPulse(Stats, inCombat: true));
        Assert.Equal((11, 10), Current(vitals));

        for (var i = 0; i < 6; i++)
        {
            vitals.ApplyRegenPulse(Stats, inCombat: true);
        }

        // Oito pulsos: 4 de vida e 1 de mana, um quarto do ganho fora de combate.
        Assert.Equal((14, 11), Current(vitals));
    }

    [Fact]
    public void Regen_FractionalRate_AccumulatesAcrossPulses()
    {
        // 1,5/s: 1 ponto num pulso, 2 no seguinte.
        var stats = Stats with { HpRegenTenths = 15 };
        var vitals = Vitals.FromStats(stats, 10, 50);

        vitals.ApplyRegenPulse(stats, inCombat: false);
        Assert.Equal(11, vitals.CurrentHp);
        vitals.ApplyRegenPulse(stats, inCombat: false);
        Assert.Equal(13, vitals.CurrentHp);
    }

    [Fact]
    public void Regen_NeverPassesMax_AndResetsAccumulatorWhenFull()
    {
        var stats = Stats with { HpRegenTenths = 25 };
        var vitals = Vitals.FromStats(stats, 99, 49);

        Assert.True(vitals.ApplyRegenPulse(stats, inCombat: false));
        Assert.Equal((100, 49), Current(vitals));
        Assert.Equal(0, vitals.HpRegenUnits);

        for (var i = 0; i < 4; i++)
        {
            vitals.ApplyRegenPulse(stats, inCombat: false);
        }

        Assert.Equal((100, 50), Current(vitals));
        Assert.Equal((0, 0), (vitals.HpRegenUnits, vitals.MpRegenUnits));
    }

    [Fact]
    public void Regen_Full_ChangesNothing()
    {
        var vitals = Vitals.FromStats(Stats);

        Assert.False(vitals.ApplyRegenPulse(Stats, inCombat: false));
        Assert.Equal((100, 50), Current(vitals));
        Assert.Equal((0, 0), (vitals.HpRegenUnits, vitals.MpRegenUnits));
    }

    [Fact]
    public void Regen_FromZero_GoesUp()
    {
        var vitals = Vitals.FromStats(Stats, 0, 0);

        vitals.ApplyRegenPulse(Stats, inCombat: false);

        Assert.Equal(2, vitals.CurrentHp);
    }

    [Fact]
    public void SetMax_CutsCurrentValues()
    {
        var vitals = Vitals.FromStats(Stats);

        Assert.True(vitals.SetMax(80, 60));
        Assert.Equal((80, 80, 50, 60), (vitals.CurrentHp, vitals.MaxHp, vitals.CurrentMp, vitals.MaxMp));
        Assert.False(vitals.SetMax(80, 60));
    }

    [Fact]
    public void InCombatFactor_IsAQuarterOfOutOfCombat()
    {
        Assert.Equal(Vitals.OutOfCombatFactor, Vitals.InCombatFactor * 4);
        Assert.Equal(Vitals.UnitsPerPoint, Vitals.OutOfCombatFactor * 10);
    }

    [Fact]
    public void TakeDamage_TakesHpAndReportsChange()
    {
        var vitals = new Vitals(100, 50, currentHp: 40);

        Assert.True(vitals.TakeDamage(15));
        Assert.Equal(25, vitals.CurrentHp);
        Assert.Equal(50, vitals.CurrentMp);
        Assert.False(vitals.IsDead);
    }

    [Fact]
    public void TakeDamage_StopsAtZeroAndIsDead()
    {
        var vitals = new Vitals(100, 50, currentHp: 10);

        Assert.True(vitals.TakeDamage(999));
        Assert.Equal(0, vitals.CurrentHp);
        Assert.True(vitals.IsDead);

        Assert.False(vitals.TakeDamage(5));
        Assert.Equal(0, vitals.CurrentHp);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void TakeDamage_ZeroOrNegative_ChangesNothing(int amount)
    {
        var vitals = new Vitals(100, 50, currentHp: 40);

        Assert.False(vitals.TakeDamage(amount));
        Assert.Equal(40, vitals.CurrentHp);
    }

    [Fact]
    public void IsDead_OnlyWithZeroHp()
    {
        Assert.False(new Vitals(100, 50, currentHp: 1).IsDead);
        Assert.True(new Vitals(100, 50, currentHp: 0).IsDead);
    }

    [Fact]
    public void RestoreFull_FillsHpAndMpAndResetsAccumulators()
    {
        var stats = new CharacterStats(100, 50, 0, 0, 0, 0, 1000, 1, 5, 5);
        var vitals = new Vitals(100, 50, currentHp: 10, currentMp: 0);
        vitals.ApplyRegenPulse(stats, inCombat: true);
        Assert.NotEqual(0, vitals.HpRegenUnits);

        Assert.True(vitals.RestoreFull());

        Assert.Equal((100, 50), Current(vitals));
        Assert.Equal((0, 0), (vitals.HpRegenUnits, vitals.MpRegenUnits));
        Assert.False(vitals.IsDead);
    }

    [Fact]
    public void RestoreFull_AlreadyFull_ReportsNoChange()
    {
        var vitals = new Vitals(100, 50);

        Assert.False(vitals.RestoreFull());
        Assert.Equal((100, 50), Current(vitals));
    }

    [Fact]
    public void RestoreFull_FromZero_BringsBackToLife()
    {
        var vitals = new Vitals(30, 1, currentHp: 0);

        vitals.RestoreFull();

        Assert.Equal(30, vitals.CurrentHp);
    }

    [Fact]
    public void TrySpendMp_SpendsOnlyWithEnoughMana()
    {
        var vitals = new Vitals(100, 50, currentMp: 20);

        Assert.True(vitals.TrySpendMp(15));
        Assert.Equal(5, vitals.CurrentMp);
        Assert.False(vitals.TrySpendMp(6));
        Assert.Equal(5, vitals.CurrentMp);
        Assert.True(vitals.TrySpendMp(5));
        Assert.Equal(0, vitals.CurrentMp);
        Assert.True(vitals.TrySpendMp(0));
        Assert.True(vitals.TrySpendMp(-3));
        Assert.Equal(0, vitals.CurrentMp);
    }

    [Fact]
    public void Heal_RaisesUpToTheMaxAndReturnsWhatWasHealed()
    {
        var vitals = new Vitals(100, 50, currentHp: 70);

        Assert.Equal(20, vitals.Heal(20));
        Assert.Equal(90, vitals.CurrentHp);
        Assert.Equal(10, vitals.Heal(500));
        Assert.Equal(100, vitals.CurrentHp);
        Assert.Equal(0, vitals.Heal(5));
        Assert.Equal(0, vitals.Heal(-5));
    }

    [Fact]
    public void Heal_DoesNotBringTheDeadBack()
    {
        var vitals = new Vitals(100, 50, currentHp: 0);

        Assert.Equal(0, vitals.Heal(50));
        Assert.True(vitals.IsDead);
    }

    private static (int Hp, int Mp) Current(Vitals vitals) => (vitals.CurrentHp, vitals.CurrentMp);
}
