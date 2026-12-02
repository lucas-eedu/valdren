using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Testes da zona sem rede: o tempo vem do <see cref="FakeClock"/> e a rede é
/// um <see cref="RecordingSessionControl"/> que só registra os envios.
/// </summary>
public class ZoneTests
{
    private const string ZoneId = "zona-de-teste";

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();

    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    private Zone CreateZone(ZoneGrid grid, int entryX, int entryY, ZoneOptions? options = null) =>
        new(ZoneId, grid, entryX, entryY, _clock, _sessions, options);

    private static ZoneEntityInfo EntityOf(Zone zone, long sessionId)
    {
        Assert.True(zone.TryGetEntity(sessionId, out var info));
        return info;
    }

    private void Tick(Zone zone, int milliseconds = 50)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        zone.Step();
    }

    // Entrada e saída

    [Fact]
    public void Join_PlacesEntityAtEntryStoppedAndSendsWelcomeThenOwnSpawn()
    {
        var zone = CreateZone(Open(5, 5), 2, 3);

        var id = zone.Join(10, "Ana");

        Assert.Equal(1, id);
        Assert.Equal(1, zone.Count);
        Assert.True(zone.HasSession(10));
        Assert.Equal(new ZoneEntityInfo(1, "Ana", 2, 3, Direction.None, false), EntityOf(zone, 10));
        Assert.Equal(
            new IServerMessage[] { new ServerWelcome(1, ZoneId), new EntitySpawned(1, "Ana", 2, 3), TestAppearance.Empty(1) },
            _sessions.SentTo(10));
    }

    [Fact]
    public void Join_SecondPlayerReceivesEveryoneAndOthersReceiveItsSpawn()
    {
        var zone = CreateZone(Open(5, 5), 2, 2);
        zone.Join(10, "Ana");
        _sessions.Sends.Clear();

        var id = zone.Join(20, "Brann");

        Assert.Equal(2, id);
        Assert.Equal(
            new IServerMessage[]
            {
                new ServerWelcome(2, ZoneId),
                new EntitySpawned(1, "Ana", 2, 2),
                TestAppearance.Empty(1),
                new EntitySpawned(2, "Brann", 2, 2),
                TestAppearance.Empty(2),
            },
            _sessions.SentTo(20));
        Assert.Equal(
            new IServerMessage[] { new EntitySpawned(2, "Brann", 2, 2), TestAppearance.Empty(2) }, _sessions.SentTo(10));
    }

    [Fact]
    public void Join_SpawnOfOthersUsesTheirCurrentPosition()
    {
        var zone = CreateZone(Open(5, 5), 2, 2);
        zone.Join(10, "Ana");
        zone.SetIntent(10, Direction.East);
        Tick(zone);
        _sessions.Sends.Clear();

        zone.Join(20, "Brann");

        Assert.Contains(new EntitySpawned(1, "Ana", 3, 2), _sessions.SentTo(20));
    }

    [Fact]
    public void Join_SameSessionTwice_IsIgnored()
    {
        var zone = CreateZone(Open(5, 5), 2, 2);
        var first = zone.Join(10, "Ana");
        _sessions.Sends.Clear();

        var second = zone.Join(10, "Ana");

        Assert.Equal(first, second);
        Assert.Equal(1, zone.Count);
        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void Leave_RemovesEntityAndSendsDespawnToOthersOnly()
    {
        var zone = CreateZone(Open(5, 5), 2, 2);
        zone.Join(10, "Ana");
        zone.Join(20, "Brann");
        _sessions.Sends.Clear();

        zone.Leave(20);

        Assert.False(zone.HasSession(20));
        Assert.False(zone.TryGetEntity(20, out _));
        Assert.Equal(1, zone.Count);
        Assert.Equal(new IServerMessage[] { new EntityDespawned(2) }, _sessions.SentTo(10));
        Assert.Empty(_sessions.SentTo(20));
    }

    [Fact]
    public void Leave_UnknownOrRepeated_DoesNothing()
    {
        var zone = CreateZone(Open(5, 5), 2, 2);
        zone.Join(10, "Ana");
        zone.Join(20, "Brann");
        zone.Leave(20);
        _sessions.Sends.Clear();

        zone.Leave(20);
        zone.Leave(99);

        Assert.Equal(1, zone.Count);
        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void EntityIds_AreNeverReused()
    {
        var zone = CreateZone(Open(5, 5), 2, 2);
        zone.Join(10, "Ana");
        zone.Leave(10);

        var id = zone.Join(20, "Brann");

        Assert.Equal(2, id);
    }

    [Fact]
    public void LeftEntity_NoLongerMovesOrReceives()
    {
        var zone = CreateZone(Open(5, 5), 2, 2);
        zone.Join(10, "Ana");
        zone.SetIntent(10, Direction.East);
        zone.Leave(10);
        _sessions.Sends.Clear();

        Tick(zone);

        Assert.Empty(_sessions.Sends);
    }

    // Movimento nas 8 direções

    [Theory]
    [InlineData(Direction.North, 2, 1)]
    [InlineData(Direction.NorthEast, 3, 1)]
    [InlineData(Direction.East, 3, 2)]
    [InlineData(Direction.SouthEast, 3, 3)]
    [InlineData(Direction.South, 2, 3)]
    [InlineData(Direction.SouthWest, 1, 3)]
    [InlineData(Direction.West, 1, 2)]
    [InlineData(Direction.NorthWest, 1, 1)]
    public void Step_MovesOneTileInEachOfTheEightDirections(Direction direction, int expectedX, int expectedY)
    {
        var zone = CreateZone(Open(5, 5), 2, 2);
        zone.Join(10, "Ana");
        _sessions.Sends.Clear();

        zone.SetIntent(10, direction);
        zone.Step();

        var entity = EntityOf(zone, 10);
        Assert.Equal((expectedX, expectedY), (entity.X, entity.Y));
        Assert.True(entity.IsMoving);
        var duration = direction.IsDiagonal() ? 350 : 250;
        Assert.Equal(
            new IServerMessage[] { new EntityMoved(1, expectedX, expectedY, duration) },
            _sessions.SentTo(10));
    }

    [Fact]
    public void Step_WithoutIntent_DoesNotMove()
    {
        var zone = CreateZone(Open(5, 5), 2, 2);
        zone.Join(10, "Ana");
        _sessions.Sends.Clear();

        Tick(zone);
        Tick(zone);

        Assert.Equal((2, 2), (EntityOf(zone, 10).X, EntityOf(zone, 10).Y));
        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void Step_KeepsWalkingWhileIntentLastsAndStopsWithNone()
    {
        var zone = CreateZone(Open(10, 1), 0, 0);
        zone.Join(10, "Ana");
        zone.SetIntent(10, Direction.East);

        zone.Step();
        Tick(zone, 250);
        Assert.Equal(2, EntityOf(zone, 10).X);

        // None não corta o passo em curso: só impede o próximo.
        zone.SetIntent(10, Direction.None);
        Assert.True(EntityOf(zone, 10).IsMoving);
        Tick(zone, 250);
        Tick(zone, 250);

        var entity = EntityOf(zone, 10);
        Assert.Equal(2, entity.X);
        Assert.False(entity.IsMoving);
        Assert.Equal(Direction.None, entity.Intent);
    }

    [Fact]
    public void Step_MovedIsSentToEverySessionIncludingTheMover()
    {
        var zone = CreateZone(Open(5, 5), 2, 2);
        zone.Join(10, "Ana");
        zone.Join(20, "Brann");
        _sessions.Sends.Clear();

        zone.SetIntent(20, Direction.South);
        zone.Step();

        var moved = new EntityMoved(2, 2, 3, 250);
        Assert.Equal(new IServerMessage[] { moved }, _sessions.SentTo(10));
        Assert.Equal(new IServerMessage[] { moved }, _sessions.SentTo(20));
    }

    // Parede e borda

    [Fact]
    public void Step_WallBlocksAndEntityRetriesWhileIntentLasts()
    {
        var zone = CreateZone(ZoneGrid.FromRows(["..#", "..."]), 1, 0);
        zone.Join(10, "Ana");
        _sessions.Sends.Clear();

        zone.SetIntent(10, Direction.East);
        zone.Step();
        Tick(zone, 1000);

        var entity = EntityOf(zone, 10);
        Assert.Equal((1, 0), (entity.X, entity.Y));
        Assert.False(entity.IsMoving);
        Assert.Empty(_sessions.Sends);

        // A intenção continua valendo: trocando para uma direção livre, anda.
        zone.SetIntent(10, Direction.South);
        Tick(zone);
        Assert.Equal((1, 1), (EntityOf(zone, 10).X, EntityOf(zone, 10).Y));
    }

    [Theory]
    [InlineData(Direction.North)]
    [InlineData(Direction.NorthWest)]
    [InlineData(Direction.West)]
    [InlineData(Direction.SouthWest)]
    [InlineData(Direction.NorthEast)]
    public void Step_EdgeOfZoneBlocks(Direction direction)
    {
        var zone = CreateZone(Open(3, 3), 0, 0);
        zone.Join(10, "Ana");
        _sessions.Sends.Clear();

        zone.SetIntent(10, direction);
        zone.Step();

        Assert.Equal((0, 0), (EntityOf(zone, 10).X, EntityOf(zone, 10).Y));
        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void Step_TestZoneBorderBlocks()
    {
        var zone = CreateZone(TestZone.Grid, 1, 1);
        zone.Join(10, "Ana");
        _sessions.Sends.Clear();

        zone.SetIntent(10, Direction.North);
        zone.Step();
        zone.SetIntent(10, Direction.West);
        Tick(zone);

        Assert.Equal((1, 1), (EntityOf(zone, 10).X, EntityOf(zone, 10).Y));
        Assert.Empty(_sessions.Sends);
    }

    // Quina na diagonal

    [Theory]
    [InlineData(".#.|...|...")] // vizinho norte bloqueado
    [InlineData("...|..#|...")] // vizinho leste bloqueado
    [InlineData(".##|..#|...")] // os dois bloqueados
    [InlineData("..#|...|...")] // o próprio destino bloqueado
    public void Step_DiagonalNeedsTargetAndBothOrthogonalNeighboursFree(string rows)
    {
        var zone = CreateZone(ZoneGrid.FromRows(rows.Split('|')), 1, 1);
        zone.Join(10, "Ana");
        _sessions.Sends.Clear();

        zone.SetIntent(10, Direction.NorthEast);
        zone.Step();
        Tick(zone, 1000);

        Assert.Equal((1, 1), (EntityOf(zone, 10).X, EntityOf(zone, 10).Y));
        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void Step_DiagonalWithEverythingFree_Moves()
    {
        var zone = CreateZone(ZoneGrid.FromRows(["...", "...", "#.."]), 1, 1);
        zone.Join(10, "Ana");

        zone.SetIntent(10, Direction.NorthEast);
        zone.Step();

        Assert.Equal((2, 0), (EntityOf(zone, 10).X, EntityOf(zone, 10).Y));
    }

    // Duração do passo

    [Fact]
    public void Step_Straight_DoesNotMoveAgainBefore250Ms()
    {
        var zone = CreateZone(Open(10, 1), 0, 0);
        zone.Join(10, "Ana");
        zone.SetIntent(10, Direction.East);
        zone.Step();
        Assert.Equal(1, EntityOf(zone, 10).X);

        // Ciclo de 50 ms: 4 passos depois ainda está andando.
        for (var i = 0; i < 4; i++)
        {
            Tick(zone);
            Assert.Equal(1, EntityOf(zone, 10).X);
            Assert.True(EntityOf(zone, 10).IsMoving);
        }

        // No 5º passo (250 ms) o passo acabou e o próximo começa.
        Tick(zone);
        Assert.Equal(2, EntityOf(zone, 10).X);
    }

    [Fact]
    public void Step_Diagonal_DoesNotMoveAgainBefore350Ms()
    {
        var zone = CreateZone(Open(10, 10), 0, 0);
        zone.Join(10, "Ana");
        zone.SetIntent(10, Direction.SouthEast);
        zone.Step();
        Assert.Equal((1, 1), (EntityOf(zone, 10).X, EntityOf(zone, 10).Y));

        for (var i = 0; i < 6; i++)
        {
            Tick(zone);
            Assert.Equal((1, 1), (EntityOf(zone, 10).X, EntityOf(zone, 10).Y));
        }

        Tick(zone);
        Assert.Equal((2, 2), (EntityOf(zone, 10).X, EntityOf(zone, 10).Y));
        Assert.Contains(new EntityMoved(1, 2, 2, 350), _sessions.SentTo(10));
    }

    [Fact]
    public void Step_DurationComesFromOptions()
    {
        var options = new ZoneOptions { StepDurationMs = 100, DiagonalFactor = 1.5 };
        var zone = CreateZone(Open(10, 10), 0, 0, options);
        zone.Join(10, "Ana");
        _sessions.Sends.Clear();

        zone.SetIntent(10, Direction.East);
        zone.Step();
        Tick(zone, 99);
        Tick(zone, 1);
        zone.SetIntent(10, Direction.SouthEast);
        Tick(zone, 100);

        Assert.Equal(
            new IServerMessage[]
            {
                new EntityMoved(1, 1, 0, 100),
                new EntityMoved(1, 2, 0, 100),
                new EntityMoved(1, 3, 1, 150),
            },
            _sessions.SentTo(10));
    }

    // Dois jogadores no mesmo tile

    [Fact]
    public void TwoPlayers_ShareTheEntryTile()
    {
        var zone = CreateZone(Open(5, 5), 2, 2);

        zone.Join(10, "Ana");
        zone.Join(20, "Brann");

        Assert.Equal((2, 2), (EntityOf(zone, 10).X, EntityOf(zone, 10).Y));
        Assert.Equal((2, 2), (EntityOf(zone, 20).X, EntityOf(zone, 20).Y));
    }

    [Fact]
    public void TwoPlayers_CanEnterTheSameTileAndPassThrough()
    {
        var zone = CreateZone(Open(5, 1), 0, 0);
        zone.Join(10, "Ana");
        zone.SetIntent(10, Direction.East);
        zone.Step();
        zone.SetIntent(10, Direction.None);
        zone.Join(20, "Brann");

        // Brann entra no tile ocupado por Ana e segue além dela.
        zone.SetIntent(20, Direction.East);
        Tick(zone);
        Assert.Equal(1, EntityOf(zone, 20).X);
        Assert.Equal(1, EntityOf(zone, 10).X);

        Tick(zone, 250);
        Assert.Equal(2, EntityOf(zone, 20).X);
        Assert.Equal(1, EntityOf(zone, 10).X);
    }

    // Intenção inválida

    [Theory]
    [InlineData((byte)9)]
    [InlineData((byte)255)]
    public void SetIntent_UnknownDirection_IsIgnoredWithoutChangingAnything(byte value)
    {
        var zone = CreateZone(Open(5, 5), 2, 2);
        zone.Join(10, "Ana");
        zone.SetIntent(10, Direction.North);
        _sessions.Sends.Clear();

        zone.SetIntent(10, (Direction)value);

        Assert.Equal(Direction.North, EntityOf(zone, 10).Intent);
        zone.Step();
        Assert.Equal((2, 1), (EntityOf(zone, 10).X, EntityOf(zone, 10).Y));
    }

    [Fact]
    public void SetIntent_UnknownDirectionFromStopped_DoesNotMove()
    {
        var zone = CreateZone(Open(5, 5), 2, 2);
        zone.Join(10, "Ana");
        _sessions.Sends.Clear();

        zone.SetIntent(10, (Direction)9);
        zone.Step();

        Assert.Equal(Direction.None, EntityOf(zone, 10).Intent);
        Assert.Equal((2, 2), (EntityOf(zone, 10).X, EntityOf(zone, 10).Y));
        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void SetIntent_SessionWithoutEntity_IsIgnored()
    {
        var zone = CreateZone(Open(5, 5), 2, 2);
        zone.Join(10, "Ana");
        _sessions.Sends.Clear();

        zone.SetIntent(99, Direction.East);
        zone.Step();

        Assert.False(zone.HasSession(99));
        Assert.Equal(1, zone.Count);
        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void FailedSend_IsIgnored()
    {
        var zone = CreateZone(Open(5, 5), 2, 2);
        _sessions.Failing.Add(20);
        zone.Join(10, "Ana");
        zone.Join(20, "Brann");

        zone.SetIntent(10, Direction.East);
        zone.Step();
        zone.Leave(10);

        Assert.Equal(1, zone.Count);
        Assert.True(zone.HasSession(20));
    }

    // Construção

    [Fact]
    public void Constructor_RejectsBlockedOrOutsideEntry()
    {
        var grid = ZoneGrid.FromRows(["#.", ".."]);

        Assert.Throws<ArgumentException>(() => CreateZone(grid, 0, 0));
        Assert.Throws<ArgumentException>(() => CreateZone(grid, 5, 0));
        Assert.Throws<ArgumentException>(() => CreateZone(grid, -1, 1));
    }

    [Fact]
    public void Constructor_RejectsInvalidOptions()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CreateZone(Open(3, 3), 1, 1, new ZoneOptions { StepDurationMs = 0 }));
    }

    [Fact]
    public void TestZoneEntry_IsAcceptedAsEntryPoint()
    {
        var zone = CreateZone(TestZone.Grid, TestZone.EntryX, TestZone.EntryY);

        zone.Join(10, "Ana");

        Assert.Equal((3, 3), (EntityOf(zone, 10).X, EntityOf(zone, 10).Y));
    }
}

/// <summary>
/// Testes dos valores do movimento (provisórios).
/// </summary>
public class ZoneOptionsTests
{
    [Fact]
    public void Defaults_Are250MsAndFactor1_4()
    {
        var options = new ZoneOptions();

        Assert.Equal(250, options.StepDurationMs);
        Assert.Equal(1.4, options.DiagonalFactor);
        Assert.Equal(350, options.DiagonalStepDurationMs);
        options.Validate();
    }

    [Theory]
    [InlineData(100, 1.5, 150)]
    [InlineData(200, 1.0, 200)]
    [InlineData(300, 1.41, 423)]
    [InlineData(251, 1.4, 351)] // 351,4 arredonda para 351.
    public void DiagonalDuration_IsRounded(int step, double factor, int expected)
    {
        var options = new ZoneOptions { StepDurationMs = step, DiagonalFactor = factor };

        Assert.Equal(expected, options.DiagonalStepDurationMs);
    }

    [Theory]
    [InlineData(0, 1.4)]
    [InlineData(-1, 1.4)]
    [InlineData(250, 0.99)]
    [InlineData(250, 0)]
    [InlineData(250, double.NaN)]
    [InlineData(250, double.PositiveInfinity)]
    [InlineData(int.MaxValue, 2.0)]
    public void Validate_RejectsInvalidValues(int step, double factor)
    {
        var options = new ZoneOptions { StepDurationMs = step, DiagonalFactor = factor };

        Assert.Throws<ArgumentOutOfRangeException>(options.Validate);
    }
}

/// <summary>
/// <see cref="ISessionControl"/> falso: registra os envios e pode simular
/// falha de envio para algumas sessões.
/// </summary>
public sealed class RecordingSessionControl : ISessionControl
{
    /// <summary>Envios feitos, em ordem (inclusive os que falharam).</summary>
    public List<(long SessionId, IServerMessage Message)> Sends { get; } = [];

    /// <summary>Pedidos de enviar e fechar.</summary>
    public List<(long SessionId, IServerMessage Message, string Reason)> SendAndDisconnects { get; } = [];

    /// <summary>Pedidos de fechar.</summary>
    public List<(long SessionId, string Reason)> Disconnects { get; } = [];

    /// <summary>Sessões cujo envio falha (como uma sessão caindo).</summary>
    public HashSet<long> Failing { get; } = [];

    /// <summary>Mensagens enviadas a uma sessão, em ordem.</summary>
    public IServerMessage[] SentTo(long sessionId) =>
        Sends.Where(s => s.SessionId == sessionId).Select(s => s.Message).ToArray();

    /// <inheritdoc />
    public bool TrySend(long sessionId, IServerMessage message)
    {
        Sends.Add((sessionId, message));
        return !Failing.Contains(sessionId);
    }

    /// <inheritdoc />
    public void Disconnect(long sessionId, string reason) => Disconnects.Add((sessionId, reason));

    /// <inheritdoc />
    public void SendAndDisconnect(long sessionId, IServerMessage message, string reason) =>
        SendAndDisconnects.Add((sessionId, message, reason));
}
