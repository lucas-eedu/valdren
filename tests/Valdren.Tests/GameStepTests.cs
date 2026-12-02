using Valdren.Server;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// Testes do passo do ciclo sem rede: fila, handshake e zona reais; a rede é
/// um <see cref="RecordingSessionControl"/>.
/// </summary>
public class GameStepTests
{
    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly CommandQueue _commands = new();
    private readonly HandshakeGate _gate;
    private readonly Zone _zone;
    private readonly GameStep _step;

    public GameStepTests()
    {
        _gate = new HandshakeGate(_clock, _sessions);
        _zone = new Zone("zona-de-teste", TestZone.Grid, TestZone.EntryX, TestZone.EntryY, _clock, _sessions);
        _step = new GameStep(_commands, _gate, new GameWorld([_zone], "zona-de-teste", TextWriter.Null));
    }

    private void Enqueue(IncomingCommand command) => Assert.True(_commands.TryWrite(command));

    private void Connect(long id) => Enqueue(IncomingCommand.Connected(id));

    private void Send(long id, IMessage message) => Enqueue(IncomingCommand.Received(id, message));

    private void Hello(long id, string name, int version = Protocol.Version) =>
        Send(id, new ClientHello(version, name));

    private void Drop(long id) => Enqueue(IncomingCommand.Disconnected(id, "teste"));

    private void Run(int milliseconds = 50)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        _step.Run();
    }

    private void EnterGame(long id, string name)
    {
        Connect(id);
        Hello(id, name);
        Run();
    }

    [Fact]
    public void AcceptedHandshake_JoinsZoneAtEntryAndSendsWelcomeThenSpawn()
    {
        Connect(1);
        Hello(1, "Ana");

        Run();

        Assert.True(_zone.HasSession(1));
        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal((3, 3), (entity.X, entity.Y));
        Assert.Equal(
            new IServerMessage[] { new ServerWelcome(1, "zona-de-teste"), new EntitySpawned(1, "Ana", 3, 3) },
            _sessions.SentTo(1));
        Assert.Equal(0, _step.MessagesReceived);
    }

    [Fact]
    public void SecondPlayer_IsAnnouncedToTheFirst()
    {
        EnterGame(1, "Ana");
        _sessions.Sends.Clear();

        EnterGame(2, "Brann");

        Assert.Equal(new IServerMessage[] { new EntitySpawned(2, "Brann", 3, 3) }, _sessions.SentTo(1));
        Assert.Equal(2, _zone.Count);
    }

    [Fact]
    public void Disconnected_LeavesZoneAndOthersReceiveDespawn()
    {
        EnterGame(1, "Ana");
        EnterGame(2, "Brann");
        _sessions.Sends.Clear();

        Drop(2);
        Run();

        Assert.False(_zone.HasSession(2));
        Assert.Equal(new IServerMessage[] { new EntityDespawned(2) }, _sessions.SentTo(1));
    }

    [Fact]
    public void MoveIntent_ReachesZoneAndMovesInTheSameStep()
    {
        EnterGame(1, "Ana");
        _sessions.Sends.Clear();

        Send(1, new MoveIntent(Direction.East));
        Run();

        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal((4, 3), (entity.X, entity.Y));
        Assert.Equal(Direction.East, entity.Intent);
        Assert.Equal(new IServerMessage[] { new EntityMoved(1, 4, 3, 250) }, _sessions.SentTo(1));
        Assert.Equal(1, _step.MessagesReceived);
    }

    [Fact]
    public void InvalidMoveIntent_IsCountedAndIgnored()
    {
        EnterGame(1, "Ana");
        _sessions.Sends.Clear();

        Send(1, new MoveIntent((Direction)200));
        Run();

        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal((3, 3), (entity.X, entity.Y));
        Assert.Empty(_sessions.Sends);
        Assert.Equal(1, _step.MessagesReceived);
    }

    [Fact]
    public void RejectedHandshake_DoesNotJoinZone()
    {
        Connect(1);
        Hello(1, "Ana", Protocol.Version + 1);

        Run();

        Assert.False(_zone.HasSession(1));
        Assert.Equal(0, _zone.Count);
        Assert.Empty(_sessions.Sends);
        Assert.Single(_sessions.SendAndDisconnects);
    }

    [Fact]
    public void MessageBeforeHello_DoesNotJoinZoneNorCount()
    {
        Connect(1);
        Send(1, new MoveIntent(Direction.North));

        Run();

        Assert.False(_zone.HasSession(1));
        Assert.Equal(0, _step.MessagesReceived);
        Assert.Single(_sessions.Disconnects);
    }

    [Fact]
    public void RepeatedHello_ClosesButLeavesZoneOnlyOnDisconnected()
    {
        EnterGame(1, "Ana");
        EnterGame(2, "Brann");
        _sessions.Sends.Clear();

        Hello(1, "Ana");
        Run();

        Assert.Single(_sessions.Disconnects);
        Assert.True(_zone.HasSession(1));

        // A intenção de uma sessão fechada não chega mais à zona.
        Send(1, new MoveIntent(Direction.East));
        Run();
        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal((3, 3), (entity.X, entity.Y));

        Drop(1);
        Run();

        Assert.False(_zone.HasSession(1));
        Assert.Equal(new IServerMessage[] { new EntityDespawned(1) }, _sessions.SentTo(2));
    }

    [Fact]
    public void ConnectAndDisconnectWithoutHandshake_DoNotTouchZone()
    {
        Connect(1);
        Drop(1);

        Run();

        Assert.Equal(0, _zone.Count);
        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void HandshakeTimeout_IsStillApplied()
    {
        Connect(1);
        Run();

        Run(5000);

        Assert.Single(_sessions.Disconnects);
        Assert.False(_zone.HasSession(1));
    }

    [Fact]
    public void Run_StepsZoneEvenWithoutCommands()
    {
        EnterGame(1, "Ana");
        Send(1, new MoveIntent(Direction.East));
        Run();
        _sessions.Sends.Clear();

        // Sem novos comandos: a intenção continua e a zona anda ao fim do passo.
        for (var i = 0; i < 5; i++)
        {
            Run();
        }

        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal((5, 3), (entity.X, entity.Y));
        Assert.Equal(new IServerMessage[] { new EntityMoved(1, 5, 3, 250) }, _sessions.SentTo(1));
    }
}
