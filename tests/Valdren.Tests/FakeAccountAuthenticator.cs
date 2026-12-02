using Valdren.Server.Accounts;
using Valdren.Server.Network;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>Pedido de conta registrado pelo <see cref="FakeAccountAuthenticator"/>.</summary>
public sealed record AccountRequestRecord(long SessionId, AccountOperation Operation, string Username, string Password);

/// <summary>
/// Autenticador falso. Sem fila, só registra os pedidos (o resultado nunca
/// chega sozinho). Com fila, responde na hora, escrevendo o resultado na
/// fila: cria qualquer conta e aceita qualquer login, menos com
/// <see cref="WrongPassword"/>; o id da conta é fixo por usuário (sem
/// diferença de caixa).
/// </summary>
public sealed class FakeAccountAuthenticator : IAccountAuthenticator
{
    /// <summary>Senha que o modo automático trata como errada.</summary>
    public const string WrongPassword = "senha-errada";

    /// <summary>Senha qualquer, válida pelas regras.</summary>
    public const string GoodPassword = "senha-certa-1";

    private readonly CommandQueue? _autoComplete;
    private readonly Dictionary<string, long> _ids = new(StringComparer.OrdinalIgnoreCase);

    public FakeAccountAuthenticator(CommandQueue? autoComplete = null)
    {
        _autoComplete = autoComplete;
    }

    public List<AccountRequestRecord> Requests { get; } = [];

    public void Begin(long sessionId, AccountOperation operation, string username, string password)
    {
        Requests.Add(new AccountRequestRecord(sessionId, operation, username, password));
        if (_autoComplete is null)
        {
            return;
        }

        AccountOutcome outcome;
        if (operation == AccountOperation.CreateAccount)
        {
            outcome = AccountOutcome.Created();
        }
        else if (password == WrongPassword)
        {
            outcome = AccountOutcome.Failed(AccountOperation.Login, RejectReason.InvalidCredentials);
        }
        else
        {
            outcome = AccountOutcome.LoggedIn(IdOf(username), username);
        }

        _autoComplete.TryWrite(IncomingCommand.AccountCompleted(sessionId, outcome));
    }

    public long IdOf(string username)
    {
        if (!_ids.TryGetValue(username, out var id))
        {
            id = 1000 + _ids.Count;
            _ids[username] = id;
        }

        return id;
    }
}
