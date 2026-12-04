using Valdren.Server;
using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// Inventário no passo do ciclo, sem rede nem banco: o <see cref="InventoryState"/>
/// ao entrar, o <see cref="MoveInventoryItem"/> com um <see cref="InventorySlotChanged"/>
/// por espaço mudado, pedido inválido sem resposta e a cópia de salvamento
/// com o inventário.
/// </summary>
public class InventoryStepTests
{
    private const string Stone = "pedra-com-marca";
    private const string Sword = "espada-de-desbravador";

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly CommandQueue _commands = new();
    private readonly FakeAccountAuthenticator _accounts;
    private readonly FakeCharacterRequests _characters;
    private readonly RecordingSnapshotSink _saver = new();
    private readonly HandshakeGate _gate;
    private readonly Zone _zone;
    private readonly GameStep _step;

    public InventoryStepTests()
    {
        _accounts = new FakeAccountAuthenticator(_commands);
        _characters = new FakeCharacterRequests(_commands);
        _gate = new HandshakeGate(_clock, _sessions, _accounts, _characters);
        _zone = new Zone("zona-de-teste", TestZone.Grid, TestZone.EntryX, TestZone.EntryY, _clock, _sessions);
        _step = new GameStep(
            _commands, _gate, new GameWorld([_zone], "zona-de-teste", TextWriter.Null), _saver, _clock,
            TestGameData.Real, _sessions, utcNow: () => Now);
    }

    private static DateTimeOffset Now { get; } = new(2026, 12, 2, 16, 0, 0, TimeSpan.Zero);

    private void Send(long id, IMessage message) => Assert.True(_commands.TryWrite(IncomingCommand.Received(id, message)));

    private void Run(int milliseconds = 50)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        _step.Run();
    }

    private long EnterGame(long id, string name, params InventoryEntry[] inventory)
    {
        var characterId = _characters.Seed(_accounts.IdOf(name), name, inventory: inventory);
        Assert.True(_commands.TryWrite(IncomingCommand.Connected(id)));
        Send(id, new ClientHello(Protocol.Version));
        Send(id, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword));
        Run();
        Send(id, new EnterWorldRequest(name));
        Run();
        return characterId;
    }

    private InventorySlotChanged[] ChangesSentTo(long id) => _sessions.SentTo(id).OfType<InventorySlotChanged>().ToArray();

    [Fact]
    public void EnterWorld_SendsInventoryStateRightAfterPlayerStatusAndLearnedSkills()
    {
        EnterGame(1, "Ana", new InventoryEntry(7, Stone, 12), new InventoryEntry(2, Sword, 1));

        var sent = _sessions.SentTo(1);
        var status = Array.FindIndex(sent, m => m is PlayerStatus);
        Assert.True(status >= 0);
        Assert.Equal(new KarmaChanged(0), sent[status + 1]);
        Assert.IsType<LearnedSkills>(sent[status + 2]);
        Assert.Equal(
            new InventoryState(30, [new InventorySlotState(2, Sword, 1), new InventorySlotState(7, Stone, 12)]),
            sent[status + 3]);
        Assert.Single(sent.OfType<InventoryState>());
    }

    [Fact]
    public void EnterWorld_EmptyInventory_SendsEmptyState()
    {
        EnterGame(1, "Ana");

        Assert.Equal(new InventoryState(30, []), Assert.Single(_sessions.SentTo(1).OfType<InventoryState>()));
    }

    [Fact]
    public void EnterWorld_InvalidInventory_ClosesSessionWithoutJoining()
    {
        EnterGame(1, "Ana", new InventoryEntry(0, "nao-existe", 1));

        Assert.False(_zone.HasSession(1));
        Assert.Equal(0, _step.Online.Count);
        Assert.Single(_sessions.Disconnects);
        Assert.Empty(_sessions.SentTo(1).OfType<InventoryState>());
    }

    [Fact]
    public void MoveToEmptySlot_SendsOneChangePerSlot()
    {
        EnterGame(1, "Ana", new InventoryEntry(0, Stone, 9));
        _sessions.Sends.Clear();

        Send(1, new MoveInventoryItem(0, 5));
        Run();

        Assert.Equal(
            [new InventorySlotChanged(0, string.Empty, 0), new InventorySlotChanged(5, Stone, 9)],
            ChangesSentTo(1));
        Assert.True(_step.Online.TryGet(1, out var character));
        Assert.Equal([new InventoryEntry(5, Stone, 9)], character.Inventory.ToEntries());
    }

    [Fact]
    public void MoveOntoSameStack_MergesAndSendsBothSlots()
    {
        EnterGame(1, "Ana", new InventoryEntry(0, Stone, 9), new InventoryEntry(1, Stone, 15));
        _sessions.Sends.Clear();

        Send(1, new MoveInventoryItem(0, 1));
        Run();

        Assert.Equal(
            [new InventorySlotChanged(0, Stone, 4), new InventorySlotChanged(1, Stone, 20)],
            ChangesSentTo(1));
    }

    [Fact]
    public void MoveOntoOtherItem_Swaps()
    {
        EnterGame(1, "Ana", new InventoryEntry(0, Sword, 1), new InventoryEntry(3, Stone, 2));
        _sessions.Sends.Clear();

        Send(1, new MoveInventoryItem(3, 0));
        Run();

        Assert.Equal(
            [new InventorySlotChanged(0, Stone, 2), new InventorySlotChanged(3, Sword, 1)],
            ChangesSentTo(1));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 30)]
    [InlineData(4, 0)]
    [InlineData(0, 0)]
    public void InvalidMove_IsIgnoredWithoutAnswer(int from, int to)
    {
        EnterGame(1, "Ana", new InventoryEntry(0, Stone, 9));
        _sessions.Sends.Clear();

        Send(1, new MoveInventoryItem(from, to));
        Run();

        Assert.Empty(_sessions.SentTo(1));
        Assert.Empty(_sessions.Disconnects);
        Assert.True(_step.Online.TryGet(1, out var character));
        Assert.Equal([new InventoryEntry(0, Stone, 9)], character.Inventory.ToEntries());
    }

    [Fact]
    public void Move_DoesNotSaveRightAway()
    {
        EnterGame(1, "Ana", new InventoryEntry(0, Stone, 9));

        Send(1, new MoveInventoryItem(0, 5));
        Run();

        Assert.Empty(_saver.Submitted);
    }

    [Fact]
    public void Snapshot_CarriesTheInventoryAsACopy()
    {
        var anaId = EnterGame(1, "Ana", new InventoryEntry(0, Stone, 9), new InventoryEntry(4, Sword, 1));
        Send(1, new MoveInventoryItem(0, 2));
        Run();

        Assert.Equal(1, _step.SnapshotAll());
        var snapshot = Assert.Single(_saver.Submitted);
        Assert.Equal(
            new CharacterSnapshot(
                anaId, "zona-de-teste", 3, 3, 1, 0, 120, 30, Now, [new InventoryEntry(2, Stone, 9), new InventoryEntry(4, Sword, 1)], []),
            snapshot);

        // Mexer no inventário depois não muda a cópia já tirada.
        Send(1, new MoveInventoryItem(2, 10));
        Run();
        Assert.Equal([new InventoryEntry(2, Stone, 9), new InventoryEntry(4, Sword, 1)], snapshot.Inventory);
    }
}
