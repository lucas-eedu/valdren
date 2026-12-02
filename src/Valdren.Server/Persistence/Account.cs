namespace Valdren.Server.Persistence;

/// <summary>
/// Conta de jogador: usuário e hash da senha (Argon2id). Sem e-mail.
/// </summary>
public sealed class Account
{
    /// <summary>Id da conta, gerado pelo banco (identidade).</summary>
    public long Id { get; set; }

    /// <summary>Usuário como o jogador digitou ao criar a conta.</summary>
    public required string Username { get; set; }

    /// <summary>
    /// Usuário em maiúsculas (<c>AccountRules.NormalizeUsername</c>), com índice
    /// único: é ele que garante a unicidade sem diferença de caixa.
    /// </summary>
    public required string NormalizedUsername { get; set; }

    /// <summary>Hash da senha no formato do <c>PasswordHasher</c>, com os parâmetros.</summary>
    public required string PasswordHash { get; set; }

    /// <summary>Momento da criação, em UTC.</summary>
    public DateTimeOffset CreatedAt { get; set; }
}
