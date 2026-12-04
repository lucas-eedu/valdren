using Valdren.Server;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Messages;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Troca de zona pelas saídas, sem rede: duas zonas pequenas ligadas por
/// saídas, um <see cref="GameWorld"/> real e a rede num
/// <see cref="RecordingSessionControl"/>.
/// </summary>
/// <remarks>
/// Zona <c>a</c> (10×5, entrada em (7, 2)) tem uma saída na coluna 9 para
/// <c>b</c> (1, 2). Zona <c>b</c> (10×5, entrada em (5, 2)) tem uma saída na
/// coluna 0 para <c>a</c> (8, 2).
/// </remarks>
public class ZoneChangeTests
{
    private const int Step = ZoneOptions.DefaultStepDurationMs;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly EntityIdAllocator _ids = new();
    private readonly StringWriter _log = new();

    private static readonly ZoneExit AToB = new(9, 0, 1, 5, "b", 1, 2);
    private static readonly ZoneExit BToA = new(0, 0, 1, 5, "a", 8, 2);

    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    private Zone CreateZone(string id, int entryX, int entryY, params ZoneExit[] exits) =>
        new(id, Open(10, 5), entryX, entryY, _clock, _sessions, ids: _ids, exits: exits);

    private (GameWorld World, Zone A, Zone B) CreateWorld(ZoneExit? extraExitInA = null)
    {
        var aExits = extraExitInA is null ? new[] { AToB } : new[] { AToB, extraExitInA };
        var a = CreateZone("a", 7, 2, aExits);
        var b = CreateZone("b", 5, 2, BToA);
        return (new GameWorld([a, b], "a", _log), a, b);
    }

