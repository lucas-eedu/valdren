using Valdren.Server.World;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Área de interesse por setores na <see cref="Zone"/> e no
/// <see cref="GameWorld"/>, sem rede: grade aberta de 160×160, setores de 16
/// (padrão) e a rede num <see cref="RecordingSessionControl"/>.
/// </summary>
/// <remarks>
/// Com setores de 16, o tile (5, 5) fica no setor (0, 0); a coluna 31 ainda
/// está no alcance dele (setor 1) e a coluna 32 já não (setor 2).
/// </remarks>
public class AreaOfInterestTests
{
    private const int Step = ZoneOptions.DefaultStepDurationMs;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly EntityIdAllocator _ids = new();

    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    private Zone CreateZone(
        string id = "campo",
        int width = 160,
        int height = 160,
        ZoneOptions? options = null,
        ZoneExit[]? exits = null) =>
        new(id, Open(width, height), 5, 5, _clock, _sessions, options, _ids, exits);

    private void Tick(Zone zone)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(Step));
        zone.Step();
    }

    private void Tick(GameWorld world)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(Step));
        world.Step();
    }

    [Fact]
    public void DefaultSectorSize_Is16AndInvalidSizeIsRejected()
    {
        Assert.Equal(16, ZoneOptions.DefaultSectorSize);
        Assert.Equal(16, new ZoneOptions().SectorSize);
        Assert.Equal(16, CreateZone().SectorSize);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZoneOptions { SectorSize = 0 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZoneOptions { SectorSize = -3 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateZone(options: new ZoneOptions { SectorSize = 0 }));
    }

    [Fact]
    public void FarPlayers_DoNotSeeEachOther()
    {
        var zone = CreateZone();

        zone.Join(1, "Ana");
        zone.Arrive(2, 100, "Brann", 100, 100, inCombat: false);

        Assert.Equal(
            new IServerMessage[] { new ServerWelcome(1, "campo"), new EntitySpawned(1, "Ana", 5, 5), TestAppearance.Empty(1) },
            _sessions.SentTo(1));
        Assert.Equal(
            new IServerMessage[]
            {
                new ZoneChange("campo", 100, 100), new EntitySpawned(100, "Brann", 100, 100), TestAppearance.Empty(100),
            },
            _sessions.SentTo(2));
        Assert.False(zone.IsVisibleTo(1, 2));
        Assert.False(zone.IsVisibleTo(2, 1));
        Assert.True(zone.IsVisibleTo(1, 1));
    }

    [Fact]
    public void Join_ReceivesOnlyEntitiesInRangeAndOnlyThoseInRangeReceiveIt()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana");
        zone.Arrive(2, 100, "Brann", 100, 100, inCombat: false);
        zone.Arrive(3, 101, "Cael", 31, 31, inCombat: false);
        _sessions.Sends.Clear();

        zone.Join(4, "Dora");

        Assert.Equal(
            new IServerMessage[]
            {
                new ServerWelcome(2, "campo"),
                new EntitySpawned(1, "Ana", 5, 5),
                TestAppearance.Empty(1),
                new EntitySpawned(101, "Cael", 31, 31),
                TestAppearance.Empty(101),
                new EntitySpawned(2, "Dora", 5, 5),
                TestAppearance.Empty(2),
            },
            _sessions.SentTo(4));
        Assert.Equal(new IServerMessage[] { new EntitySpawned(2, "Dora", 5, 5), TestAppearance.Empty(2) }, _sessions.SentTo(1));
        Assert.Equal(new IServerMessage[] { new EntitySpawned(2, "Dora", 5, 5), TestAppearance.Empty(2) }, _sessions.SentTo(3));
        Assert.Empty(_sessions.SentTo(2));
    }

    [Fact]
    public void MovingOutOfRange_SendsNothingToFarSessions()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana");
        zone.Arrive(2, 100, "Brann", 100, 100, inCombat: false);
        _sessions.Sends.Clear();

        zone.SetIntent(2, Direction.East);
        Tick(zone);
        zone.SetIntent(1, Direction.South);
        Tick(zone);

        Assert.DoesNotContain(_sessions.SentTo(1), m => m is EntityMoved { EntityId: 100 });
        Assert.DoesNotContain(_sessions.SentTo(2), m => m is EntityMoved { EntityId: 1 });
        Assert.Contains(new EntityMoved(100, 101, 100, Step), _sessions.SentTo(2));
    }

    [Fact]
    public void MovingInsideRange_SendsMovedToEveryoneWhoSees()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana");
        zone.Arrive(2, 100, "Brann", 20, 5, inCombat: false);
        zone.Arrive(3, 101, "Cael", 100, 100, inCombat: false);
        _sessions.Sends.Clear();

        zone.SetIntent(2, Direction.East);
        Tick(zone);

        var moved = new EntityMoved(100, 21, 5, Step);
        Assert.Equal(new IServerMessage[] { moved }, _sessions.SentTo(1));
        Assert.Equal(new IServerMessage[] { moved }, _sessions.SentTo(2));
        Assert.Empty(_sessions.SentTo(3));
    }

    [Fact]
    public void ChangingSectorWhileStillSeen_SendsMoved()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana");
        zone.Arrive(2, 100, "Brann", 15, 5, inCombat: false);
        _sessions.Sends.Clear();

        zone.SetIntent(2, Direction.East);
        Tick(zone);

        var moved = new EntityMoved(100, 16, 5, Step);
        Assert.Equal(new IServerMessage[] { moved }, _sessions.SentTo(1));
        Assert.Equal(new IServerMessage[] { moved }, _sessions.SentTo(2));
    }

    [Fact]
    public void Approaching_BothReceiveSpawnOfTheOther()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana");
        zone.Arrive(2, 100, "Brann", 32, 5, inCombat: false);
        Assert.False(zone.IsVisibleTo(1, 2));
        _sessions.Sends.Clear();

        zone.SetIntent(2, Direction.West);
        Tick(zone);

        Assert.True(zone.IsVisibleTo(1, 2));
        Assert.True(zone.IsVisibleTo(2, 1));
        Assert.Equal(
            new IServerMessage[] { new EntitySpawned(100, "Brann", 31, 5), TestAppearance.Empty(100) }, _sessions.SentTo(1));
        Assert.Equal(
            new IServerMessage[] { new EntitySpawned(1, "Ana", 5, 5), TestAppearance.Empty(1), new EntityMoved(100, 31, 5, Step) },
            _sessions.SentTo(2));
    }

    [Fact]
    public void WalkingAway_BothReceiveDespawnOfTheOther()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana");
        zone.Arrive(2, 100, "Brann", 31, 5, inCombat: false);
        Assert.True(zone.IsVisibleTo(1, 2));
        _sessions.Sends.Clear();

        zone.SetIntent(2, Direction.East);
        Tick(zone);

        Assert.False(zone.IsVisibleTo(1, 2));
        Assert.Equal(new IServerMessage[] { new EntityDespawned(100) }, _sessions.SentTo(1));
        Assert.Equal(
            new IServerMessage[] { new EntityDespawned(1), new EntityMoved(100, 32, 5, Step) },
            _sessions.SentTo(2));
    }

    [Fact]
    public void ApproachingThenWalkingAway_SpawnsThenDespawns()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana");
        zone.Arrive(2, 100, "Brann", 40, 5, inCombat: false);
        _sessions.Sends.Clear();

        zone.SetIntent(2, Direction.West);
        for (var i = 0; i < 9; i++)
        {
            Tick(zone); // (40,5) -> (31,5)
        }

        zone.SetIntent(2, Direction.East);
        Tick(zone); // (31,5) -> (32,5)
        Tick(zone); // (32,5) -> (33,5)

        Assert.Equal(
            new IServerMessage[] { new EntitySpawned(100, "Brann", 31, 5), TestAppearance.Empty(100), new EntityDespawned(100) },
            _sessions.SentTo(1));
        Assert.Equal(
            new IServerMessage[] { new EntitySpawned(1, "Ana", 5, 5), TestAppearance.Empty(1), new EntityDespawned(1) },
            _sessions.SentTo(2).Where(m => m is not EntityMoved).ToArray());
    }

    [Fact]
    public void Leave_SendsDespawnOnlyToSessionsThatSawIt()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana");
        zone.Arrive(2, 100, "Brann", 100, 100, inCombat: false);
        zone.Arrive(3, 101, "Cael", 20, 5, inCombat: false);
        _sessions.Sends.Clear();

        zone.Leave(1);

        Assert.Equal(new IServerMessage[] { new EntityDespawned(1) }, _sessions.SentTo(3));
        Assert.Empty(_sessions.SentTo(2));
        Assert.False(zone.IsInSectors(1));
        Assert.Equal(2, zone.SectorEntityCount);
    }

    [Fact]
    public void ZoneBorder_FirstAndLastTilesAreInCornerSectors()
    {
        var zone = CreateZone();
        zone.Arrive(1, 100, "Ana", 0, 0, inCombat: false);
        zone.Arrive(2, 101, "Brann", 159, 159, inCombat: false);
        zone.Arrive(3, 102, "Cael", 31, 31, inCombat: false);
        zone.Arrive(4, 103, "Dora", 128, 128, inCombat: false);
        zone.Arrive(5, 104, "Eli", 32, 0, inCombat: false);

        Assert.True(zone.IsVisibleTo(1, 3));
        Assert.False(zone.IsVisibleTo(1, 5));
        Assert.False(zone.IsVisibleTo(1, 2));
        Assert.True(zone.IsVisibleTo(2, 4));
        Assert.False(zone.IsVisibleTo(2, 3));
        Assert.DoesNotContain(new EntitySpawned(101, "Brann", 159, 159), _sessions.SentTo(1));
        Assert.Contains(new EntitySpawned(102, "Cael", 31, 31), _sessions.SentTo(1));
    }

    [Fact]
    public void ZoneNotMultipleOfSector_HasPartialLastSector()
    {
        // 40×20 com setores de 16: 3 setores na horizontal (o último com 8 colunas) e 2 na vertical.
        var zone = CreateZone(width: 40, height: 20);
        zone.Arrive(1, 100, "Ana", 39, 19, inCombat: false);
        zone.Arrive(2, 101, "Brann", 16, 0, inCombat: false);
        zone.Arrive(3, 102, "Cael", 15, 19, inCombat: false);

        Assert.True(zone.IsVisibleTo(1, 2));
        Assert.False(zone.IsVisibleTo(1, 3));
        Assert.True(zone.IsVisibleTo(2, 3));

        // Andar até a borda leste, no setor parcial, não sai da zona nem quebra.
        zone.SetIntent(1, Direction.East);
        Tick(zone);
        Assert.True(zone.TryGetEntity(1, out var info));
        Assert.Equal((39, 19), (info.X, info.Y));
    }

    [Fact]
    public void SmallerSectorSize_ShrinksRange()
    {
        var sixteen = CreateZone("dezesseis");
        sixteen.Arrive(1, 100, "Ana", 0, 0, inCombat: false);
        sixteen.Arrive(2, 101, "Brann", 20, 0, inCombat: false);

        var eight = CreateZone("oito", options: new ZoneOptions { SectorSize = 8 });
        eight.Arrive(3, 102, "Cael", 0, 0, inCombat: false);
        eight.Arrive(4, 103, "Dora", 20, 0, inCombat: false);

        Assert.Equal(8, eight.SectorSize);
        Assert.True(sixteen.IsVisibleTo(1, 2));
        Assert.False(eight.IsVisibleTo(3, 4));
        Assert.DoesNotContain(new EntitySpawned(103, "Dora", 20, 0), _sessions.SentTo(3));
    }

    [Fact]
    public void ZoneChange_CleansOriginSectorsAndRegistersInDestination()
    {
        var toB = new ZoneExit(6, 5, 1, 1, "b", 100, 100);
        var a = CreateZone("a", exits: [toB]);
        var b = CreateZone("b");
        var world = new GameWorld([a, b], "a", new StringWriter());

        var ana = world.Join(1, "Ana");
        world.Join(2, "Brann");
        a.Arrive(3, 100, "Cael", 100, 100, inCombat: false);
        b.Arrive(4, 101, "Dora", 101, 101, inCombat: false);
        b.Arrive(5, 102, "Eli", 5, 5, inCombat: false);
        _sessions.Sends.Clear();

        world.SetIntent(1, Direction.East);
        Tick(world); // (5,5) -> (6,5), dentro da saída
        Tick(world); // fim do passo dentro da saída: troca

        Assert.True(b.HasSession(1));
        Assert.False(a.IsInSectors(ana));
        Assert.Equal(2, a.SectorEntityCount);
        Assert.True(b.IsInSectors(ana));
        Assert.Equal(3, b.SectorEntityCount);

        Assert.Equal(
            new IServerMessage[] { new EntityMoved(ana, 6, 5, Step), new EntityDespawned(ana) },
            _sessions.SentTo(2));
        Assert.Empty(_sessions.SentTo(3));
        Assert.Equal(
            new IServerMessage[] { new EntitySpawned(ana, "Ana", 100, 100), TestAppearance.Empty(ana) }, _sessions.SentTo(4));
        Assert.Empty(_sessions.SentTo(5));
        Assert.Equal(
            new IServerMessage[]
            {
                new EntityMoved(ana, 6, 5, Step),
                new ZoneChange("b", 100, 100),
                new EntitySpawned(101, "Dora", 101, 101),
                TestAppearance.Empty(101),
                new EntitySpawned(ana, "Ana", 100, 100),
                TestAppearance.Empty(ana),
            },
            _sessions.SentTo(1));
    }
}
