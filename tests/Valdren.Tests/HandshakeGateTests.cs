using Valdren.Server.Accounts;
using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Shared;
using Valdren.Shared.Appearance;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// Testes do handshake sem socket nem banco: o tempo vem do
/// <see cref="FakeClock"/>, a rede é um <see cref="ISessionControl"/> falso que
/// só registra o pedido e o autenticador só registra os pedidos; o resultado
/// de cada pedido é entregue à mão, como o item que a fila traria.
/// </summary>
public class HandshakeGateTests
{
    private const string Password = "senha-boa-1";

    private readonly FakeClock _clock = new();
    private readonly FakeSessionControl _sessions = new();
    private readonly FakeAccountAuthenticator _authenticator = new();
    private readonly FakeCharacterRequests _characters = new();
    private readonly HandshakeGate _gate;

    public HandshakeGateTests()
    {
        _gate = new HandshakeGate(_clock, _sessions, _authenticator, _characters);
    }

    private void Connect(long id) => Assert.True(_gate.Handle(IncomingCommand.Connected(id)));

    private bool Receive(long id, IMessage message) => _gate.Handle(IncomingCommand.Received(id, message));

    private void Hello(long id, int version = Protocol.Version) =>
        Assert.True(Receive(id, new ClientHello(version)));

    private void Login(long id, string username, string password = Password) =>
        Assert.True(Receive(id, new LoginRequest(username, password)));

    private void Create(long id, string username, string password = Password) =>
        Assert.True(Receive(id, new CreateAccountRequest(username, password)));

    private void Complete(long id, AccountOutcome outcome) =>
        Assert.True(_gate.Handle(IncomingCommand.AccountCompleted(id, outcome)));

    private void Disconnected(long id) => Assert.True(_gate.Handle(IncomingCommand.Disconnected(id, "teste")));

    private static AccountOutcome WrongCredentials() =>
        AccountOutcome.Failed(AccountOperation.Login, RejectReason.InvalidCredentials);

    private void CompleteCharacter(long id, CharacterOutcome outcome) =>
        Assert.True(_gate.Handle(IncomingCommand.CharacterCompleted(id, outcome)));

    private static LoadedCharacter CharacterOf(long characterId, string name) =>
        new(characterId, name, "dk", 1, 0, "vila-de-tharn", 3, 3);

