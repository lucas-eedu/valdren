using Valdren.Shared;

namespace Valdren.Tests;

public class AccountFormTextsTests
{
    [Fact]
    public void EveryUsernameProblem_HasExplicitNonEmptyText()
    {
        foreach (var problem in Enum.GetValues<UsernameProblem>())
        {
            Assert.True(AccountFormTexts.TryGet(problem, out var text), $"Sem texto para {problem}.");
            Assert.False(string.IsNullOrWhiteSpace(text), $"Texto vazio para {problem}.");
            Assert.Equal(text, AccountFormTexts.For(problem));
        }
    }

    [Fact]
    public void EveryPasswordProblem_HasExplicitNonEmptyText()
    {
        foreach (var problem in Enum.GetValues<PasswordProblem>())
        {
            Assert.True(AccountFormTexts.TryGet(problem, out var text), $"Sem texto para {problem}.");
            Assert.False(string.IsNullOrWhiteSpace(text), $"Texto vazio para {problem}.");
            Assert.Equal(text, AccountFormTexts.For(problem));
        }
    }

    [Fact]
    public void EveryConfirmationProblem_HasExplicitNonEmptyText()
    {
        foreach (var problem in Enum.GetValues<ConfirmationProblem>())
        {
            Assert.True(AccountFormTexts.TryGet(problem, out var text), $"Sem texto para {problem}.");
            Assert.False(string.IsNullOrWhiteSpace(text), $"Texto vazio para {problem}.");
            Assert.Equal(text, AccountFormTexts.For(problem));
        }
    }

    [Fact]
    public void ValuesOutsideEnums_FallBackToEmptyFieldText()
    {
        Assert.False(AccountFormTexts.TryGet((UsernameProblem)250, out _));
        Assert.Equal(AccountFormTexts.For(UsernameProblem.Empty), AccountFormTexts.For((UsernameProblem)250));
        Assert.False(AccountFormTexts.TryGet((PasswordProblem)250, out _));
        Assert.Equal(AccountFormTexts.For(PasswordProblem.Empty), AccountFormTexts.For((PasswordProblem)250));
        Assert.False(AccountFormTexts.TryGet((ConfirmationProblem)250, out _));
        Assert.Equal(AccountFormTexts.For(ConfirmationProblem.Empty), AccountFormTexts.For((ConfirmationProblem)250));
    }

    [Fact]
    public void Texts_CiteTheCurrentLimits()
    {
        var usernameMin = AccountRules.UsernameMinLength.ToString();
        var usernameMax = AccountRules.UsernameMaxLength.ToString();
        var passwordMin = AccountRules.PasswordMinLength.ToString();
        var passwordMax = AccountRules.PasswordMaxLength.ToString();

        Assert.Contains(usernameMin, AccountFormTexts.For(UsernameProblem.Empty));
        Assert.Contains(usernameMax, AccountFormTexts.For(UsernameProblem.Empty));
        Assert.Contains(usernameMin, AccountFormTexts.For(UsernameProblem.TooShort));
        Assert.Contains(usernameMax, AccountFormTexts.For(UsernameProblem.TooLong));
        Assert.Contains(passwordMin, AccountFormTexts.For(PasswordProblem.Empty));
        Assert.Contains(passwordMax, AccountFormTexts.For(PasswordProblem.Empty));
        Assert.Contains(passwordMin, AccountFormTexts.For(PasswordProblem.TooShort));
        Assert.Contains(passwordMax, AccountFormTexts.For(PasswordProblem.TooLong));
    }
}
