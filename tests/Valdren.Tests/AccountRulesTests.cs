using Valdren.Shared;

namespace Valdren.Tests;

public class AccountRulesTests
{
    [Fact]
    public void Limits_AreTheAgreedOnes()
    {
        Assert.Equal(3, AccountRules.UsernameMinLength);
        Assert.Equal(20, AccountRules.UsernameMaxLength);
        Assert.Equal(8, AccountRules.PasswordMinLength);
        Assert.Equal(128, AccountRules.PasswordMaxLength);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("abcdefghijklmnopqrst")]
    [InlineData("Aldric")]
    [InlineData("ALDRIC_42")]
    [InlineData("___")]
    [InlineData("123")]
    public void ValidUsernames_AreAccepted(string username)
    {
        Assert.True(AccountRules.IsValidUsername(username));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("abcdefghijklmnopqrstu")]
    [InlineData("Ana Maria")]
    [InlineData(" Aldric")]
    [InlineData("João")]
    [InlineData("Conceição")]
    [InlineData("Ana-Maria")]
    [InlineData("Ana.Maria")]
    [InlineData("Иван")]
    public void InvalidUsernames_AreRejected(string username)
    {
        Assert.False(AccountRules.IsValidUsername(username));
    }

    [Fact]
    public void NullUsername_IsRejected()
    {
        Assert.False(AccountRules.IsValidUsername(null));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(128)]
    [InlineData(20)]
    public void PasswordWithinLength_IsAccepted(int length)
    {
        Assert.True(AccountRules.IsValidPassword(new string('a', length)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(129)]
    public void PasswordOutsideLength_IsRejected(int length)
    {
        Assert.False(AccountRules.IsValidPassword(new string('a', length)));
    }

    [Theory]
    [InlineData("com espaço")]
    [InlineData("acentuação!")]
    [InlineData("hífen-e-_")]
    [InlineData("        ")]
    public void PasswordAcceptsAnyCharacter(string password)
    {
        Assert.True(AccountRules.IsValidPassword(password));
    }

    [Fact]
    public void NullPassword_IsRejected()
    {
        Assert.False(AccountRules.IsValidPassword(null));
    }

    [Theory]
    [InlineData("Aldric", "ALDRIC")]
    [InlineData("aldric_42", "ALDRIC_42")]
    [InlineData("ALDRIC", "ALDRIC")]
    public void NormalizeUsername_IsUpperInvariant(string username, string expected)
    {
        Assert.Equal(expected, AccountRules.NormalizeUsername(username));
    }
}
