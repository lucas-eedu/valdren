using Valdren.Shared.Data;
using Valdren.Shared.Economy;

namespace Valdren.Tests;

/// <summary>A economia mínima (#237): a divisão do ouro do abate e a conferência do item de ouro.</summary>
public class EconomyRulesTests
{
    [Theory]
    [InlineData(2, 1, 3, 6)]
    [InlineData(10, 1, 3, 30)]
    [InlineData(10, 3, 3, 10)]
    [InlineData(10, 4, 3, 7)]
    [InlineData(1, 5, 3, 1)]
    [InlineData(1, 10, 1, 1)]
    [InlineData(0, 1, 3, 3)]
    public void GoldShare_IsLevelTimesPerLevelDividedByEligible_AtLeastOne(int level, int eligible, int perLevel, int expected)
    {
        Assert.Equal(expected, EconomyRules.GoldShare(level, eligible, perLevel));
    }

    [Theory]
    [InlineData(10, 1, 0)]
    [InlineData(10, 1, -2)]
    [InlineData(10, 0, 3)]
    public void GoldShare_IsZero_WhenOffOrWithoutEligible(int level, int eligible, int perLevel)
    {
        Assert.Equal(0, EconomyRules.GoldShare(level, eligible, perLevel));
    }

    [Fact]
    public void GoldPerMonsterLevel_IsTheProvisionalThree()
    {
        Assert.Equal(3, EconomyRules.GoldPerMonsterLevel);
        Assert.Equal("ouro", EconomyRules.GoldItemId);
    }

    [Fact]
    public void GoldItemProblem_IsNull_WithTheRealData()
    {
        Assert.Null(EconomyRules.GoldItemProblem(TestGameData.Real));
    }

    [Fact]
    public void GoldItemProblem_ExplainsMissingGold()
    {
        var data = new GameData([], []);

        var problem = EconomyRules.GoldItemProblem(data);

        Assert.NotNull(problem);
        Assert.Contains("ouro", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void GoldItemProblem_ExplainsGoldOfAnotherType()
    {
        var data = new GameData([], [], items: [new ItemData("ouro", "Ouro", ItemType.Quest, true, 100)]);

        var problem = EconomyRules.GoldItemProblem(data);

        Assert.NotNull(problem);
        Assert.Contains("moeda", problem, StringComparison.Ordinal);
    }
}
