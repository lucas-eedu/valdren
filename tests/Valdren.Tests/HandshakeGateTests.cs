using Valdren.Server.Network;
using Valdren.Shared;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// Testes do handshake sem socket: o tempo vem do <see cref="FakeClock"/> e a
/// rede é um <see cref="ISessionControl"/> falso que só registra o pedido.
/// </summary>
public class HandshakeGateTests
{
    private readonly FakeClock _clock = new();
    private readonly FakeSessionControl _sessions = new();
    private readonly HandshakeGate _gate;

    public HandshakeGateTests()
    {
        _gate = new HandshakeGate(_clock, _sessions);
    }

    private void Connect(long id) => Assert.True(_gate.Handle(IncomingCommand.Connected(id)));

    private bool Receive(long id, IMessage message) => _gate.Handle(IncomingCommand.Received(id, message));

    private void Hello(long id, string name, int version = Protocol.Version) =>
        Assert.True(Receive(id, new ClientHello(version, name)));

    private void Disconnected(long id) => Assert.True(_gate.Handle(IncomingCommand.Disconnected(id, "teste")));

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
        Assert.Empty(_sessions.Sends);
        Assert.Empty(_sessions.Disconnects);
        Assert.Equal(HandshakeState.Closing, StateOf(id));
        Assert.False(_gate.TryGetCharacterName(id, out _));
    }

    [Fact]
    public void Connected_StartsAwaitingHello()
    {
        Connect(1);

        Assert.Equal(HandshakeState.AwaitingHello, StateOf(1));
        Assert.Equal(0, _gate.InGameCount);
    }

    [Fact]
    public void ValidHello_EntersGameWithNameAsSentAndSendsNothing()
    {
        Connect(1);

        Hello(1, "AnaBela");

        Assert.Equal(HandshakeState.InGame, StateOf(1));
        Assert.True(_gate.TryGetCharacterName(1, out var name));
        Assert.Equal("AnaBela", name);
        Assert.Equal(1, _gate.InGameCount);
        Assert.Empty(_sessions.Sends);
        Assert.Empty(_sessions.SendAndDisconnects);
        Assert.Empty(_sessions.Disconnects);
    }

    [Fact]
    public void WrongVersion_IsRejectedWithVersionMismatchAndNameNotRegistered()
    {
        Connect(1);

        Hello(1, "Aldric", Protocol.Version + 1);

        AssertRejected(1, RejectReason.VersionMismatch);

        // O nome não ficou reservado.
        Connect(2);
        Hello(2, "Aldric");
        Assert.Equal(HandshakeState.InGame, StateOf(2));
    }

    [Fact]
    public void WrongVersionWithInvalidName_IsRejectedWithVersionMismatch()
    {
        Connect(1);

        Hello(1, "x", Protocol.Version + 1);

        AssertRejected(1, RejectReason.VersionMismatch);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Al")]
    [InlineData("abcdefghijklmnopq")]
    [InlineData("Ana Maria")]
    [InlineData("João")]
    [InlineData("Conceição")]
    [InlineData("Ana-Maria")]
    [InlineData("Ana_Maria")]
    [InlineData("Иван")]
    public void InvalidName_IsRejectedWithInvalidName(string name)
    {
        Connect(1);

        Hello(1, name);

        AssertRejected(1, RejectReason.InvalidName);
    }

    [Fact]
    public void NullName_IsRejectedWithInvalidName()
    {
        Connect(1);

        Hello(1, null!);

        AssertRejected(1, RejectReason.InvalidName);
    }

    [Theory]
    [InlineData("Ana")]
    [InlineData("abcdefghijklmnop")]
    [InlineData("Aldric")]
    [InlineData("12345")]
    [InlineData("Brann42")]
    public void ValidNames_AreAccepted(string name)
    {
        Connect(1);

        Hello(1, name);

        Assert.Equal(HandshakeState.InGame, StateOf(1));
    }

    [Fact]
    public void NameInUse_IgnoringCase_IsRejectedAndFirstPlayerUntouched()
    {
        Connect(1);
        Hello(1, "Ana");
        Connect(2);

        Hello(2, "ANA");

        AssertRejected(2, RejectReason.NameInUse);
        Assert.Equal(HandshakeState.InGame, StateOf(1));
        Assert.True(_gate.TryGetCharacterName(1, out var name));
        Assert.Equal("Ana", name);
        Assert.Equal(1, _gate.InGameCount);
    }

    [Fact]
    public void NameIsFreedAfterOwnerDisconnects()
    {
        Connect(1);
        Hello(1, "Ana");

        Disconnected(1);

        Assert.False(_gate.TryGetState(1, out _));
        Assert.Equal(0, _gate.InGameCount);
        Connect(2);
        Hello(2, "ana");
        Assert.Equal(HandshakeState.InGame, StateOf(2));
    }

    [Fact]
    public void AwaitingSessions_DoNotReserveNames()
    {
        Connect(1);
        Connect(2);
        Connect(3);

        Hello(3, "Ana");

        Assert.Equal(HandshakeState.InGame, StateOf(3));
        Assert.Equal(HandshakeState.AwaitingHello, StateOf(1));
        Assert.Equal(HandshakeState.AwaitingHello, StateOf(2));
    }

    [Fact]
    public void MessageBeforeHello_ClosesWithoutReplyAndDoesNotEnterGame()
    {
        Connect(1);

        Assert.True(Receive(1, new MoveIntent(Direction.North)));

        var closed = Assert.Single(_sessions.Disconnects);
        Assert.Equal(1, closed.SessionId);
        Assert.Empty(_sessions.Sends);
        Assert.Empty(_sessions.SendAndDisconnects);
        Assert.Equal(HandshakeState.Closing, StateOf(1));
        Assert.Equal(0, _gate.InGameCount);
    }

    [Fact]
    public void RepeatedHelloInGame_ClosesWithoutReply()
    {
        Connect(1);
        Hello(1, "Ana");

        Hello(1, "Ana");

        var closed = Assert.Single(_sessions.Disconnects);
        Assert.Equal(1, closed.SessionId);
        Assert.Empty(_sessions.Sends);
        Assert.Empty(_sessions.SendAndDisconnects);
        Assert.Equal(HandshakeState.Closing, StateOf(1));
        Assert.Equal(0, _gate.InGameCount);
    }

    [Fact]
    public void MessagesFromRejectedSession_AreIgnored()
    {
        Connect(1);
        Hello(1, "x");

        Assert.True(Receive(1, new MoveIntent(Direction.East)));
        Hello(1, "Valido");

        Assert.Equal(HandshakeState.Closing, StateOf(1));
        Assert.Single(_sessions.SendAndDisconnects);
        Assert.Empty(_sessions.Disconnects);
        Assert.Equal(0, _gate.InGameCount);
    }

    [Fact]
    public void MessagesFromClosedSession_AreIgnored()
    {
        Connect(1);
        Assert.True(Receive(1, new MoveIntent(Direction.North)));

        Assert.True(Receive(1, new MoveIntent(Direction.South)));
        Hello(1, "Ana");

        Assert.Equal(HandshakeState.Closing, StateOf(1));
        Assert.Single(_sessions.Disconnects);
        Assert.Empty(_sessions.SendAndDisconnects);
    }

    [Fact]
    public void GameMessageInGame_IsNotHandled()
    {
        Connect(1);
        Hello(1, "Ana");

        Assert.False(Receive(1, new MoveIntent(Direction.West)));

        Assert.Equal(HandshakeState.InGame, StateOf(1));
        Assert.Empty(_sessions.Disconnects);
    }

    [Fact]
    public void MessageFromUnknownSession_IsIgnored()
    {
        Assert.True(Receive(99, new ClientHello(Protocol.Version, "Ana")));

        Assert.False(_gate.TryGetState(99, out _));
        Assert.Empty(_sessions.Disconnects);
        Assert.Empty(_sessions.SendAndDisconnects);
    }

    [Fact]
    public void ExpireTimedOut_At4_99Seconds_KeepsWaiting()
    {
        Connect(1);

        _clock.Advance(TimeSpan.FromMilliseconds(4990));
        _gate.ExpireTimedOut();

        Assert.Equal(HandshakeState.AwaitingHello, StateOf(1));
        Assert.Empty(_sessions.Disconnects);
    }

    [Fact]
    public void ExpireTimedOut_At5Seconds_Closes()
    {
        Connect(1);

        _clock.Advance(TimeSpan.FromSeconds(5));
        _gate.ExpireTimedOut();

        var closed = Assert.Single(_sessions.Disconnects);
        Assert.Equal(1, closed.SessionId);
        Assert.Empty(_sessions.SendAndDisconnects);
        Assert.Equal(HandshakeState.Closing, StateOf(1));

        // Não fecha de novo nos passos seguintes.
        _clock.Advance(TimeSpan.FromSeconds(1));
        _gate.ExpireTimedOut();
        Assert.Single(_sessions.Disconnects);
    }

    [Fact]
    public void ExpireTimedOut_CountsFromEachConnectionAndSparesInGame()
    {
        Connect(1);
        Hello(1, "Ana");
        _clock.Advance(TimeSpan.FromSeconds(3));
        Connect(2);

        _clock.Advance(TimeSpan.FromSeconds(3));
        _gate.ExpireTimedOut();

        Assert.Equal(HandshakeState.InGame, StateOf(1));
        Assert.Equal(HandshakeState.AwaitingHello, StateOf(2));
        Assert.Empty(_sessions.Disconnects);

        _clock.Advance(TimeSpan.FromSeconds(2));
        _gate.ExpireTimedOut();

        var closed = Assert.Single(_sessions.Disconnects);
        Assert.Equal(2, closed.SessionId);
        Assert.Equal(HandshakeState.InGame, StateOf(1));
    }

    [Fact]
    public void DefaultTimeout_Is5Seconds()
    {
        Assert.Equal(TimeSpan.FromSeconds(5), HandshakeGate.DefaultTimeout);
    }

    private sealed class FakeSessionControl : ISessionControl
    {
        public List<(long SessionId, IServerMessage Message)> Sends { get; } = [];

        public List<(long SessionId, IServerMessage Message, string Reason)> SendAndDisconnects { get; } = [];

        public List<(long SessionId, string Reason)> Disconnects { get; } = [];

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
