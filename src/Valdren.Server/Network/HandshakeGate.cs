using Valdren.Server.Accounts;
using Valdren.Shared;
using Valdren.Shared.Messages;

namespace Valdren.Server.Network;

/// <summary>Estado de uma sessão no handshake.</summary>
public enum HandshakeState
{
    /// <summary>Conectada, esperando o <see cref="ClientHello"/>.</summary>
    AwaitingHello,

    /// <summary>Versão aceita; esperando <see cref="CreateAccountRequest"/> ou <see cref="LoginRequest"/>.</summary>
    AwaitingLogin,

    /// <summary>Pedido de conta entregue ao autenticador; esperando o resultado.</summary>
    Verifying,

    /// <summary>Login aceito; a sessão está dentro do jogo.</summary>
    InGame,

    /// <summary>Recusada ou fechada; o que ainda chegar dela é ignorado.</summary>
    Closing,
}

/// <summary>
/// Handshake de entrada: <see cref="ClientHello"/> com a versão certa dentro
/// de <see cref="DefaultTimeout"/>, depois criação de conta ou login com
/// usuário e senha, até entrar no jogo dentro de <see cref="DefaultLoginTimeout"/>.
/// </summary>
/// <remarks>
/// Uso exclusivo da thread do ciclo: o estado fica numa tabela própria, sem
/// trava, e a rede só é acionada por <see cref="ISessionControl"/>. O hash e o
/// banco nunca rodam aqui: o pedido vai ao <see cref="IAccountAuthenticator"/>
/// e o resultado volta pela fila como <see cref="IncomingCommandKind.AccountCompleted"/>;
/// o gate nunca espera.
/// </remarks>
public sealed class HandshakeGate
{
    /// <summary>Prazo padrão para o <see cref="ClientHello"/> chegar.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Prazo padrão, desde a conexão, para a sessão entrar no jogo. PROVISÓRIO
    /// (ver <c>docs/tecnico/contas.md</c>): sem ele, uma conexão sem login
    /// ficaria aberta para sempre.
    /// </summary>
    public static readonly TimeSpan DefaultLoginTimeout = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Logins errados aceitos por conexão; no último, a sessão recebe
    /// <see cref="RejectReason.TooManyAttempts"/> e é fechada. PROVISÓRIO
    /// (ver <c>docs/tecnico/contas.md</c>).
    /// </summary>
    public const int MaxFailedLogins = 5;

    private readonly IClock _clock;
    private readonly ISessionControl _sessions;
    private readonly IAccountAuthenticator _authenticator;
    private readonly TimeSpan _timeout;
    private readonly TimeSpan _loginTimeout;
    private readonly Dictionary<long, Entry> _entries = new();
    private readonly HashSet<long> _accountsInUse = new();
    private int _inGameCount;

    /// <summary>Cria o handshake.</summary>
    /// <param name="clock">Relógio do ciclo.</param>
    /// <param name="sessions">Controle das sessões na rede.</param>
    /// <param name="authenticator">Quem resolve os pedidos de conta fora do ciclo.</param>
    /// <param name="timeout">Prazo para o <see cref="ClientHello"/>; padrão <see cref="DefaultTimeout"/>.</param>
    /// <param name="loginTimeout">Prazo para entrar no jogo; padrão <see cref="DefaultLoginTimeout"/>.</param>
    public HandshakeGate(
        IClock clock,
        ISessionControl sessions,
        IAccountAuthenticator authenticator,
        TimeSpan? timeout = null,
        TimeSpan? loginTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(authenticator);

        var effective = timeout ?? DefaultTimeout;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(effective, TimeSpan.Zero, nameof(timeout));
        var effectiveLogin = loginTimeout ?? DefaultLoginTimeout;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(effectiveLogin, TimeSpan.Zero, nameof(loginTimeout));

        _clock = clock;
        _sessions = sessions;
        _authenticator = authenticator;
        _timeout = effective;
        _loginTimeout = effectiveLogin;
    }

    /// <summary>Quantidade de sessões dentro do jogo.</summary>
    public int InGameCount => _inGameCount;

    /// <summary>
    /// Trata um item da fila de comandos.
    /// </summary>
    /// <returns>
    /// <c>true</c> quando o item foi tratado aqui; <c>false</c> só para
    /// mensagem de jogo de uma sessão dentro do jogo, que segue para o jogo.
    /// </returns>
    public bool Handle(IncomingCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        switch (command.Kind)
        {
            case IncomingCommandKind.Connected:
                _entries[command.SessionId] = new Entry(_clock.Elapsed);
                return true;

            case IncomingCommandKind.Disconnected:
                if (_entries.Remove(command.SessionId, out var removed))
                {
                    Release(removed);
                }

                return true;

            case IncomingCommandKind.Message:
                return HandleMessage(command.SessionId, command.Message);

            case IncomingCommandKind.AccountCompleted:
                if (command.Account is not null)
                {
                    HandleAccountCompleted(command.SessionId, command.Account);
                }

                return true;

            default:
                return true;
        }
    }

