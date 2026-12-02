using Valdren.Shared.Messages;

namespace Valdren.Server.Accounts;

/// <summary>
/// Resultado de um pedido de conta, levado do serviço ao ciclo pela fila de
/// comandos. Nunca carrega a senha.
/// </summary>
/// <param name="Operation">Operação pedida.</param>
/// <param name="Success">Se deu certo.</param>
/// <param name="Reason">Motivo da falha; <see cref="RejectReason.Unknown"/> no sucesso ou em erro interno.</param>
/// <param name="AccountId">Id da conta, no login com sucesso.</param>
/// <param name="Username">Usuário como foi gravado, no login com sucesso.</param>
public sealed record AccountOutcome(
    AccountOperation Operation,
    bool Success,
    RejectReason Reason,
    long AccountId = 0,
    string? Username = null)
{
    /// <summary>Conta criada.</summary>
    public static AccountOutcome Created() => new(AccountOperation.CreateAccount, true, RejectReason.Unknown);

    /// <summary>Login aceito para a conta.</summary>
    public static AccountOutcome LoggedIn(long accountId, string username) =>
        new(AccountOperation.Login, true, RejectReason.Unknown, accountId, username);

    /// <summary>Falha com o motivo.</summary>
    public static AccountOutcome Failed(AccountOperation operation, RejectReason reason) =>
        new(operation, false, reason);
}