    /// <summary>Conecta, manda a versão e entra com a conta, sem escolher personagem.</summary>
    private void LogIn(long id, long accountId, string username)
    {
        Connect(id);
        Hello(id);
        Login(id, username);
        Complete(id, AccountOutcome.LoggedIn(accountId, username));
        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(id));
    }

    /// <summary>Entra com a conta e com o personagem de id <c>accountId * 10</c>, de nome igual ao usuário.</summary>
    private void EnterGame(long id, long accountId, string username)
    {
        LogIn(id, accountId, username);
        Assert.True(Receive(id, new EnterWorldRequest(username)));
        CompleteCharacter(id, CharacterOutcome.Entered(CharacterOf(accountId * 10, username)));
        Assert.Equal(HandshakeState.InGame, StateOf(id));
    }

    private HandshakeState StateOf(long id)
    {
        Assert.True(_gate.TryGetState(id, out var state));
        return state;
    }

    private void AssertRejected(long id, RejectReason reason)
    {
        var sent = Assert.Single(_sessions.SendAndDisconnects);
        Assert.Equal(id, sent.SessionId);
        Assert.Equal(new ServerReject(reason), sent.Message);
        Assert.Null(((ServerReject)sent.Message).Detail);
        Assert.Empty(_sessions.Disconnects);
        Assert.Equal(HandshakeState.Closing, StateOf(id));
        Assert.False(_gate.TryGetCharacterName(id, out _));
    }

    private void AssertClosedWithoutReply(long id)
    {
        var closed = Assert.Single(_sessions.Disconnects);
        Assert.Equal(id, closed.SessionId);
        Assert.Empty(_sessions.SendAndDisconnects);
        Assert.Equal(HandshakeState.Closing, StateOf(id));
    }

    [Fact]
    public void Connected_StartsAwaitingHello()
    {
        Connect(1);

        Assert.Equal(HandshakeState.AwaitingHello, StateOf(1));
        Assert.Equal(0, _gate.InGameCount);
    }

    [Fact]
    public void ValidHello_AwaitsLoginAndSendsNothing()
    {
        Connect(1);

        Hello(1);

        Assert.Equal(HandshakeState.AwaitingLogin, StateOf(1));
        Assert.False(_gate.TryGetCharacterName(1, out _));
        Assert.Equal(0, _gate.InGameCount);
        Assert.Empty(_sessions.Sends);
        Assert.Empty(_sessions.SendAndDisconnects);
        Assert.Empty(_sessions.Disconnects);
    }

    [Fact]
    public void WrongVersion_IsRejectedWithVersionMismatch()
    {
        Connect(1);

        Hello(1, Protocol.Version + 1);

        AssertRejected(1, RejectReason.VersionMismatch);
        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void MessageBeforeHello_ClosesWithoutReply()
    {
        Connect(1);

        Assert.True(Receive(1, new MoveIntent(Direction.North)));

        AssertClosedWithoutReply(1);
        Assert.Empty(_sessions.Sends);
        Assert.Equal(0, _gate.InGameCount);
    }

    [Fact]
    public void LoginBeforeHello_ClosesWithoutCallingAuthenticator()
    {
        Connect(1);

        Login(1, "Aldric");

        AssertClosedWithoutReply(1);
        Assert.Empty(_authenticator.Requests);
    }

    [Fact]
    public void StatusRequest_OnNewSession_RepliesVersionAndCloses()
    {
        Connect(1);

        Assert.True(Receive(1, new StatusRequest()));

        var sent = Assert.Single(_sessions.SendAndDisconnects);
        Assert.Equal(1, sent.SessionId);
        Assert.Equal(new ServerStatusReply(Protocol.Version), sent.Message);
        Assert.Empty(_sessions.Sends);
        Assert.Empty(_sessions.Disconnects);
        Assert.Equal(HandshakeState.Closing, StateOf(1));
        Assert.Empty(_authenticator.Requests);
        Assert.Empty(_characters.Requests);
        Assert.True(_gate.TryGetFailedLogins(1, out var failed));
        Assert.Equal(0, failed);
        Assert.Equal(0, _gate.InGameCount);
    }

    [Fact]
    public void StatusRequest_AfterHello_Closes()
    {
        Connect(1);
        Hello(1);

        Assert.True(Receive(1, new StatusRequest()));

        AssertClosedWithoutReply(1);
        Assert.Empty(_sessions.Sends);
        Assert.Empty(_authenticator.Requests);
    }

    [Fact]
    public void StatusRequest_WhileSelectingCharacter_Closes()
    {
        LogIn(1, 10, "Aldric");

        Assert.True(Receive(1, new StatusRequest()));

        AssertClosedWithoutReply(1);
        Assert.Empty(_characters.Requests);
    }

    [Fact]
    public void StatusRequest_InGame_Closes()
    {
        EnterGame(1, 10, "Aldric");
        Assert.Equal(1, _gate.InGameCount);

        Assert.True(Receive(1, new StatusRequest()));

        AssertClosedWithoutReply(1);
        Assert.Equal(0, _gate.InGameCount);
    }

    [Theory]
    [MemberData(nameof(NonAccountMessages))]
    public void OtherMessageWhileAwaitingLogin_Closes(IMessage message)
    {
        Connect(1);
        Hello(1);

        Assert.True(Receive(1, message));

        AssertClosedWithoutReply(1);
        Assert.Empty(_authenticator.Requests);
    }

    public static TheoryData<IMessage> NonAccountMessages() =>
        new() { new MoveIntent(Direction.East), new ClientHello(Protocol.Version) };

    [Fact]
    public void ValidLogin_GoesToVerifyingAndHandsRequestToAuthenticator()
    {
        Connect(1);
        Hello(1);

        Login(1, "Aldric");

        Assert.Equal(HandshakeState.Verifying, StateOf(1));
        Assert.Equal(
            new AccountRequestRecord(1, AccountOperation.Login, "Aldric", Password),
            Assert.Single(_authenticator.Requests));
        Assert.Empty(_sessions.Sends);
        Assert.Equal(0, _gate.InGameCount);
    }

    [Fact]
    public void ValidCreate_GoesToVerifyingAndHandsRequestToAuthenticator()
    {
        Connect(1);
        Hello(1);

        Create(1, "Nova_Conta");

        Assert.Equal(HandshakeState.Verifying, StateOf(1));
        Assert.Equal(
            new AccountRequestRecord(1, AccountOperation.CreateAccount, "Nova_Conta", Password),
            Assert.Single(_authenticator.Requests));
    }

    [Theory]
    [InlineData("ab", Password)]
    [InlineData("nome com espaco", Password)]
    [InlineData("João", Password)]
    [InlineData("Aldric", "curta")]
    [InlineData("Aldric", "")]
    public void LoginOutsideRules_RespondsInvalidCredentialsWithoutAuthenticatorAndCountsAttempt(string username, string password)
    {
        Connect(1);
        Hello(1);

        Login(1, username, password);

        Assert.Empty(_authenticator.Requests);
        Assert.Equal(
            new IServerMessage[] { new AccountResult(AccountOperation.Login, false, RejectReason.InvalidCredentials) },
            _sessions.SentTo(1));
        Assert.Equal(HandshakeState.AwaitingLogin, StateOf(1));
        Assert.True(_gate.TryGetFailedLogins(1, out var failed));
        Assert.Equal(1, failed);
    }

    [Fact]
    public void LoginWithNullFields_RespondsInvalidCredentials()
    {
        Connect(1);
        Hello(1);

        Login(1, null!, null!);

        Assert.Empty(_authenticator.Requests);
        Assert.Equal(
            new IServerMessage[] { new AccountResult(AccountOperation.Login, false, RejectReason.InvalidCredentials) },
            _sessions.SentTo(1));
    }

    [Fact]
    public void CreateOutsideRules_RespondsInvalidCredentialsWithoutCountingAttempt()
    {
        Connect(1);
        Hello(1);

        Create(1, "x", Password);

        Assert.Empty(_authenticator.Requests);
        Assert.Equal(
            new IServerMessage[] { new AccountResult(AccountOperation.CreateAccount, false, RejectReason.InvalidCredentials) },
            _sessions.SentTo(1));
        Assert.Equal(HandshakeState.AwaitingLogin, StateOf(1));
        Assert.True(_gate.TryGetFailedLogins(1, out var failed));
        Assert.Equal(0, failed);
    }

    [Fact]
    public void LoginAccepted_GoesToCharacterSelectionWithoutEnteringGame()
    {
        Connect(1);
        Hello(1);
        Login(1, "ALDRIC");

        Complete(1, AccountOutcome.LoggedIn(7, "Aldric"));

        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(1));
        Assert.False(_gate.TryGetCharacterName(1, out _));
        Assert.True(_gate.TryGetAccountId(1, out var accountId));
        Assert.Equal(7, accountId);
        Assert.Equal(0, _gate.InGameCount);
        Assert.Equal(
            new IServerMessage[] { new AccountResult(AccountOperation.Login, true, RejectReason.Unknown) },
            _sessions.SentTo(1));
        Assert.Empty(_sessions.Disconnects);
        Assert.Empty(_sessions.SendAndDisconnects);
    }

    [Fact]
    public void CreateAccepted_RespondsAndAwaitsLoginWithoutEnteringGame()
    {
        Connect(1);
        Hello(1);
        Create(1, "Aldric");

        Complete(1, AccountOutcome.Created());

        Assert.Equal(HandshakeState.AwaitingLogin, StateOf(1));
        Assert.Equal(0, _gate.InGameCount);
        Assert.Equal(
            new IServerMessage[] { new AccountResult(AccountOperation.CreateAccount, true, RejectReason.Unknown) },
            _sessions.SentTo(1));

        // Em seguida, o login na mesma conexão.
        Login(1, "Aldric");
        Complete(1, AccountOutcome.LoggedIn(1, "Aldric"));
        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(1));
    }

    [Fact]
    public void CreateWithTakenUsername_RespondsUsernameTaken()
    {
        Connect(1);
        Hello(1);
        Create(1, "aldric");

        Complete(1, AccountOutcome.Failed(AccountOperation.CreateAccount, RejectReason.UsernameTaken));

        Assert.Equal(HandshakeState.AwaitingLogin, StateOf(1));
        Assert.Equal(
            new IServerMessage[] { new AccountResult(AccountOperation.CreateAccount, false, RejectReason.UsernameTaken) },
            _sessions.SentTo(1));
    }

    [Fact]
    public void WrongPassword_RespondsInvalidCredentialsAndAwaitsLogin()
    {
        Connect(1);
        Hello(1);
        Login(1, "Aldric");

        Complete(1, WrongCredentials());

        Assert.Equal(HandshakeState.AwaitingLogin, StateOf(1));
        Assert.Equal(
            new IServerMessage[] { new AccountResult(AccountOperation.Login, false, RejectReason.InvalidCredentials) },
            _sessions.SentTo(1));
        Assert.True(_gate.TryGetFailedLogins(1, out var failed));
        Assert.Equal(1, failed);
        Assert.Empty(_sessions.Disconnects);
    }

    [Fact]
    public void FifthWrongLogin_RejectsWithTooManyAttemptsAndCloses()
    {
        Connect(1);
        Hello(1);

        // Formato inválido também conta.
        Login(1, "x");
        for (var i = 0; i < 3; i++)
        {
            Login(1, "Aldric");
            Complete(1, WrongCredentials());
        }

        Assert.Equal(4, _sessions.SentTo(1).Count);
        Assert.Empty(_sessions.SendAndDisconnects);

        Login(1, "Aldric");
        Complete(1, WrongCredentials());

        AssertRejected(1, RejectReason.TooManyAttempts);
        Assert.Equal(4, _sessions.SentTo(1).Count);

        // Nada mais é aceito.
        Login(1, "Aldric");
        Assert.Equal(4, _authenticator.Requests.Count);
    }

    [Fact]
    public void MaxFailedLogins_IsFive()
    {
        Assert.Equal(5, HandshakeGate.MaxFailedLogins);
    }

    [Fact]
    public void DatabaseFailure_RespondsUnknownWithoutCountingAttempt()
    {
        Connect(1);
        Hello(1);
        Login(1, "Aldric");

        Complete(1, AccountOutcome.Failed(AccountOperation.Login, RejectReason.Unknown));

        Assert.Equal(
            new IServerMessage[] { new AccountResult(AccountOperation.Login, false, RejectReason.Unknown) },
            _sessions.SentTo(1));
        Assert.Equal(HandshakeState.AwaitingLogin, StateOf(1));
        Assert.True(_gate.TryGetFailedLogins(1, out var failed));
        Assert.Equal(0, failed);
    }

    [Theory]
    [MemberData(nameof(AnyClientMessage))]
    public void AnyMessageWhileVerifying_Closes(IMessage message)
    {
        Connect(1);
        Hello(1);
        Login(1, "Aldric");

        Assert.True(Receive(1, message));

        AssertClosedWithoutReply(1);
        Assert.Single(_authenticator.Requests);
    }

    public static TheoryData<IMessage> AnyClientMessage() =>
        new()
        {
            new LoginRequest("Aldric", Password),
            new CreateAccountRequest("Aldric", Password),
            new ClientHello(Protocol.Version),
            new MoveIntent(Direction.South),
        };

    [Fact]
    public void SecondLoginToAccountInGame_RespondsAccountInUse()
    {
        EnterGame(1, 7, "Aldric");
        Connect(2);
        Hello(2);
        Login(2, "aldric");

        Complete(2, AccountOutcome.LoggedIn(7, "Aldric"));

        Assert.Equal(
            new IServerMessage[] { new AccountResult(AccountOperation.Login, false, RejectReason.AccountInUse) },
            _sessions.SentTo(2));
        Assert.Equal(HandshakeState.AwaitingLogin, StateOf(2));
        Assert.Equal(HandshakeState.InGame, StateOf(1));
        Assert.Equal(1, _gate.InGameCount);
    }

    [Fact]
    public void TwoSimultaneousLogins_OnlyTheFirstResultEnters()
    {
        Connect(1);
        Hello(1);
        Login(1, "Aldric");
        Connect(2);
        Hello(2);
        Login(2, "Aldric");

        Complete(2, AccountOutcome.LoggedIn(7, "Aldric"));
        Complete(1, AccountOutcome.LoggedIn(7, "Aldric"));

        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(2));
        Assert.Equal(HandshakeState.AwaitingLogin, StateOf(1));
        Assert.Equal(
            new IServerMessage[] { new AccountResult(AccountOperation.Login, false, RejectReason.AccountInUse) },
            _sessions.SentTo(1));
    }

    [Fact]
    public void AccountStaysReservedUntilOwnerDisconnectedArrives()
    {
        EnterGame(1, 7, "Aldric");

        // Fechada, mas o Disconnected ainda não chegou: a conta segue reservada.
        Assert.True(Receive(1, new ClientHello(Protocol.Version)));
        Assert.Equal(HandshakeState.Closing, StateOf(1));
        Assert.Equal(0, _gate.InGameCount);

        Connect(2);
        Hello(2);
        Login(2, "Aldric");
        Complete(2, AccountOutcome.LoggedIn(7, "Aldric"));
        Assert.Equal(HandshakeState.AwaitingLogin, StateOf(2));

        Disconnected(1);
        Assert.False(_gate.TryGetState(1, out _));

        Login(2, "Aldric");
        Complete(2, AccountOutcome.LoggedIn(7, "Aldric"));
        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(2));
        Assert.Equal(0, _gate.InGameCount);
    }

    [Fact]
    public void DifferentAccounts_EnterTogether()
    {
        EnterGame(1, 7, "Aldric");
        EnterGame(2, 8, "Brann");

        Assert.Equal(2, _gate.InGameCount);
    }

    [Fact]
    public void ResultForUnknownSession_IsDiscarded()
    {
        Complete(99, AccountOutcome.LoggedIn(7, "Aldric"));

        Assert.False(_gate.TryGetState(99, out _));
        Assert.Empty(_sessions.Sends);
        Assert.Equal(0, _gate.InGameCount);
    }

    [Fact]
    public void ResultAfterDisconnected_IsDiscardedAndDoesNotReserveAccount()
    {
        Connect(1);
        Hello(1);
        Login(1, "Aldric");
        Disconnected(1);

        Complete(1, AccountOutcome.LoggedIn(7, "Aldric"));

        Assert.False(_gate.TryGetState(1, out _));
        Assert.Empty(_sessions.Sends);
        EnterGame(2, 7, "Aldric");
    }

    [Fact]
    public void ResultForClosingSession_IsDiscarded()
    {
        Connect(1);
        Hello(1);
        Login(1, "Aldric");
        Assert.True(Receive(1, new MoveIntent(Direction.North)));
        Assert.Equal(HandshakeState.Closing, StateOf(1));

        Complete(1, AccountOutcome.LoggedIn(7, "Aldric"));

        Assert.Equal(HandshakeState.Closing, StateOf(1));
        Assert.Empty(_sessions.Sends);
        Assert.Equal(0, _gate.InGameCount);
        EnterGame(2, 7, "Aldric");
    }

    [Fact]
    public void ResultWithoutPendingRequest_IsDiscarded()
    {
        Connect(1);
        Hello(1);

        Complete(1, AccountOutcome.LoggedIn(7, "Aldric"));

        Assert.Equal(HandshakeState.AwaitingLogin, StateOf(1));
        Assert.Empty(_sessions.Sends);
    }

    [Theory]
    [MemberData(nameof(EntryMessages))]
    public void EntryMessageInGame_ClosesWithoutReply(IMessage message)
    {
        EnterGame(1, 7, "Aldric");
        _sessions.Sends.Clear();

        Assert.True(Receive(1, message));

        AssertClosedWithoutReply(1);
        Assert.Empty(_sessions.Sends);
        Assert.Equal(0, _gate.InGameCount);
    }

    public static TheoryData<IMessage> EntryMessages() =>
        new()
        {
            new ClientHello(Protocol.Version),
            new LoginRequest("Aldric", Password),
            new CreateAccountRequest("Outra", Password),
            new ListCharactersRequest(),
            new CreateCharacterRequest("Outro", "mago", CharacterLookDefaults.Look),
            new EnterWorldRequest("Aldric"),
            new DeleteCharacterRequest("Aldric", "Aldric"),
        };

    [Fact]
    public void GameMessageInGame_IsNotHandled()
    {
        EnterGame(1, 7, "Aldric");

        Assert.False(Receive(1, new MoveIntent(Direction.West)));

        Assert.Equal(HandshakeState.InGame, StateOf(1));
        Assert.Empty(_sessions.Disconnects);
    }

    [Fact]
    public void MessagesFromClosedSession_AreIgnored()
    {
        Connect(1);
        Assert.True(Receive(1, new MoveIntent(Direction.North)));

        Assert.True(Receive(1, new MoveIntent(Direction.South)));
        Hello(1);
        Login(1, "Aldric");

        Assert.Equal(HandshakeState.Closing, StateOf(1));
        Assert.Single(_sessions.Disconnects);
        Assert.Empty(_authenticator.Requests);
    }

    [Fact]
    public void MessageFromUnknownSession_IsIgnored()
    {
        Assert.True(Receive(99, new ClientHello(Protocol.Version)));
        Assert.True(Receive(99, new LoginRequest("Aldric", Password)));

        Assert.False(_gate.TryGetState(99, out _));
        Assert.Empty(_sessions.Disconnects);
        Assert.Empty(_sessions.SendAndDisconnects);
        Assert.Empty(_authenticator.Requests);
    }

    [Fact]
    public void ExpireTimedOut_At4_99Seconds_KeepsWaitingHello()
    {
        Connect(1);

        _clock.Advance(TimeSpan.FromMilliseconds(4990));
        _gate.ExpireTimedOut();

        Assert.Equal(HandshakeState.AwaitingHello, StateOf(1));
        Assert.Empty(_sessions.Disconnects);
    }

    [Fact]
    public void ExpireTimedOut_At5SecondsWithoutHello_Closes()
    {
        Connect(1);

        _clock.Advance(TimeSpan.FromSeconds(5));
        _gate.ExpireTimedOut();

        AssertClosedWithoutReply(1);

        // Não fecha de novo nos passos seguintes.
        _clock.Advance(TimeSpan.FromSeconds(1));
        _gate.ExpireTimedOut();
        Assert.Single(_sessions.Disconnects);
    }

    [Fact]
    public void ExpireTimedOut_AfterHello_WaitsForLoginTimeoutFromConnection()
    {
        Connect(1);
        Hello(1);

        _clock.Advance(TimeSpan.FromSeconds(59.99));
        _gate.ExpireTimedOut();
        Assert.Equal(HandshakeState.AwaitingLogin, StateOf(1));
        Assert.Empty(_sessions.Disconnects);

        _clock.Advance(TimeSpan.FromMilliseconds(10));
        _gate.ExpireTimedOut();

        AssertClosedWithoutReply(1);
    }

    [Fact]
    public void ExpireTimedOut_WhileVerifying_ClosesAtLoginTimeout()
    {
        Connect(1);
        Hello(1);
        Login(1, "Aldric");

        _clock.Advance(TimeSpan.FromSeconds(60));
        _gate.ExpireTimedOut();

        AssertClosedWithoutReply(1);

        // O resultado que chega depois é descartado.
        Complete(1, AccountOutcome.LoggedIn(7, "Aldric"));
        Assert.Equal(HandshakeState.Closing, StateOf(1));
        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void ExpireTimedOut_SparesInGame()
    {
        EnterGame(1, 7, "Aldric");
        Connect(2);

        _clock.Advance(TimeSpan.FromMinutes(5));
        _gate.ExpireTimedOut();

        Assert.Equal(HandshakeState.InGame, StateOf(1));
        var closed = Assert.Single(_sessions.Disconnects);
        Assert.Equal(2, closed.SessionId);
    }

    [Fact]
    public void DefaultTimeouts_Are5SecondsAnd60SecondsAnd5Minutes()
    {
        Assert.Equal(TimeSpan.FromSeconds(5), HandshakeGate.DefaultTimeout);
        Assert.Equal(TimeSpan.FromSeconds(60), HandshakeGate.DefaultLoginTimeout);
        Assert.Equal(TimeSpan.FromMinutes(5), HandshakeGate.DefaultCharacterSelectTimeout);
    }

    [Theory]
    [MemberData(nameof(NonCharacterMessages))]
    public void NonCharacterMessageWhileSelecting_ClosesWithoutCallingService(IMessage message)
    {
        LogIn(1, 7, "Aldric");
        _sessions.Sends.Clear();

        Assert.True(Receive(1, message));

        AssertClosedWithoutReply(1);
        Assert.Empty(_sessions.Sends);
        Assert.Empty(_characters.Requests);
        Assert.Equal(0, _gate.InGameCount);
    }

    public static TheoryData<IMessage> NonCharacterMessages() =>
        new()
        {
            new MoveIntent(Direction.North),
            new ClientHello(Protocol.Version),
            new LoginRequest("Aldric", Password),
            new CreateAccountRequest("Outra", Password),
        };

    [Fact]
    public void ListRequest_GoesPendingAndListArrivesAsCharacterList()
    {
        LogIn(1, 7, "Aldric");
        _sessions.Sends.Clear();

        Assert.True(Receive(1, new ListCharactersRequest()));

        Assert.Equal(HandshakeState.CharacterPending, StateOf(1));
        Assert.Equal(
            new CharacterRequestRecord(1, CharacterRequestKind.List, 7),
            Assert.Single(_characters.Requests));
        Assert.Empty(_sessions.Sends);

        CharacterSummary[] summaries =
        [
            new("Aldric", "dk", 1, "vila-de-tharn", ["espada-de-desbravador", "", "", "", "", "", "", ""], CharacterLookDefaults.Look),
            new("Brann", "healer", 3, "pastos-do-moinho", ["", "", "", "", "", "", "", ""], TestAppearance.Other),
        ];
        CompleteCharacter(1, CharacterOutcome.Listed(summaries));

        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(1));
        var list = Assert.IsType<CharacterList>(Assert.Single(_sessions.SentTo(1)));
        Assert.Equal(summaries, list.Characters);
    }

    [Fact]
    public void ListFailure_RejectsWithUnknownAndCloses()
    {
        LogIn(1, 7, "Aldric");
        Assert.True(Receive(1, new ListCharactersRequest()));

        CompleteCharacter(1, CharacterOutcome.Failed(CharacterRequestKind.List, RejectReason.Unknown));

        var sent = Assert.Single(_sessions.SendAndDisconnects);
        Assert.Equal(new ServerReject(RejectReason.Unknown), sent.Message);
        Assert.Equal(HandshakeState.Closing, StateOf(1));
    }

    [Theory]
    [InlineData(true, RejectReason.Unknown)]
    [InlineData(false, RejectReason.NameInUse)]
    [InlineData(false, RejectReason.InvalidName)]
    [InlineData(false, RejectReason.InvalidClass)]
    [InlineData(false, RejectReason.CharacterLimitReached)]
    [InlineData(false, RejectReason.InvalidAppearance)]
    public void CreateRequest_RespondsCharacterResultAndKeepsSelecting(bool success, RejectReason reason)
    {
        LogIn(1, 7, "Aldric");
        _sessions.Sends.Clear();

        Assert.True(Receive(1, new CreateCharacterRequest("Brann", "arqueiro", TestAppearance.Other)));
        Assert.Equal(HandshakeState.CharacterPending, StateOf(1));
        Assert.Equal(
            new CharacterRequestRecord(1, CharacterRequestKind.Create, 7, "Brann", "arqueiro", TestAppearance.Other),
            Assert.Single(_characters.Requests));

        CompleteCharacter(1, success
            ? CharacterOutcome.Created()
            : CharacterOutcome.Failed(CharacterRequestKind.Create, reason));

        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(1));
        Assert.Equal(
            new IServerMessage[] { new CharacterResult(CharacterOperation.Create, success, reason) },
            _sessions.SentTo(1));
        Assert.Equal(0, _gate.InGameCount);
    }

    [Theory]
    [MemberData(nameof(AnyClientMessage))]
    [MemberData(nameof(CharacterMessages))]
    public void AnyMessageWhileCharacterPending_Closes(IMessage message)
    {
        LogIn(1, 7, "Aldric");
        Assert.True(Receive(1, new EnterWorldRequest("Aldric")));

        Assert.True(Receive(1, message));

        AssertClosedWithoutReply(1);
        Assert.Single(_characters.Requests);

        // O resultado que chega depois é descartado e não reserva o personagem.
        _sessions.Sends.Clear();
        CompleteCharacter(1, CharacterOutcome.Entered(CharacterOf(70, "Aldric")));
        Assert.Equal(HandshakeState.Closing, StateOf(1));
        Assert.Empty(_sessions.Sends);
        Assert.Equal(0, _gate.InGameCount);
    }

    public static TheoryData<IMessage> CharacterMessages() =>
        new()
        {
            new ListCharactersRequest(),
            new CreateCharacterRequest("Brann", "mago", CharacterLookDefaults.Look),
            new EnterWorldRequest("Aldric"),
            new DeleteCharacterRequest("Brann", "Brann"),
        };

    [Fact]
    public void DeleteAccepted_RespondsResultThenUpdatedListAndKeepsSelecting()
    {
        LogIn(1, 7, "Aldric");
        _sessions.Sends.Clear();

        Assert.True(Receive(1, new DeleteCharacterRequest("Brann", "brann")));
        Assert.Equal(HandshakeState.CharacterPending, StateOf(1));
        Assert.Equal(
            new CharacterRequestRecord(1, CharacterRequestKind.Delete, 7, "Brann"),
            Assert.Single(_characters.Requests));
        Assert.Empty(_sessions.Sends);

        CharacterSummary[] remaining =
            [new("Aldric", "dk", 1, "vila-de-tharn", ["", "", "", "", "", "", "", ""], CharacterLookDefaults.Look)];
        CompleteCharacter(1, CharacterOutcome.Deleted(remaining));

        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(1));
        var sent = _sessions.SentTo(1);
        Assert.Equal(2, sent.Count);
        Assert.Equal(new CharacterResult(CharacterOperation.Delete, true, RejectReason.Unknown), sent[0]);
        Assert.Equal(remaining, Assert.IsType<CharacterList>(sent[1]).Characters);
        Assert.Equal(0, _gate.InGameCount);
    }

    [Theory]
    [InlineData(RejectReason.CharacterNotFound)]
    [InlineData(RejectReason.DeleteConfirmationMismatch)]
    [InlineData(RejectReason.CharacterInUse)]
    [InlineData(RejectReason.Unknown)]
    public void DeleteRefused_RespondsOnlyTheResultAndKeepsSelecting(RejectReason reason)
    {
        LogIn(1, 7, "Aldric");
        _sessions.Sends.Clear();
        Assert.True(Receive(1, new DeleteCharacterRequest("Brann", "Brann")));

        CompleteCharacter(1, CharacterOutcome.Failed(CharacterRequestKind.Delete, reason));

        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(1));
        Assert.Equal(
            new IServerMessage[] { new CharacterResult(CharacterOperation.Delete, false, reason) },
            _sessions.SentTo(1));

        // Continua selecionando: outro pedido é aceito.
        Assert.True(Receive(1, new ListCharactersRequest()));
        Assert.Equal(HandshakeState.CharacterPending, StateOf(1));
    }

    [Fact]
    public void DeleteResultOfOtherKind_IsDiscarded()
    {
        LogIn(1, 7, "Aldric");
        Assert.True(Receive(1, new EnterWorldRequest("Aldric")));
        _sessions.Sends.Clear();

        CompleteCharacter(1, CharacterOutcome.Deleted([]));

        Assert.Equal(HandshakeState.CharacterPending, StateOf(1));
        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void SharedReservations_FollowTheCharacterInTheWorld()
    {
        var reservations = new CharacterReservations();
        var sessions = new FakeSessionControl();
        var gate = new HandshakeGate(
            _clock, sessions, _authenticator, _characters, reservations: reservations);
        Assert.True(gate.Handle(IncomingCommand.Connected(1)));
        Assert.True(gate.Handle(IncomingCommand.Received(1, new ClientHello(Protocol.Version))));
        Assert.True(gate.Handle(IncomingCommand.Received(1, new LoginRequest("Aldric", Password))));
        Assert.True(gate.Handle(IncomingCommand.AccountCompleted(1, AccountOutcome.LoggedIn(7, "Aldric"))));
        Assert.True(gate.Handle(IncomingCommand.Received(1, new EnterWorldRequest("Aldric"))));
        Assert.False(reservations.IsReserved(70));

        Assert.True(gate.Handle(IncomingCommand.CharacterCompleted(1, CharacterOutcome.Entered(CharacterOf(70, "Aldric")))));
        Assert.True(reservations.IsReserved(70));

        Assert.True(gate.Handle(IncomingCommand.Disconnected(1, "teste")));
        Assert.False(reservations.IsReserved(70));
    }

    [Fact]
    public void EnterAccepted_EntersGameWithCharacterName()
    {
        LogIn(1, 7, "aldric_conta");
        _sessions.Sends.Clear();

        Assert.True(Receive(1, new EnterWorldRequest("Aldric")));
        Assert.Equal(
            new CharacterRequestRecord(1, CharacterRequestKind.Enter, 7, "Aldric"),
            Assert.Single(_characters.Requests));
        CompleteCharacter(1, CharacterOutcome.Entered(CharacterOf(70, "Aldric")));

        Assert.Equal(HandshakeState.InGame, StateOf(1));
        Assert.True(_gate.TryGetCharacterName(1, out var name));
        Assert.Equal("Aldric", name);
        Assert.True(_gate.TryGetCharacter(1, out var character));
        Assert.Equal(70, character.Id);
        Assert.Equal(1, _gate.InGameCount);
        Assert.Equal(
            new IServerMessage[] { new CharacterResult(CharacterOperation.Enter, true, RejectReason.Unknown) },
            _sessions.SentTo(1));
    }

    [Fact]
    public void EnterRefused_RespondsReasonAndKeepsSelecting()
    {
        LogIn(1, 7, "Aldric");
        _sessions.Sends.Clear();
        Assert.True(Receive(1, new EnterWorldRequest("Ninguem")));

        CompleteCharacter(1, CharacterOutcome.Failed(CharacterRequestKind.Enter, RejectReason.CharacterNotFound));

        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(1));
        Assert.Equal(
            new IServerMessage[] { new CharacterResult(CharacterOperation.Enter, false, RejectReason.CharacterNotFound) },
            _sessions.SentTo(1));
        Assert.Equal(0, _gate.InGameCount);
    }

    [Fact]
    public void CharacterInGame_SecondEntryRespondsCharacterInUseUntilDisconnected()
    {
        EnterGame(1, 7, "Aldric");
        LogIn(2, 8, "Brann");
        _sessions.Sends.Clear();

        // Mesmo personagem (id 70) chegando por outra sessão.
        Assert.True(Receive(2, new EnterWorldRequest("Aldric")));
        CompleteCharacter(2, CharacterOutcome.Entered(CharacterOf(70, "Aldric")));

        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(2));
        Assert.Equal(
            new IServerMessage[] { new CharacterResult(CharacterOperation.Enter, false, RejectReason.CharacterInUse) },
            _sessions.SentTo(2));
        Assert.Equal(1, _gate.InGameCount);

        // Fechada, mas o Disconnected ainda não chegou: o personagem segue reservado.
        Assert.True(Receive(1, new ClientHello(Protocol.Version)));
        Assert.True(Receive(2, new EnterWorldRequest("Aldric")));
        CompleteCharacter(2, CharacterOutcome.Entered(CharacterOf(70, "Aldric")));
        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(2));

        Disconnected(1);

        Assert.True(Receive(2, new EnterWorldRequest("Aldric")));
        CompleteCharacter(2, CharacterOutcome.Entered(CharacterOf(70, "Aldric")));
        Assert.Equal(HandshakeState.InGame, StateOf(2));
        Assert.Equal(1, _gate.InGameCount);
    }

    [Fact]
    public void CharacterResultWithoutPendingRequestOrOfOtherKind_IsDiscarded()
    {
        LogIn(1, 7, "Aldric");
        _sessions.Sends.Clear();

        CompleteCharacter(1, CharacterOutcome.Entered(CharacterOf(70, "Aldric")));
        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(1));

        Assert.True(Receive(1, new ListCharactersRequest()));
        CompleteCharacter(1, CharacterOutcome.Entered(CharacterOf(70, "Aldric")));
        Assert.Equal(HandshakeState.CharacterPending, StateOf(1));

        CompleteCharacter(99, CharacterOutcome.Created());

        Assert.Empty(_sessions.Sends);
        Assert.Equal(0, _gate.InGameCount);
    }

    [Fact]
    public void CharacterResultAfterDisconnected_DoesNotReserveCharacter()
    {
        LogIn(1, 7, "Aldric");
        Assert.True(Receive(1, new EnterWorldRequest("Aldric")));
        Disconnected(1);

        CompleteCharacter(1, CharacterOutcome.Entered(CharacterOf(70, "Aldric")));

        Assert.False(_gate.TryGetState(1, out _));
        EnterGame(2, 7, "Aldric");
    }

    [Fact]
    public void ExpireTimedOut_LoginTimeoutNoLongerAppliesAfterLogin()
    {
        Connect(1);
        Hello(1);
        _clock.Advance(TimeSpan.FromSeconds(50));
        Login(1, "Aldric");
        Complete(1, AccountOutcome.LoggedIn(7, "Aldric"));

        _clock.Advance(TimeSpan.FromSeconds(20));
        _gate.ExpireTimedOut();

        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(1));
        Assert.Empty(_sessions.Disconnects);
    }

    [Fact]
    public void ExpireTimedOut_SelectionClosesAtFiveMinutesFromLogin()
    {
        Connect(1);
        Hello(1);
        _clock.Advance(TimeSpan.FromSeconds(30));
        Login(1, "Aldric");
        Complete(1, AccountOutcome.LoggedIn(7, "Aldric"));
        Assert.True(Receive(1, new ListCharactersRequest()));
        CompleteCharacter(1, CharacterOutcome.Listed([]));

        _clock.Advance(TimeSpan.FromMinutes(5) - TimeSpan.FromMilliseconds(10));
        _gate.ExpireTimedOut();
        Assert.Equal(HandshakeState.SelectingCharacter, StateOf(1));

        // Pedido em curso também expira.
        Assert.True(Receive(1, new EnterWorldRequest("Aldric")));
        _clock.Advance(TimeSpan.FromMilliseconds(10));
        _gate.ExpireTimedOut();

        AssertClosedWithoutReply(1);
    }

    private sealed class FakeSessionControl : ISessionControl
    {
        public List<(long SessionId, IServerMessage Message)> Sends { get; } = [];

        public List<(long SessionId, IServerMessage Message, string Reason)> SendAndDisconnects { get; } = [];

        public List<(long SessionId, string Reason)> Disconnects { get; } = [];

        public List<IServerMessage> SentTo(long sessionId) =>
            Sends.Where(s => s.SessionId == sessionId).Select(s => s.Message).ToList();

        public bool TrySend(long sessionId, IServerMessage message)
        {
            Sends.Add((sessionId, message));
            return true;
        }

        public void Disconnect(long sessionId, string reason) => Disconnects.Add((sessionId, reason));

        public void SendAndDisconnect(long sessionId, IServerMessage message, string reason) =>
            SendAndDisconnects.Add((sessionId, message, reason));
    }
}
