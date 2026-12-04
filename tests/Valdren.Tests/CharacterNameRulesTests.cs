using Valdren.Shared;

namespace Valdren.Tests;

public class CharacterNameRulesTests
{
    [Theory]
    [InlineData("Ana")]
    [InlineData("abcdefghijklmnop")]
    [InlineData("Aldric")]
    [InlineData("ALDRIC")]
    [InlineData("123")]
    [InlineData("Brann42")]
    [InlineData("9Lives")]
    public void IsValid_AcceptsAsciiLettersAndDigitsFrom3To16(string name)
    {
        Assert.True(CharacterNameRules.IsValid(name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Al")]
    [InlineData("abcdefghijklmnopq")]
    [InlineData("Ana Maria")]
    [InlineData(" Ana")]
    [InlineData("João")]
    [InlineData("Conceição")]
    [InlineData("Ana-Maria")]
    [InlineData("Ana_Maria")]
    [InlineData("Ελένη")]
    [InlineData("Иван")]
    [InlineData("Ａｎａ")]
    [InlineData("Ana!")]
    [InlineData("Ana\t")]
    public void IsValid_RejectsOutOfRangeOrOtherCharacters(string? name)
    {
        Assert.False(CharacterNameRules.IsValid(name));
    }

    [Fact]
    public void Limits_Are3And16()
    {
        Assert.Equal(3, CharacterNameRules.MinLength);
        Assert.Equal(16, CharacterNameRules.MaxLength);
    }
}