    /// <summary>
    /// Fecha as sessões que estão esperando o <see cref="ClientHello"/> há
    /// pelo menos o prazo dele, e as que não entraram no jogo dentro do prazo
    /// de login. Chamar uma vez por passo, depois de drenar a fila.
    /// </summary>
    public void ExpireTimedOut()
    {
        var now = _clock.Elapsed;
        foreach (var (sessionId, entry) in _entries)
        {
            var waited = now - entry.ConnectedAt;
            if (entry.State == HandshakeState.AwaitingHello && waited >= _timeout)
            {
                entry.State = HandshakeState.Closing;
                _sessions.Disconnect(
                    sessionId,
                    $"handshake não concluído em {_timeout.TotalSeconds:0.##} s");
            }
            else if ((entry.State is HandshakeState.AwaitingLogin or HandshakeState.Verifying) && waited >= _loginTimeout)
            {
                entry.State = HandshakeState.Closing;
                _sessions.Disconnect(
                    sessionId,
                    $"login não concluído em {_loginTimeout.TotalSeconds:0.##} s");
            }
        }
    }

    /// <summary>Lê o estado de handshake da sessão.</summary>
    /// <returns><c>false</c> se a sessão não é conhecida.</returns>
    public bool TryGetState(long sessionId, out HandshakeState state)
    {
        if (_entries.TryGetValue(sessionId, out var entry))
        {
            state = entry.State;
            return true;
        }

        state = default;
        return false;
    }

    /// <summary>
    /// Lê o nome do boneco de uma sessão dentro do jogo: até a tarefa dos
    /// personagens, é o usuário da conta, como foi gravado.
    /// </summary>
    /// <returns><c>false</c> se a sessão não é conhecida ou não está dentro do jogo.</returns>
    public bool TryGetCharacterName(long sessionId, out string? name)
    {
        if (_entries.TryGetValue(sessionId, out var entry) && entry.State == HandshakeState.InGame)
        {
            name = entry.Username;
            return true;
        }

        name = null;
        return false;
    }

    /// <summary>Lê o id da conta de uma sessão dentro do jogo.</summary>
    /// <returns><c>false</c> se a sessão não é conhecida ou não está dentro do jogo.</returns>
    public bool TryGetAccountId(long sessionId, out long accountId)
    {
        if (_entries.TryGetValue(sessionId, out var entry) && entry.State == HandshakeState.InGame)
        {
            accountId = entry.AccountId;
            return true;
        }

        accountId = 0;
        return false;
    }

    /// <summary>Logins errados da sessão até agora.</summary>
    /// <returns><c>false</c> se a sessão não é conhecida.</returns>
    public bool TryGetFailedLogins(long sessionId, out int failedLogins)
    {
        if (_entries.TryGetValue(sessionId, out var entry))
        {
            failedLogins = entry.FailedLogins;
            return true;
        }

        failedLogins = 0;
        return false;
    }

    private bool HandleMessage(long sessionId, IMessage? message)
    {
        if (!_entries.TryGetValue(sessionId, out var entry))
        {
            // Sessão desconhecida: ignorada.
            return true;
        }

        switch (entry.State)
        {
            case HandshakeState.AwaitingHello:
                HandleAwaitingHello(sessionId, entry, message);
                return true;

            case HandshakeState.AwaitingLogin:
                HandleAwaitingLogin(sessionId, entry, message);
                return true;

            case HandshakeState.Verifying:
                // Nada é aceito durante a verificação, nem um segundo pedido.
                Close(sessionId, entry, "mensagem durante a verificação da conta");
                return true;

            case HandshakeState.InGame:
                if (message is ClientHello or CreateAccountRequest or LoginRequest)
                {
                    Close(sessionId, entry, "mensagem de entrada repetida depois do login");
                    return true;
                }

                return false;

            default:
                // Encerrando: o que ainda estava na fila nunca entra no jogo.
                return true;
        }
    }

