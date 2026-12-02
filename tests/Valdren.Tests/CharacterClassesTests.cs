using Valdren.Shared;

namespace Valdren.Tests;

public class CharacterClassesTests
{
    [Theory]
    [InlineData("dk")]
    [InlineData("arqueiro")]
    [InlineData("mago")]
    [InlineData("healer")]
    public void BaseClasses_AreValid(string classId)
    {
        Assert.True(CharacterClasses.IsValid(classId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("DK")]
    [InlineData("Mago")]
    [InlineData(" dk")]
    [InlineData("dk ")]
    [InlineData("sk")]
    [InlineData("assassino")]
    public void OtherTexts_AreInvalid(string? classId)
    {
        Assert.False(CharacterClasses.IsValid(classId));
    }

    [Fact]
    public void All_HasExactlyTheFourBaseClassesInOrder()
    {
        Assert.Equal(["dk", "arqueiro", "mago", "healer"], CharacterClasses.All);
    }

    [Fact]
    public void MaxCharactersPerAccount_IsFour()
    {
        Assert.Equal(4, CharacterNameRules.MaxCharactersPerAccount);
    }

    [Theory]
    [InlineData("Ana", "ANA")]
    [InlineData("aldric7", "ALDRIC7")]
    public void Normalize_IsInvariantUpperCase(string name, string expected)
    {
        Assert.Equal(expected, CharacterNameRules.Normalize(name));
    }
}
