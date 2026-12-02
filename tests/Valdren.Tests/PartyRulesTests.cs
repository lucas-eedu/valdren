using Valdren.Shared.Parties;

namespace Valdren.Tests;

/// <summary>Regras puras do grupo: divisão da experiência de abate e milésimos do estado.</summary>
public class PartyRulesTests
{
    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(15L)]
    [InlineData(1000L)]
    public void Share_OneMember_IsTheBaseUnchanged(long baseExperience)
    {
        Assert.Equal(baseExperience, PartyRules.ShareBaseExperience(baseExperience, 1));
    }

    [Theory]
    [InlineData(100L, 2, 55L)] // 110 / 2
    [InlineData(100L, 3, 40L)] // 120 / 3
    [InlineData(100L, 5, 28L)] // 140 / 5
    [InlineData(15L, 2, 8L)] // ⌊16,5⌋ = 16 / 2
    [InlineData(19L, 3, 7L)] // ⌊22,8⌋ = 22 / 3 = 7,33
    [InlineData(23L, 5, 6L)] // ⌊32,2⌋ = 32 / 5 = 6,4
    public void Share_FloorOfTheBonusedTotalOverTheMembers(long baseExperience, int members, long expected)
    {
        Assert.Equal(expected, PartyRules.ShareBaseExperience(baseExperience, members));
    }

    [Theory]
    [InlineData(1L, 2)]
    [InlineData(1L, 5)]
    [InlineData(3L, 5)]
    public void Share_IsAtLeastOneWithPositiveBase(long baseExperience, int members)
    {
        Assert.Equal(1L, PartyRules.ShareBaseExperience(baseExperience, members));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void Share_ZeroBase_IsZero(int members)
    {
        Assert.Equal(0L, PartyRules.ShareBaseExperience(0, members));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Share_LessThanOneMember_Throws(int members)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PartyRules.ShareBaseExperience(100, members));
    }

    [Fact]
    public void Share_EachGetsLessThanAloneButTheTotalGrows()
    {
        for (var n = 2; n <= PartyRules.MaxMembers; n++)
        {
            var share = PartyRules.ShareBaseExperience(1000, n);
            Assert.True(share < 1000);
            Assert.True(share * n > 1000);
        }
    }

    [Theory]
    [InlineData(0L, 100L, 0)]
    [InlineData(100L, 100L, 1000)]
    [InlineData(150L, 100L, 1000)]
    [InlineData(50L, 100L, 500)]
    [InlineData(1L, 3L, 334)]
    [InlineData(1L, 100000L, 1)]
    [InlineData(-5L, 100L, 0)]
    [InlineData(10L, 0L, 0)]
    public void Permille_IsClampedAndOnlyZeroGivesZero(long current, long max, int expected)
    {
        Assert.Equal(expected, PartyRules.Permille(current, max));
    }

    [Fact]
    public void Constants_AreTheProvisionalValues()
    {
        Assert.Equal(5, PartyRules.MaxMembers);
        Assert.Equal(TimeSpan.FromSeconds(30), PartyRules.InviteTimeout);
        Assert.Equal(30, PartyRules.ShareRangeTiles);
        Assert.Equal(10, PartyRules.BonusPercentPerExtraMember);
        Assert.Equal(TimeSpan.FromSeconds(1), PartyRules.StateInterval);
    }
}