    private void HandleAwaitingHello(long sessionId, Entry entry, IMessage? message)
    {
        if (message is not ClientHello hello)
        {
            Close(sessionId, entry, "mensagem antes do ClientHello");
            return;
        }

        if (hello.ProtocolVersion != Protocol.Version)
        {
            Reject(sessionId, entry, RejectReason.VersionMismatch,
                $"versão do protocolo {hello.ProtocolVersion}, esperada {Protocol.Version}");
            return;
        }

        entry.State = HandshakeState.AwaitingLogin;
    }

    private void HandleAwaitingLogin(long sessionId, Entry entry, IMessage? message)
    {
        string username;
        string password;
        AccountOperation operation;
        switch (message)
        {
            case CreateAccountRequest create:
                (operation, username, password) = (AccountOperation.CreateAccount, create.Username, create.Password);
                break;
            case LoginRequest login:
                (operation, username, password) = (AccountOperation.Login, login.Username, login.Password);
                break;
            default:
                Close(sessionId, entry, "mensagem fora do login");
                return;
        }

        if (!AccountRules.IsValidUsername(username) || !AccountRules.IsValidPassword(password))
        {
            // Sem consultar o banco; no login, conta como tentativa errada.
            Fail(sessionId, entry, operation, RejectReason.InvalidCredentials);
            return;
        }

        entry.State = HandshakeState.Verifying;
        entry.PendingOperation = operation;
        _authenticator.Begin(sessionId, operation, username, password);
    }

    private void HandleAccountCompleted(long sessionId, AccountOutcome outcome)
    {
        if (!_entries.TryGetValue(sessionId, out var entry) || entry.State != HandshakeState.Verifying)
        {
            // Sessão desconhecida, fechando ou sem pedido em curso: descartado.
            return;
        }

        var operation = entry.PendingOperation;
        entry.State = HandshakeState.AwaitingLogin;

        if (!outcome.Success)
        {
            Fail(sessionId, entry, operation, outcome.Reason);
            return;
        }

        if (operation == AccountOperation.CreateAccount)
        {
            // Criar conta não entra no jogo: o cliente manda o LoginRequest em seguida.
            _sessions.TrySend(sessionId, new AccountResult(AccountOperation.CreateAccount, true, RejectReason.Unknown));
            return;
        }

        // Checado aqui, na thread do ciclo, para cobrir dois logins simultâneos.
        if (outcome.Username is null || !_accountsInUse.Add(outcome.AccountId))
        {
            _sessions.TrySend(sessionId, new AccountResult(AccountOperation.Login, false, RejectReason.AccountInUse));
            return;
        }

        entry.State = HandshakeState.InGame;
        entry.AccountId = outcome.AccountId;
        entry.Username = outcome.Username;
        entry.OwnsAccount = true;
        _inGameCount++;
        _sessions.TrySend(sessionId, new AccountResult(AccountOperation.Login, true, RejectReason.Unknown));
    }

    private void Fail(long sessionId, Entry entry, AccountOperation operation, RejectReason reason)
    {
        if (operation == AccountOperation.Login && reason == RejectReason.InvalidCredentials)
        {
            entry.FailedLogins++;
            if (entry.FailedLogins >= MaxFailedLogins)
            {
                Reject(sessionId, entry, RejectReason.TooManyAttempts,
                    $"{entry.FailedLogins} logins errados na mesma conexão");
                return;
            }
        }

        _sessions.TrySend(sessionId, new AccountResult(operation, false, reason));
    }

    private void Reject(long sessionId, Entry entry, RejectReason reason, string logReason)
    {
        entry.State = HandshakeState.Closing;
        _sessions.SendAndDisconnect(sessionId, new ServerReject(reason), $"handshake recusado: {logReason}");
    }

    private void Close(long sessionId, Entry entry, string reason)
    {
        if (entry.State == HandshakeState.InGame)
        {
            _inGameCount--;
        }

        entry.State = HandshakeState.Closing;
        _sessions.Disconnect(sessionId, reason);
    }

    private void Release(Entry entry)
    {
        if (entry.State == HandshakeState.InGame)
        {
            _inGameCount--;
        }

        // A conta continua reservada enquanto a sessão dona não termina de
        // fechar; só o Disconnected a libera.
        if (entry.OwnsAccount)
        {
            _accountsInUse.Remove(entry.AccountId);
        }
    }

    private sealed class Entry(TimeSpan connectedAt)
    {
        public TimeSpan ConnectedAt { get; } = connectedAt;

        public HandshakeState State { get; set; } = HandshakeState.AwaitingHello;

        public AccountOperation PendingOperation { get; set; }

        public int FailedLogins { get; set; }

        public long AccountId { get; set; }

        public string? Username { get; set; }

        public bool OwnsAccount { get; set; }
    }
}
