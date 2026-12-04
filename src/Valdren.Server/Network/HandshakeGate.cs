using System.Diagnostics.CodeAnalysis;
using Valdren.Server.Accounts;
using Valdren.Server.Characters;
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

    /// <summary>
    /// Login aceito; esperando <see cref="ListCharactersRequest"/>,
    /// <see cref="CreateCharacterRequest"/>, <see cref="DeleteCharacterRequest"/>
    /// ou <see cref="EnterWorldRequest"/>. Criar, apagar (com sucesso ou não) e
    /// entrar recusado voltam a este estado.
    /// </summary>
    SelectingCharacter,

    /// <summary>Pedido de personagem entregue ao serviço; esperando o resultado.</summary>
    CharacterPending,

    /// <summary>Entrou no mundo com um personagem.</summary>
    InGame,

    /// <summary>Recusada ou fechada; o que ainda chegar dela é ignorado.</summary>
    Closing,
}

/// <summary>
/// Handshake de entrada: <see cref="ClientHello"/> com a versão certa dentro
/// de <see cref="DefaultTimeout"/>, depois criação de conta ou login com
/// usuário e senha dentro de <see cref="DefaultLoginTimeout"/>, e então a
/// seleção de personagem (listar, criar, entrar) dentro de
/// <see cref="DefaultCharacterSelectTimeout"/>. Só a entrada com personagem
/// põe a sessão no jogo.
/// </summary>
/// <remarks>
/// Uso exclusivo da thread do ciclo: o estado fica numa tabela própria, sem
/// trava, e a rede só é acionada por <see cref="ISessionControl"/>. O hash e o
/// banco nunca rodam aqui: o pedido de conta vai ao <see cref="IAccountAuthenticator"/>
/// e o de personagem ao <see cref="ICharacterRequests"/>, e o resultado volta
/// pela fila como <see cref="IncomingCommandKind.AccountCompleted"/> ou
/// <see cref="IncomingCommandKind.CharacterCompleted"/>; o gate nunca espera.
/// </remarks>
public sealed class HandshakeGate
{
    /// <summary>Prazo padrão para o <see cref="ClientHello"/> chegar.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Prazo padrão, desde a conexão, para o login ser aceito. PROVISÓRIO
    /// (ver <c>docs/tecnico/contas.md</c>): sem ele, uma conexão sem login
    /// ficaria aberta para sempre.
    /// </summary>
    public static readonly TimeSpan DefaultLoginTimeout = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Prazo padrão, desde o login aceito, para entrar no mundo com um
    /// personagem. PROVISÓRIO (ver <c>docs/tecnico/personagens.md</c>): sem
    /// ele, uma sessão autenticada ficaria aberta para sempre fora do mundo.
    /// </summary>
    public static readonly TimeSpan DefaultCharacterSelectTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Logins errados aceitos por conexão; no último, a sessão recebe
    /// <see cref="RejectReason.TooManyAttempts"/> e é fechada. PROVISÓRIO
    /// (ver <c>docs/tecnico/contas.md</c>).
    /// </summary>
    public const int MaxFailedLogins = 5;

    private readonly IClock _clock;
    private readonly ISessionControl _sessions;
    private readonly IAccountAuthenticator _authenticator;
    private readonly ICharacterRequests _characters;
    private readonly TimeSpan _timeout;
    private readonly TimeSpan _loginTimeout;
    private readonly TimeSpan _selectTimeout;
    private readonly Dictionary<long, Entry> _entries = new();
    private readonly HashSet<long> _accountsInUse = new();
    private readonly CharacterReservations _charactersInUse;
    private int _inGameCount;

    /// <summary>Cria o handshake.</summary>
    /// <param name="clock">Relógio do ciclo.</param>
    /// <param name="sessions">Controle das sessões na rede.</param>
    /// <param name="authenticator">Quem resolve os pedidos de conta fora do ciclo.</param>
    /// <param name="characters">Quem resolve os pedidos de personagem fora do ciclo.</param>
    /// <param name="timeout">Prazo para o <see cref="ClientHello"/>; padrão <see cref="DefaultTimeout"/>.</param>
    /// <param name="loginTimeout">Prazo para o login; padrão <see cref="DefaultLoginTimeout"/>.</param>
    /// <param name="characterSelectTimeout">
    /// Prazo, desde o login, para entrar com personagem; padrão <see cref="DefaultCharacterSelectTimeout"/>.
    /// </param>
    /// <param name="reservations">
    /// Reserva dos personagens no mundo, compartilhada com o
    /// <see cref="CharacterService"/>; nula cria uma nova.
    /// </param>
    public HandshakeGate(
        IClock clock,
        ISessionControl sessions,
        IAccountAuthenticator authenticator,
        ICharacterRequests characters,
        TimeSpan? timeout = null,
        TimeSpan? loginTimeout = null,
        TimeSpan? characterSelectTimeout = null,
        CharacterReservations? reservations = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(authenticator);
        ArgumentNullException.ThrowIfNull(characters);

        var effective = timeout ?? DefaultTimeout;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(effective, TimeSpan.Zero, nameof(timeout));
        var effectiveLogin = loginTimeout ?? DefaultLoginTimeout;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(effectiveLogin, TimeSpan.Zero, nameof(loginTimeout));
        var effectiveSelect = characterSelectTimeout ?? DefaultCharacterSelectTimeout;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            effectiveSelect, TimeSpan.Zero, nameof(characterSelectTimeout));

