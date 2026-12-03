using Valdren.Shared;

namespace Valdren.Tests;

public class AccountFormValidationTests
{
    [Theory]
    [InlineData(null, UsernameProblem.Empty)]
    [InlineData("", UsernameProblem.Empty)]
    [InlineData("ab", UsernameProblem.TooShort)]
    [InlineData("abcdefghijklmnopqrstu", UsernameProblem.TooLong)]
    [InlineData("joão", UsernameProblem.InvalidCharacter)]
    [InlineData("ana maria", UsernameProblem.InvalidCharacter)]
    [InlineData("ana-maria", UsernameProblem.InvalidCharacter)]
    [InlineData("abc", UsernameProblem.None)]
    [InlineData("Ana_Maria_2", UsernameProblem.None)]
    [InlineData("abcdefghijklmnopqrst", UsernameProblem.None)]
    public void CheckUsername_ReportsTheProblem(string? username, UsernameProblem expected)
    {
        Assert.Equal(expected, AccountFormValidation.CheckUsername(username));
    }

    [Theory]
    [InlineData(null, PasswordProblem.Empty)]
    [InlineData("", PasswordProblem.Empty)]
    [InlineData("1234567", PasswordProblem.TooShort)]
    [InlineData("12345678", PasswordProblem.None)]
    [InlineData("senha com espaço e acento", PasswordProblem.None)]
    public void CheckPassword_ReportsTheProblem(string? password, PasswordProblem expected)
    {
        Assert.Equal(expected, AccountFormValidation.CheckPassword(password));
    }

    [Fact]
    public void CheckPassword_TooLong()
    {
        Assert.Equal(PasswordProblem.TooLong,
            AccountFormValidation.CheckPassword(new string('a', AccountRules.PasswordMaxLength + 1)));
        Assert.Equal(PasswordProblem.None,
            AccountFormValidation.CheckPassword(new string('a', AccountRules.PasswordMaxLength)));
    }

    [Theory]
    [InlineData("12345678", null, ConfirmationProblem.Empty)]
    [InlineData("12345678", "", ConfirmationProblem.Empty)]
    [InlineData("12345678", "12345679", ConfirmationProblem.Mismatch)]
    [InlineData("SenhaBoa1", "senhaboa1", ConfirmationProblem.Mismatch)]
    [InlineData("12345678", "12345678", ConfirmationProblem.None)]
    public void CheckConfirmation_ReportsTheProblem(string password, string? confirmation, ConfirmationProblem expected)
    {
        Assert.Equal(expected, AccountFormValidation.CheckConfirmation(password, confirmation));
    }

    [Fact]
    public void CanCreate_OnlyWhenEverythingIsValid()
    {
        Assert.True(AccountFormValidation.CanCreate("lucas", "12345678", "12345678"));
        Assert.False(AccountFormValidation.CanCreate("lu", "12345678", "12345678"));
        Assert.False(AccountFormValidation.CanCreate("lucas", "1234567", "1234567"));
        Assert.False(AccountFormValidation.CanCreate("lucas", "12345678", "12345670"));
        Assert.False(AccountFormValidation.CanCreate("lucas", "12345678", ""));
    }

    public static IEnumerable<object?[]> Usernames() =>
        new[]
        {
            null, "", "a", "ab", "abc", "ABC", "a_1", "___", "123", "joão", "ação", "a b", " abc", "abc ",
            "a-b", "a.b", "é", "Ωmega", "名前名前", "abcdefghijklmnopqrst", "abcdefghijklmnopqrstu",
            new string('x', 50), "tab\tx", "Zz_09",
        }.Select(u => new object?[] { u });

    [Theory]
    [MemberData(nameof(Usernames))]
    public void UsernameNone_MatchesAccountRules(string? username)
    {
        Assert.Equal(
            AccountRules.IsValidUsername(username),
            AccountFormValidation.CheckUsername(username) == UsernameProblem.None);
    }

    public static IEnumerable<object?[]> Passwords() =>
        new[]
        {
            null, "", "a", "1234567", "12345678", "        ", "ação ção", "名前名前名前名前",
            new string('a', AccountRules.PasswordMaxLength), new string('a', AccountRules.PasswordMaxLength + 1),
            new string('b', 300),
        }.Select(p => new object?[] { p });

    [Theory]
    [MemberData(nameof(Passwords))]
    public void PasswordNone_MatchesAccountRules(string? password)
    {
        Assert.Equal(
            AccountRules.IsValidPassword(password),
            AccountFormValidation.CheckPassword(password) == PasswordProblem.None);
    }
}
