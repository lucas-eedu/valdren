namespace Valdren.Shared;

/// <summary>
/// Dicas em pt-BR mostradas ao vivo abaixo de cada campo do formulário de
/// criação de conta, uma por problema de <see cref="AccountFormValidation"/>.
/// PROVISÓRIO: textos de interface (não de jogo), reunidos aqui para a
/// redação ser trocada num só lugar e para o teste garantir que todo problema
/// tem texto. Os números vêm sempre de <see cref="AccountRules"/>. Resumo em
/// <c>docs/design/2026-12-03-valores-provisorios-login-e-conta.md</c>.
/// </summary>
public static class AccountFormTexts
{
    /// <summary>PROVISÓRIO: usuário vazio.</summary>
    public static readonly string UsernameEmpty =
        $"Use de {AccountRules.UsernameMinLength} a {AccountRules.UsernameMaxLength} letras, números ou _.";

    /// <summary>PROVISÓRIO: usuário curto.</summary>
    public static readonly string UsernameTooShort =
        $"O usuário precisa ter pelo menos {AccountRules.UsernameMinLength} caracteres.";

    /// <summary>PROVISÓRIO: usuário longo.</summary>
    public static readonly string UsernameTooLong =
        $"O usuário pode ter no máximo {AccountRules.UsernameMaxLength} caracteres.";

    /// <summary>PROVISÓRIO: usuário com acento, espaço ou outro caractere fora da regra.</summary>
    public const string UsernameInvalidCharacter = "Use só letras sem acento, números e _.";

    /// <summary>PROVISÓRIO: usuário válido.</summary>
    public const string UsernameValid = "Usuário válido.";

    /// <summary>PROVISÓRIO: senha vazia.</summary>
    public static readonly string PasswordEmpty =
        $"Use de {AccountRules.PasswordMinLength} a {AccountRules.PasswordMaxLength} caracteres.";

    /// <summary>PROVISÓRIO: senha curta.</summary>
    public static readonly string PasswordTooShort =
        $"A senha precisa ter pelo menos {AccountRules.PasswordMinLength} caracteres.";

    /// <summary>PROVISÓRIO: senha longa.</summary>
    public static readonly string PasswordTooLong =
        $"A senha pode ter no máximo {AccountRules.PasswordMaxLength} caracteres.";

    /// <summary>PROVISÓRIO: senha válida.</summary>
    public const string PasswordValid = "Senha válida.";

    /// <summary>PROVISÓRIO: confirmação vazia.</summary>
    public const string ConfirmationEmpty = "Repita a senha.";

    /// <summary>PROVISÓRIO: confirmação diferente da senha.</summary>
    public const string ConfirmationMismatch = "As senhas não conferem.";

    /// <summary>PROVISÓRIO: confirmação igual à senha.</summary>
    public const string ConfirmationValid = "As senhas conferem.";

    /// <summary>Dica do usuário; valor fora do enum cai na dica do campo vazio.</summary>
    public static string For(UsernameProblem problem) => TryGet(problem, out var text) ? text : UsernameEmpty;

    /// <summary>Dica da senha; valor fora do enum cai na dica do campo vazio.</summary>
    public static string For(PasswordProblem problem) => TryGet(problem, out var text) ? text : PasswordEmpty;

    /// <summary>Dica da confirmação; valor fora do enum cai na dica do campo vazio.</summary>
    public static string For(ConfirmationProblem problem) => TryGet(problem, out var text) ? text : ConfirmationEmpty;

    /// <summary>Devolve <c>true</c> só para os valores do enum.</summary>
    public static bool TryGet(UsernameProblem problem, out string text)
    {
        string? found = problem switch
        {
            UsernameProblem.None => UsernameValid,
            UsernameProblem.Empty => UsernameEmpty,
            UsernameProblem.TooShort => UsernameTooShort,
            UsernameProblem.TooLong => UsernameTooLong,
            UsernameProblem.InvalidCharacter => UsernameInvalidCharacter,
            _ => null,
        };

        text = found ?? string.Empty;
        return found is not null;
    }

    /// <summary>Devolve <c>true</c> só para os valores do enum.</summary>
    public static bool TryGet(PasswordProblem problem, out string text)
    {
        string? found = problem switch
        {
            PasswordProblem.None => PasswordValid,
            PasswordProblem.Empty => PasswordEmpty,
            PasswordProblem.TooShort => PasswordTooShort,
            PasswordProblem.TooLong => PasswordTooLong,
            _ => null,
        };

        text = found ?? string.Empty;
        return found is not null;
    }

    /// <summary>Devolve <c>true</c> só para os valores do enum.</summary>
    public static bool TryGet(ConfirmationProblem problem, out string text)
    {
        string? found = problem switch
        {
            ConfirmationProblem.None => ConfirmationValid,
            ConfirmationProblem.Empty => ConfirmationEmpty,
            ConfirmationProblem.Mismatch => ConfirmationMismatch,
            _ => null,
        };

        text = found ?? string.Empty;
        return found is not null;
    }
}
