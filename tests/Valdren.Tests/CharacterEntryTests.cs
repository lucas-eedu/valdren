using Valdren.Server.World;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Entrada no mundo na posição salva (<see cref="GameWorld.JoinAt"/>), com o
/// retorno para a entrada da zona inicial quando a posição não serve.
/// </summary>
/// <remarks>
/// Zona inicial <c>inicio</c> (10×5, entrada em (2, 2)); zona <c>outra</c>
/// (10×5, entrada em (5, 2)) com o tile (4, 4) bloqueado.
/// </remarks>
public class CharacterEntryTests
{
    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly EntityIdAllocator _ids = new();
    private readonly Zone _start;
    private readonly Zone _other;
    private readonly GameWorld _world;

    public CharacterEntryTests()
    {
        _start = new Zone(
            "inicio",
            ZoneGrid.FromRows(Enumerable.Repeat(new string('.', 10), 5).ToArray()),
            2,
            2,
            _clock,
            _sessions,
            ids: _ids);
        _other = new Zone(
            "outra",
            ZoneGrid.FromRows(["..........", "..........", "..........", "..........", "....#....."]),
            5,
            2,
            _clock,
            _sessions,
            ids: _ids);
        _world = new GameWorld([_start, _other], "inicio", TextWriter.Null);
    }

    [Fact]
    public void SavedZoneAndFreeTile_EntersThere()
    {
        var zone = _world.JoinAt(1, "Ana", "outra", 7, 3);

        Assert.Same(_other, zone);
        Assert.True(_other.TryGetEntity(1, out var entity));
        Assert.Equal((7, 3), (entity.X, entity.Y));
        Assert.Equal(
            new IServerMessage[] { new ServerWelcome(1, "outra"), new EntitySpawned(1, "Ana", 7, 3), TestAppearance.Empty(1) },
            _sessions.SentTo(1));
    }

    [Theory]
    [InlineData("outra", 4, 4)] // bloqueado
    [InlineData("outra", 10, 2)] // fora da grade
    [InlineData("outra", -1, 0)] // fora da grade
    [InlineData("nao-existe", 2, 2)] // zona não carregada
    [InlineData(null, 2, 2)] // sem zona
    public void InvalidSavedPosition_EntersStartZoneAtEntry(string? zoneId, int x, int y)
    {
        var zone = _world.JoinAt(1, "Ana", zoneId, x, y);

        Assert.Same(_start, zone);
        Assert.False(_other.HasSession(1));
        Assert.True(_start.TryGetEntity(1, out var entity));
        Assert.Equal((2, 2), (entity.X, entity.Y));
        Assert.Equal(new ServerWelcome(1, "inicio"), _sessions.SentTo(1)[0]);
    }

    [Fact]
    public void SessionAlreadyInWorld_NothingChanges()
    {
        _world.JoinAt(1, "Ana", "outra", 7, 3);
        _sessions.Sends.Clear();

        var zone = _world.JoinAt(1, "Ana", "inicio", 1, 1);

        Assert.Same(_other, zone);
        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void Zone_ExposesEntryCoordinates()
    {
        Assert.True(_other.TryGetEntry(out var x, out var y));
        Assert.Equal((5, 2), (x, y));
    }

    [Fact]
    public void ZoneJoinAt_BlockedOrOutsideTile_Throws()
    {
        Assert.Throws<ArgumentException>(() => _other.JoinAt(1, "Ana", 4, 4));
        Assert.Throws<ArgumentException>(() => _other.JoinAt(1, "Ana", 99, 0));
        Assert.False(_other.HasSession(1));
    }

    [Fact]
    public void RealStartZone_HasEntryInsideFreeTile()
    {
        var zonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");
        Assert.True(WorldLoader.TryLoadDirectory(
            zonesDir, "vila-de-tharn", _clock, _sessions, TestGameData.Real, null, TextWriter.Null, out var world, out var error), error);

        Assert.True(world.StartZone.TryGetEntry(out var x, out var y));
        Assert.True(world.StartZone.IsFreeTile(x, y));
    }
}
