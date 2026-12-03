namespace Valdren.Shared;

/// <summary>Problema do usuário digitado no formulário de conta.</summary>
public enum UsernameProblem
{
    /// <summary>Usuário válido.</summary>
    None,

    /// <summary>Campo vazio.</summary>
    Empty,

    /// <summary>Menos caracteres que <see cref="AccountRules.UsernameMinLength"/>.</summary>
    TooShort,

    /// <summary>Mais caracteres que <see cref="AccountRules.UsernameMaxLength"/>.</summary>
    TooLong,

    /// <summary>Algum caractere fora de <c>A-Z</c>, <c>a-z</c>, <c>0-9</c> e <c>_</c>.</summary>
    InvalidCharacter,
}

/// <summary>Problema da senha digitada no formulário de conta.</summary>
public enum PasswordProblem
{
    /// <summary>Senha válida.</summary>
    None,

    /// <summary>Campo vazio.</summary>
    Empty,

    /// <summary>Menos caracteres que <see cref="AccountRules.PasswordMinLength"/>.</summary>
    TooShort,

    /// <summary>Mais caracteres que <see cref="AccountRules.PasswordMaxLength"/>.</summary>
    TooLong,
}

/// <summary>Problema da confirmação da senha no formulário de conta.</summary>
public enum ConfirmationProblem
{
    /// <summary>A confirmação é igual à senha.</summary>
    None,

    /// <summary>Campo vazio.</summary>
    Empty,

    /// <summary>A confirmação é diferente da senha.</summary>
    Mismatch,
}

/// <summary>
/// Validação ao vivo do formulário de conta do cliente, com as mesmas regras
/// de <see cref="AccountRules"/>: diz qual é o problema de cada campo, para a
/// tela mostrar uma dica em vez de só "inválido". <c>None</c> vale exatamente
/// quando <see cref="AccountRules.IsValidUsername"/> ou
/// <see cref="AccountRules.IsValidPassword"/> aceita.
/// </summary>
public static class AccountFormValidation
{
    /// <summary>
    /// Problema do usuário. O caractere inválido é apontado antes do tamanho,
    /// para o acento ou o espaço aparecerem logo na digitação.
    /// </summary>
    public static UsernameProblem CheckUsername(string? username)
    {
        if (string.IsNullOrEmpty(username))
        {
            return UsernameProblem.Empty;
        }

        foreach (var c in username)
        {
            var allowed = c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_';
            if (!allowed)
            {
                return UsernameProblem.InvalidCharacter;
            }
        }

        if (username.Length < AccountRules.UsernameMinLength)
        {
            return UsernameProblem.TooShort;
        }

        if (username.Length > AccountRules.UsernameMaxLength)
        {
            return UsernameProblem.TooLong;
        }

        return UsernameProblem.None;
    }

    /// <summary>Problema da senha: só o tamanho conta, e qualquer caractere vale.</summary>
    public static PasswordProblem CheckPassword(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return PasswordProblem.Empty;
        }

        if (password.Length < AccountRules.PasswordMinLength)
        {
            return PasswordProblem.TooShort;
        }

        if (password.Length > AccountRules.PasswordMaxLength)
        {
            return PasswordProblem.TooLong;
        }

        return PasswordProblem.None;
    }

    /// <summary>
    /// Problema da confirmação: vazia, diferente da senha (comparação exata,
    /// com caixa) ou igual.
    /// </summary>
    public static ConfirmationProblem CheckConfirmation(string? password, string? confirmation)
    {
        if (string.IsNullOrEmpty(confirmation))
        {
            return ConfirmationProblem.Empty;
        }

        return string.Equals(password, confirmation, StringComparison.Ordinal)
            ? ConfirmationProblem.None
            : ConfirmationProblem.Mismatch;
    }

    /// <summary>Diz se o formulário de criação inteiro pode ser enviado.</summary>
    public static bool CanCreate(string? username, string? password, string? confirmation) =>
        CheckUsername(username) == UsernameProblem.None
        && CheckPassword(password) == PasswordProblem.None
        && CheckConfirmation(password, confirmation) == ConfirmationProblem.None;
}