        _clock = clock;
        _sessions = sessions;
        _authenticator = authenticator;
        _characters = characters;
        _timeout = effective;
        _loginTimeout = effectiveLogin;
        _selectTimeout = effectiveSelect;
        _charactersInUse = reservations ?? new CharacterReservations();
    }

    /// <summary>Quantidade de sessões dentro do jogo (com personagem).</summary>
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

            case IncomingCommandKind.CharacterCompleted:
                if (command.Character is not null)
                {
                    HandleCharacterCompleted(command.SessionId, command.Character);
                }

                return true;

            default:
                return true;
        }
    }

    /// <summary>
    /// Fecha as sessões que estão esperando o <see cref="ClientHello"/> há
    /// pelo menos o prazo dele, as que não tiveram o login aceito dentro do
    /// prazo de login (desde a conexão) e as que não entraram com personagem
    /// dentro do prazo da seleção (desde o login). Chamar uma vez por passo,
    /// depois de drenar a fila.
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
            else if ((entry.State is HandshakeState.SelectingCharacter or HandshakeState.CharacterPending)
                     && now - entry.LoggedInAt >= _selectTimeout)
            {
                entry.State = HandshakeState.Closing;
                _sessions.Disconnect(
                    sessionId,
                    $"seleção de personagem não concluída em {_selectTimeout.TotalSeconds:0.##} s");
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

    /// <summary>Lê o nome do personagem de uma sessão dentro do jogo.</summary>
    /// <returns><c>false</c> se a sessão não é conhecida ou não está dentro do jogo.</returns>
    public bool TryGetCharacterName(long sessionId, out string? name)
    {
        if (TryGetCharacter(sessionId, out var character))
        {
            name = character.Name;
            return true;
        }

        name = null;
        return false;
    }

    /// <summary>
    /// Lê o personagem com que a sessão entrou no jogo, como foi carregado do banco.
    /// </summary>
    /// <returns><c>false</c> se a sessão não é conhecida ou não está dentro do jogo.</returns>
    public bool TryGetCharacter(long sessionId, [NotNullWhen(true)] out LoadedCharacter? character)
    {
        if (_entries.TryGetValue(sessionId, out var entry)
            && entry.State == HandshakeState.InGame
            && entry.Character is not null)
        {
            character = entry.Character;
            return true;
        }

        character = null;
        return false;
    }

    /// <summary>Lê o id da conta de uma sessão com login aceito (selecionando personagem ou dentro do jogo).</summary>
    /// <returns><c>false</c> se a sessão não é conhecida ou não tem login aceito.</returns>
    public bool TryGetAccountId(long sessionId, out long accountId)
    {
        if (_entries.TryGetValue(sessionId, out var entry)
            && entry.State is HandshakeState.SelectingCharacter or HandshakeState.CharacterPending or HandshakeState.InGame)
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

    private static bool IsEntryMessage(IMessage? message) =>
        message is ClientHello or CreateAccountRequest or LoginRequest
            or ListCharactersRequest or CreateCharacterRequest or EnterWorldRequest or DeleteCharacterRequest
            or StatusRequest;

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

            case HandshakeState.SelectingCharacter:
                HandleSelectingCharacter(sessionId, entry, message);
                return true;

            case HandshakeState.CharacterPending:
                // Nada é aceito durante um pedido de personagem, nem um segundo pedido.
                Close(sessionId, entry, "mensagem durante um pedido de personagem");
                return true;

            case HandshakeState.InGame:
                if (IsEntryMessage(message))
                {
                    Close(sessionId, entry, "mensagem de entrada repetida dentro do jogo");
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
        if (message is StatusRequest)
        {
            // Consulta do launcher: responde a versão e encerra, sem login,
            // sem banco e sem contar como tentativa de login.
            entry.State = HandshakeState.Closing;
            _sessions.SendAndDisconnect(
                sessionId, new ServerStatusReply(Protocol.Version), "consulta de status respondida");
            return;
        }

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

    private void HandleSelectingCharacter(long sessionId, Entry entry, IMessage? message)
    {
        switch (message)
        {
            case ListCharactersRequest:
                entry.State = HandshakeState.CharacterPending;
                entry.PendingCharacter = CharacterRequestKind.List;
                _characters.BeginList(sessionId, entry.AccountId);
                break;

            case CreateCharacterRequest create:
                entry.State = HandshakeState.CharacterPending;
                entry.PendingCharacter = CharacterRequestKind.Create;
                _characters.BeginCreate(sessionId, entry.AccountId, create.Name, create.ClassId, create.Look);
                break;

            case EnterWorldRequest enter:
                entry.State = HandshakeState.CharacterPending;
                entry.PendingCharacter = CharacterRequestKind.Enter;
                _characters.BeginEnter(sessionId, entry.AccountId, enter.Name);
                break;

            case DeleteCharacterRequest delete:
                entry.State = HandshakeState.CharacterPending;
                entry.PendingCharacter = CharacterRequestKind.Delete;
                _characters.BeginDelete(sessionId, entry.AccountId, delete.Name, delete.ConfirmName);
                break;

            default:
                Close(sessionId, entry, "mensagem fora da seleção de personagem");
                break;
        }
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

        // Login aceito não entra no mundo: a sessão passa a escolher o personagem.
        entry.State = HandshakeState.SelectingCharacter;
        entry.AccountId = outcome.AccountId;
        entry.OwnsAccount = true;
        entry.LoggedInAt = _clock.Elapsed;
        _sessions.TrySend(sessionId, new AccountResult(AccountOperation.Login, true, RejectReason.Unknown));
    }

    private void HandleCharacterCompleted(long sessionId, CharacterOutcome outcome)
    {
        if (!_entries.TryGetValue(sessionId, out var entry)
            || entry.State != HandshakeState.CharacterPending
            || entry.PendingCharacter != outcome.Kind)
        {
            // Sessão desconhecida, fechando, sem pedido em curso ou resultado de outro pedido: descartado.
            return;
        }

        entry.State = HandshakeState.SelectingCharacter;

        switch (outcome.Kind)
        {
            case CharacterRequestKind.List:
                if (!outcome.Success || outcome.Characters is null)
                {
                    // Não há resposta de erro para a listagem: sem ela, o
                    // cliente não sabe o que escolher, então a sessão fecha.
                    Reject(sessionId, entry, RejectReason.Unknown, "falha ao listar os personagens");
                    return;
                }

                _sessions.TrySend(sessionId, new CharacterList(outcome.Characters.ToArray()));
                return;

            case CharacterRequestKind.Create:
                _sessions.TrySend(sessionId, new CharacterResult(CharacterOperation.Create, outcome.Success, outcome.Reason));
                return;

            case CharacterRequestKind.Enter:
                EnterWorld(sessionId, entry, outcome);
                return;

            case CharacterRequestKind.Delete:
                if (!outcome.Success || outcome.Characters is null)
                {
                    var reason = outcome.Success ? RejectReason.Unknown : outcome.Reason;
                    _sessions.TrySend(sessionId, new CharacterResult(CharacterOperation.Delete, false, reason));
                    return;
                }

                // Sucesso: o resultado e, logo depois, a lista sem o personagem apagado.
                _sessions.TrySend(sessionId, new CharacterResult(CharacterOperation.Delete, true, RejectReason.Unknown));
                _sessions.TrySend(sessionId, new CharacterList(outcome.Characters.ToArray()));
                return;
        }
    }

    private void EnterWorld(long sessionId, Entry entry, CharacterOutcome outcome)
    {
        if (!outcome.Success || outcome.Character is not { } character)
        {
            var reason = outcome.Success ? RejectReason.Unknown : outcome.Reason;
            _sessions.TrySend(sessionId, new CharacterResult(CharacterOperation.Enter, false, reason));
            return;
        }

        // Checado aqui, na thread do ciclo, como a conta em uso.
        if (!_charactersInUse.TryReserve(character.Id))
        {
            _sessions.TrySend(sessionId, new CharacterResult(CharacterOperation.Enter, false, RejectReason.CharacterInUse));
            return;
        }

        entry.State = HandshakeState.InGame;
        entry.Character = character;
        entry.OwnsCharacter = true;
        _inGameCount++;
        _sessions.TrySend(sessionId, new CharacterResult(CharacterOperation.Enter, true, RejectReason.Unknown));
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
        if (entry.State == HandshakeState.InGame)
        {
            _inGameCount--;
        }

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

        // A conta e o personagem continuam reservados enquanto a sessão dona
        // não termina de fechar; só o Disconnected os libera.
        if (entry.OwnsAccount)
        {
            _accountsInUse.Remove(entry.AccountId);
        }

        if (entry.OwnsCharacter && entry.Character is not null)
        {
            _charactersInUse.Release(entry.Character.Id);
        }
    }

    private sealed class Entry(TimeSpan connectedAt)
    {
        public TimeSpan ConnectedAt { get; } = connectedAt;

        public HandshakeState State { get; set; } = HandshakeState.AwaitingHello;

        public AccountOperation PendingOperation { get; set; }

        public CharacterRequestKind PendingCharacter { get; set; }

        public int FailedLogins { get; set; }

        public long AccountId { get; set; }

        public bool OwnsAccount { get; set; }

        public TimeSpan LoggedInAt { get; set; }

        public LoadedCharacter? Character { get; set; }

        public bool OwnsCharacter { get; set; }
    }
}
