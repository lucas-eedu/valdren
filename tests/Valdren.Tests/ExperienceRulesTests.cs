using Valdren.Shared.Data;
using Valdren.Shared.Progression;

namespace Valdren.Tests;

/// <summary>
/// Contas puras da progressão (<see cref="ExperienceRules"/>) com a curva
/// real de <c>data/levels.json</c>: 150 para o 2, 400 para o 3, 750 para o 4,
/// 1200 para o 5, 10 % de perda e teto no 30.
/// </summary>
public class ExperienceRulesTests
{
    private static GameData Real => TestGameData.Real;

    private static GameData WithoutCurve { get; } = new(TestGameData.Real.Classes, TestGameData.Real.Monsters);

    [Theory]
    [InlineData(1, 1, 100)]
    [InlineData(1, 5, 100)]
    [InlineData(3, 1, 100)]
    [InlineData(4, 1, 75)]
    [InlineData(5, 1, 50)]
    [InlineData(6, 1, 25)]
    [InlineData(7, 1, 10)]
    [InlineData(30, 1, 10)]
    [InlineData(10, 8, 100)]
    [InlineData(10, 7, 75)]
    public void ReductionPercent_FollowsTheLevelGap(int playerLevel, int monsterLevel, int expected)
    {
        Assert.Equal(expected, ExperienceRules.ReductionPercent(playerLevel, monsterLevel));
    }

    [Theory]
    [InlineData(20, 1, 1, 20)]
    [InlineData(20, 4, 1, 15)]
    [InlineData(20, 5, 1, 10)]
    [InlineData(20, 6, 1, 5)]
    [InlineData(20, 7, 1, 2)]
    [InlineData(25, 5, 2, 18)]
    [InlineData(6, 10, 1, 1)]
    [InlineData(3, 10, 1, 1)]
    [InlineData(0, 10, 1, 0)]
    [InlineData(50, 1, 9, 50)]
    public void KillExperience_RoundsDownWithMinimumOne(long baseExperience, int playerLevel, int monsterLevel, long expected)
    {
        Assert.Equal(expected, ExperienceRules.KillExperience(baseExperience, playerLevel, monsterLevel));
    }

    [Fact]
    public void ApplyGain_BelowNeeded_OnlyAdds()
    {
        Assert.Equal(new ExperienceGain(1, 100, true, 0), ExperienceRules.ApplyGain(Real, 1, 40, 60));
    }

    [Fact]
    public void ApplyGain_ExactlyNeeded_GoesUpOneLevelWithZero()
    {
        Assert.Equal(new ExperienceGain(2, 0, true, 1), ExperienceRules.ApplyGain(Real, 1, 140, 10));
    }

    [Fact]
    public void ApplyGain_PassingNeeded_GoesUpOneLevelWithTheRest()
    {
        Assert.Equal(new ExperienceGain(2, 30, true, 1), ExperienceRules.ApplyGain(Real, 1, 140, 40));
    }

    [Fact]
    public void ApplyGain_BigGain_GoesUpManyLevelsWithTheRest()
    {
        // 150 + 400 + 750 = 1300 até o 4; sobram 50.
        Assert.Equal(new ExperienceGain(4, 50, true, 3), ExperienceRules.ApplyGain(Real, 1, 0, 1350));
    }

    [Fact]
    public void ApplyGain_ReachingTop_StopsAt30WithZero()
    {
        Assert.Equal(new ExperienceGain(30, 0, true, 1), ExperienceRules.ApplyGain(Real, 29, 44_000, 10_000));
        Assert.Equal(new ExperienceGain(30, 0, true, 29), ExperienceRules.ApplyGain(Real, 1, 0, long.MaxValue / 2));
    }

    [Fact]
    public void ApplyGain_AtTop_IsIgnored()
    {
        Assert.Equal(new ExperienceGain(30, 0, false, 0), ExperienceRules.ApplyGain(Real, 30, 0, 500));
        Assert.Equal(new ExperienceGain(30, 0, false, 0), ExperienceRules.ApplyGain(Real, 30, 77, 500));
    }

    [Fact]
    public void ApplyGain_ZeroAmount_ChangesNothing()
    {
        Assert.Equal(new ExperienceGain(3, 20, false, 0), ExperienceRules.ApplyGain(Real, 3, 20, 0));
    }

    [Fact]
    public void ApplyGain_EmptyCurve_ChangesNothing()
    {
        Assert.Equal(new ExperienceGain(1, 0, false, 0), ExperienceRules.ApplyGain(WithoutCurve, 1, 0, 1_000_000));
    }

    [Theory]
    [InlineData(1, 100, 15)]
    [InlineData(5, 1000, 175)]
    [InlineData(5, 100, 100)]
    [InlineData(5, 0, 0)]
    [InlineData(29, 44_949, 4495)]
    public void DeathLoss_IsThePercentOfTheLevelWithoutGoingNegative(int level, long experience, long expected)
    {
        var loss = ExperienceRules.DeathLoss(Real, level, experience);

        Assert.Equal(expected, loss);
        Assert.True(experience - loss >= 0);
    }

    [Theory]
    [InlineData(1, 100)]
    [InlineData(5, 1000)]
    [InlineData(20, 1_000_000)]
    public void DeathLoss_WithMultiplier200_IsTheDoubleOfThePercent(int level, long experience)
    {
        var expected = Math.Min(
            experience, (long)Real.ExperienceToNext(level) * Real.DeathLossPercent(level) * 2 / 100);

        Assert.Equal(expected, ExperienceRules.DeathLoss(Real, level, experience, 200));
        Assert.True(ExperienceRules.DeathLoss(Real, level, experience, 200) >= ExperienceRules.DeathLoss(Real, level, experience));
    }

    [Fact]
    public void DeathLoss_WithMultiplier200_IsLimitedToTheCurrentExperience()
    {
        var normal = ExperienceRules.DeathLoss(Real, 5, 1_000_000);
        var experience = normal + 1;

        Assert.Equal(experience, ExperienceRules.DeathLoss(Real, 5, experience, 200));
        Assert.Equal(0, ExperienceRules.DeathLoss(Real, 5, 0, 200));
    }

    [Fact]
    public void DeathLoss_WithMultiplier200_AtTop_IsZero()
    {
        Assert.Equal(0, ExperienceRules.DeathLoss(Real, 30, 500, 200));
    }

    [Fact]
    public void DeathLoss_AtTop_IsZero()
    {
        Assert.Equal(0, ExperienceRules.DeathLoss(Real, 30, 0));
        Assert.Equal(0, ExperienceRules.DeathLoss(Real, 30, 500));
    }

    [Fact]
    public void DeathLoss_EmptyCurve_IsZero()
    {
        Assert.Equal(0, ExperienceRules.DeathLoss(WithoutCurve, 5, 1000));
    }

    [Fact]
    public void ReductionPercents_AreTheProvisionalTable()
    {
        Assert.Equal([100, 75, 50, 25, 10], ExperienceRules.ReductionPercents);
        Assert.Equal(2, ExperienceRules.FreeLevelGap);
    }
}
