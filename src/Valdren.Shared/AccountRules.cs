namespace Valdren.Shared;

/// <summary>
/// Regras do usuário e da senha da conta, iguais no cliente e no servidor.
/// Usuário: de <see cref="UsernameMinLength"/> a <see cref="UsernameMaxLength"/>
/// caracteres, só letras ASCII (<c>A-Z</c>, <c>a-z</c>), algarismos
/// (<c>0-9</c>) e sublinhado (<c>_</c>). Senha: de
/// <see cref="PasswordMinLength"/> a <see cref="PasswordMaxLength"/>
/// caracteres, qualquer caractere.
/// </summary>
public static class AccountRules
{
    /// <summary>Tamanho mínimo do usuário, em caracteres.</summary>
    public const int UsernameMinLength = 3;

    /// <summary>Tamanho máximo do usuário, em caracteres.</summary>
    public const int UsernameMaxLength = 20;

    /// <summary>Tamanho mínimo da senha, em caracteres.</summary>
    public const int PasswordMinLength = 8;

    /// <summary>Tamanho máximo da senha, em caracteres.</summary>
    public const int PasswordMaxLength = 128;

    /// <summary>
    /// Diz se o usuário é válido. Nulo, vazio, fora do tamanho ou com qualquer
    /// caractere fora de <c>A-Z</c>, <c>a-z</c>, <c>0-9</c> e <c>_</c>
    /// (espaço, acento, hífen, letra não latina) é inválido.
    /// </summary>
    public static bool IsValidUsername(string? username)
    {
        if (username is null || username.Length < UsernameMinLength || username.Length > UsernameMaxLength)
        {
            return false;
        }

        foreach (var c in username)
        {
            var allowed = c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_';
            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Diz se a senha é válida: só o tamanho conta, e qualquer caractere vale.
    /// Nula é inválida.
    /// </summary>
    public static bool IsValidPassword(string? password) =>
        password is not null
        && password.Length >= PasswordMinLength
        && password.Length <= PasswordMaxLength;

    /// <summary>
    /// Forma normalizada do usuário, usada para a unicidade sem diferença de
    /// caixa: <see cref="string.ToUpperInvariant"/>, segura porque o usuário
    /// válido é só ASCII.
    /// </summary>
    public static string NormalizeUsername(string username)
    {
        ArgumentNullException.ThrowIfNull(username);
        return username.ToUpperInvariant();
    }
}