    private void Tick(GameWorld world, int milliseconds = Step)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        world.Step();
    }

    private string[] LogLines() =>
        _log.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Leva a sessão, já na zona <c>a</c> na entrada, até a zona <c>b</c> pela saída leste.</summary>
    private void WalkFromAToB(GameWorld world, long sessionId)
    {
        world.SetIntent(sessionId, Direction.East);
        Tick(world); // (7,2) -> (8,2)
        Tick(world); // (8,2) -> (9,2), dentro da saída
        Tick(world); // fim do passo dentro da saída: troca
    }

    [Fact]
    public void FinishingStepInsideExit_MovesToDestinationStoppedWithSameIdAndName()
    {
        var (world, a, b) = CreateWorld();
        world.Join(1, "Ana");
        world.Join(2, "Brann");
        world.SetIntent(1, Direction.East);

        Tick(world);
        Tick(world);

        // O passo que entra na saída acabou de começar: ainda não troca.
        Assert.True(a.TryGetEntity(1, out var inside));
        Assert.Equal((9, 2), (inside.X, inside.Y));
        Assert.True(inside.IsMoving);
        Assert.Empty(world.Transfers);
        _sessions.Sends.Clear();

        Tick(world);

        Assert.Equal([1L], world.Transfers);
        Assert.False(a.HasSession(1));
        Assert.True(world.TryGetZoneOf(1, out var zone));
        Assert.Same(b, zone);
        Assert.True(b.TryGetEntity(1, out var arrived));
        Assert.Equal(new ZoneEntityInfo(1, "Ana", 1, 2, Direction.None, false, false), arrived);
        Assert.Equal(
            new IServerMessage[] { new ZoneChange("b", 1, 2), new EntitySpawned(1, "Ana", 1, 2), TestAppearance.Empty(1) },
            _sessions.SentTo(1));
        Assert.Equal(new IServerMessage[] { new EntityDespawned(1) }, _sessions.SentTo(2));
        Assert.DoesNotContain(_sessions.Sends, s => s.Message is ServerWelcome);

        // A lista é refeita a cada passo.
        Tick(world);
        Assert.Empty(world.Transfers);
    }

    [Fact]
    public void Arriving_ReceivesEveryoneInDestinationAndTheyReceiveItsSpawn()
    {
        var (world, a, b) = CreateWorld();
        world.Join(1, "Ana");
        world.Join(2, "Brann");
        WalkFromAToB(world, 1);
        world.SetIntent(2, Direction.East);
        Tick(world);
        Tick(world);
        _sessions.Sends.Clear();

        Tick(world);

        Assert.Equal(0, a.Count);
        Assert.Equal(2, b.Count);
        Assert.Equal(
            new IServerMessage[]
            {
                new ZoneChange("b", 1, 2),
                new EntitySpawned(1, "Ana", 1, 2),
                TestAppearance.Empty(1),
                new EntitySpawned(2, "Brann", 1, 2),
                TestAppearance.Empty(2),
            },
            _sessions.SentTo(2));
        Assert.Equal(
            new IServerMessage[] { new EntitySpawned(2, "Brann", 1, 2), TestAppearance.Empty(2) }, _sessions.SentTo(1));
    }

    [Fact]
    public void ChangingZone_KeepsTheLook()
    {
        var (world, _, b) = CreateWorld();
        Assert.True(TestGameData.Real.TryGetClass("dk", out var cls));
        var stats = StatCalculator.Compute(cls, 1);
        var combat = new PlayerCombatant(1, stats, Vitals.FromStats(stats), cls.BasicAttack, cls.Id, Look: TestAppearance.Other);
        world.Join(1, "Ana", combat);
        b.Join(2, "Brann");
        _sessions.Sends.Clear();

        WalkFromAToB(world, 1);

        var expected = new EntityAppearance(1, Valdren.Shared.Items.Equipment.EmptyAppearance(), TestAppearance.Other);
        Assert.Contains(expected, _sessions.SentTo(1));
        Assert.Contains(expected, _sessions.SentTo(2));
    }

    [Fact]
    public void EntityIds_AreUniqueAcrossZonesAndNotRepeatedAfterChange()
    {
        var (world, a, b) = CreateWorld();

        Assert.Equal(1, world.Join(1, "Ana"));
        Assert.Equal(2, world.Join(2, "Brann"));
        WalkFromAToB(world, 1);
        Assert.Equal(3, world.Join(3, "Cael"));

        Assert.True(b.TryGetEntity(1, out var ana));
        Assert.True(a.TryGetEntity(2, out var brann));
        Assert.True(a.TryGetEntity(3, out var cael));
        Assert.Equal([1, 2, 3], new[] { ana.EntityId, brann.EntityId, cael.EntityId });
    }

    [Fact]
    public void StepEndingOutsideExit_DoesNotChangeZone()
    {
        var (world, a, _) = CreateWorld();
        world.Join(1, "Ana");
        world.SetIntent(1, Direction.West);

        for (var i = 0; i < 10; i++)
        {
            Tick(world);
        }

        Assert.True(a.TryGetEntity(1, out var info));
        Assert.Equal((0, 2), (info.X, info.Y));
        Assert.DoesNotContain(_sessions.Sends, s => s.Message is ZoneChange);
    }

    [Fact]
    public void ChangingBack_ReturnsToOriginZone()
    {
        var (world, a, b) = CreateWorld();
        world.Join(1, "Ana");
        WalkFromAToB(world, 1);

        world.SetIntent(1, Direction.West);
        Tick(world); // (1,2) -> (0,2), dentro da saída de volta
        Tick(world); // fim do passo: troca

        Assert.False(b.HasSession(1));
        Assert.True(a.TryGetEntity(1, out var info));
        Assert.Equal((8, 2), (info.X, info.Y));
        Assert.Equal(1, info.EntityId);
    }

    [Fact]
    public void ExitToMissingZone_IsInertAndLoggedOnce()
    {
        var toNowhere = new ZoneExit(0, 0, 1, 5, "nao-existe", 3, 3);
        var (world, a, _) = CreateWorld(toNowhere);

        var line = Assert.Single(LogLines());
        Assert.Contains("'a'", line);
        Assert.Contains("nao-existe", line);
        Assert.Contains("x=0, y=0", line);
        Assert.True(a.IsExitActive(0));
        Assert.False(a.IsExitActive(1));

        world.Join(1, "Ana");
        world.SetIntent(1, Direction.West);
        for (var i = 0; i < 12; i++)
        {
            Tick(world);
        }

        Assert.True(a.TryGetEntity(1, out var info));
        Assert.Equal((0, 2), (info.X, info.Y));
        Assert.DoesNotContain(_sessions.Sends, s => s.Message is ZoneChange);
        Assert.Single(LogLines());
    }

    [Theory]
    [InlineData(10, 2)] // fora da grade
    [InlineData(-1, 2)] // fora da grade
    [InlineData(4, 4)] // bloqueado
    public void ExitWithInvalidDestinationTile_IsInertAndLoggedOnce(int destX, int destY)
    {
        var a = CreateZone("a", 7, 2, new ZoneExit(9, 0, 1, 5, "b", destX, destY));
        var bGrid = ZoneGrid.FromRows(
        [
            "..........",
            "..........",
            "..........",
            "..........",
            "....#.....",
        ]);
        var b = new Zone("b", bGrid, 5, 2, _clock, _sessions, ids: _ids);
        var world = new GameWorld([a, b], "a", _log);

        Assert.Single(LogLines());
        Assert.False(a.IsExitActive(0));

        world.Join(1, "Ana");
        WalkFromAToB(world, 1);

        Assert.True(a.HasSession(1));
        Assert.DoesNotContain(_sessions.Sends, s => s.Message is ZoneChange);
    }

    [Fact]
    public void InCombat_BlocksExitUntilAnotherStepEndsInsideAfterCombat()
    {
        var (world, a, b) = CreateWorld();
        world.Join(1, "Ana");
        Assert.True(a.TryGetEntity(1, out var start));
        Assert.False(start.InCombat);

        a.SetInCombat(1, true);
        WalkFromAToB(world, 1);
        world.SetIntent(1, Direction.None);
        Tick(world);

        Assert.True(a.TryGetEntity(1, out var blocked));
        Assert.Equal((9, 2), (blocked.X, blocked.Y));
        Assert.True(blocked.InCombat);
        Assert.False(b.HasSession(1));

        // Fora de combate, ficar parado na saída não troca: precisa terminar outro passo dentro dela.
        a.SetInCombat(1, false);
        Tick(world);
        Assert.True(a.HasSession(1));

        world.SetIntent(1, Direction.West);
        Tick(world); // (9,2) -> (8,2)
        world.SetIntent(1, Direction.East);
        Tick(world); // fim do passo fora da saída; (8,2) -> (9,2)
        Tick(world); // fim do passo dentro da saída: troca

        Assert.False(a.HasSession(1));
        Assert.True(b.TryGetEntity(1, out var arrived));
        Assert.Equal((1, 2), (arrived.X, arrived.Y));
        Assert.False(arrived.InCombat);
    }

    [Fact]
    public void ZoneAlone_WithoutWorld_KeepsExitsInactiveAndWalksThrough()
    {
        var a = CreateZone("a", 7, 2, AToB);
        a.Join(1, "Ana");
        a.SetIntent(1, Direction.East);

        for (var i = 0; i < 5; i++)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(Step));
            a.Step();
            Assert.Empty(a.ExitRequests);
        }

        Assert.True(a.TryGetEntity(1, out var info));
        Assert.Equal((9, 2), (info.X, info.Y));
    }

    [Fact]
    public void ZoneWithActiveExit_OnlyExposesRequestWithoutMoving()
    {
        var a = CreateZone("a", 7, 2, AToB);
        a.ActivateExit(0);
        a.Join(1, "Ana");
        a.SetIntent(1, Direction.East);

        _clock.Advance(TimeSpan.FromMilliseconds(Step));
        a.Step();
        _clock.Advance(TimeSpan.FromMilliseconds(Step));
        a.Step();
        Assert.Empty(a.ExitRequests);
        _clock.Advance(TimeSpan.FromMilliseconds(Step));
        a.Step();

        Assert.Equal(new ZoneExitRequest(1, AToB), Assert.Single(a.ExitRequests));
        Assert.True(a.TryGetEntity(1, out var info));
        Assert.Equal((9, 2), (info.X, info.Y));
    }

    [Fact]
    public void Join_WithoutEntry_Throws()
    {
        var map = new ZoneMap(
            Open(3, 3),
            [],
            [],
            ZoneTileLayer.FromGids(3, 3, new uint[9]),
            ZoneTileLayer.FromGids(3, 3, new uint[9]),
            []);
        var zone = Zone.FromMap("sem-entrada", map, _clock, _sessions);

        Assert.Throws<InvalidOperationException>(() => zone.Join(1, "Ana"));
    }

    [Fact]
    public void GameStep_MoveIntentAfterChangeMovesInNewZoneAndDisconnectLeavesIt()
    {
        var (world, a, b) = CreateWorld();
        var commands = new CommandQueue();
        var accounts = new FakeAccountAuthenticator(commands);
        var characters = new FakeCharacterRequests(commands);
        var gate = new HandshakeGate(_clock, _sessions, accounts, characters);
        var saver = new RecordingSnapshotSink();
        var step = new GameStep(commands, gate, world, saver, _clock, TestGameData.Real, _sessions);

        void Run()
        {
            _clock.Advance(TimeSpan.FromMilliseconds(Step));
            step.Run();
        }

        var characterIds = new Dictionary<long, long>();
        foreach (var (id, name) in new[] { (1L, "Ana"), (2L, "Brann") })
        {
            characterIds[id] = characters.Seed(accounts.IdOf(name), name, "a", 7, 2);
            Assert.True(commands.TryWrite(IncomingCommand.Connected(id)));
            Assert.True(commands.TryWrite(IncomingCommand.Received(id, new ClientHello(Protocol.Version))));
            Assert.True(commands.TryWrite(IncomingCommand.Received(
                id, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword))));
        }

        Run();
        Assert.True(commands.TryWrite(IncomingCommand.Received(1, new EnterWorldRequest("Ana"))));
        Assert.True(commands.TryWrite(IncomingCommand.Received(2, new EnterWorldRequest("Brann"))));
        Run();
        Assert.Equal(2, a.Count);

        // Ana vai para b pela saída leste; a troca salva já com a zona e o tile novos.
        _sessions.Sends.Clear();
        Assert.True(commands.TryWrite(IncomingCommand.Received(1, new MoveIntent(Direction.East))));
        Run();
        Run();
        Assert.Empty(saver.Submitted);
        Run();
        Assert.True(b.HasSession(1));
        var saved = Assert.Single(saver.Submitted);
        Assert.Equal((characterIds[1], "b", 1, 2), (saved.CharacterId, saved.ZoneId, saved.X, saved.Y));

        // A troca de zona não reenvia o estado do jogador.
        Assert.DoesNotContain(_sessions.SentTo(1), m => m is PlayerStatus);

        // Brann também, para ver Ana sair de b depois.
        Assert.True(commands.TryWrite(IncomingCommand.Received(2, new MoveIntent(Direction.East))));
        Run();
        Run();
        Run();
        Assert.True(b.HasSession(2));

        Assert.True(commands.TryWrite(IncomingCommand.Received(1, new MoveIntent(Direction.East))));
        Run();
        Assert.True(b.TryGetEntity(1, out var moved));
        Assert.Equal((2, 2), (moved.X, moved.Y));

        _sessions.Sends.Clear();
        Assert.True(commands.TryWrite(IncomingCommand.Disconnected(1, "teste")));
        Run();

        Assert.False(world.HasSession(1));
        Assert.False(b.HasSession(1));
        Assert.Contains(new EntityDespawned(1), _sessions.SentTo(2));
    }

    [Fact]
    public void RealZones_WalkingNorthFromVilaArrival_ArrivesInPastosAtExitDestination()
    {
        var zonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");
        Assert.True(WorldLoader.TryLoadDirectory(
            zonesDir, "vila-de-tharn", _clock, _sessions, TestGameData.Real, null, _log, out var world, out var error), error);
        var vila = world.Zones["vila-de-tharn"];
        var pastos = world.Zones["pastos-do-moinho"];
        var exit = Assert.Single(vila.Exits);

        // Na Vila do gerador v2 (#146) a entrada fica na praça, sem linha reta
        // até a saída: a Ana entra no tile em que chega quem vem dos Pastos,
        // logo ao sul da saída norte, e anda para o norte.
        var back = Assert.Single(pastos.Exits, e => e.DestinationZone == "vila-de-tharn");
        Assert.Same(vila, world.JoinAt(1, "Ana", "vila-de-tharn", back.DestinationX, back.DestinationY));
        Assert.InRange(back.DestinationX, exit.X, exit.X + exit.Width - 1);
        Assert.True(vila.TryGetEntity(1, out var start));
        var ana = start.EntityId;

        // Brann fica ao lado, para ver a Ana sair da Vila.
        world.JoinAt(2, "Brann", "vila-de-tharn", back.DestinationX + 1, back.DestinationY);
        Assert.True(vila.TryGetEntity(2, out var brann));
        Assert.Equal((back.DestinationX + 1, back.DestinationY), (brann.X, brann.Y));
        world.SetIntent(1, Direction.North);
        for (var i = 0; i < 400 && !pastos.HasSession(1); i++)
        {
            Tick(world);
        }

        Assert.False(vila.HasSession(1));
        Assert.True(pastos.TryGetEntity(1, out var arrived));
        Assert.Equal((exit.DestinationX, exit.DestinationY), (arrived.X, arrived.Y));
        Assert.Equal(ana, arrived.EntityId);
        Assert.Contains(new ZoneChange("pastos-do-moinho", exit.DestinationX, exit.DestinationY), _sessions.SentTo(1));
        Assert.Contains(new EntityDespawned(ana), _sessions.SentTo(2));
    }
}
