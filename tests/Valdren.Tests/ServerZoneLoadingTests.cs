using Valdren.Server.World;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// A zona do servidor montada a partir de <c>data/zones/vila-de-tharn.tmj</c>,
/// como o <c>Program.cs</c> faz: entrada no ponto <c>entrada</c>, colisão da
/// camada <c>colisao</c> e id textual no <see cref="ServerWelcome"/>.
/// </summary>
public class ServerZoneLoadingTests
{
    private const string Vila = "vila-de-tharn";

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();

    private static ZoneMap LoadVila() =>
        TmjZoneReader.ReadFile(Path.Combine(AppContext.BaseDirectory, "data", "zones", Vila + ".tmj"));

    private Zone CreateVila() => Zone.FromMap(Vila, LoadVila(), _clock, _sessions, gameData: TestGameData.Real);

    /// <summary>Anda na direção até parar (bloqueio), com um passo por vez.</summary>
    private (int X, int Y) WalkUntilStopped(Zone zone, long sessionId, Direction direction)
    {
        zone.SetIntent(sessionId, direction);
        Assert.True(zone.TryGetEntity(sessionId, out var info));
        var last = (info.X, info.Y);

        for (var i = 0; i < 400; i++)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(ZoneOptions.DefaultStepDurationMs));
            zone.Step();
            Assert.True(zone.TryGetEntity(sessionId, out info));
            if ((info.X, info.Y) == last)
            {
                zone.SetIntent(sessionId, Direction.None);
                return last;
            }

            last = (info.X, info.Y);
        }

        throw new InvalidOperationException("O boneco não parou.");
    }

    [Fact]
    public void Join_EntersAtEntryPointAndSendsTextualZoneId()
    {
        var map = LoadVila();
        var entry = map.Points.First(p => p.Type == ZonePointType.Entry);
        var zone = CreateVila();

        var id = zone.Join(10, "Ana");

        Assert.Equal(Vila, zone.ZoneId);
        Assert.True(zone.TryGetEntity(10, out var info));
        Assert.Equal((entry.X, entry.Y), (info.X, info.Y));
        Assert.Equal(new ServerWelcome(id, Vila), _sessions.SentTo(10)[0]);
    }

    [Fact]
    public void Walking_West_StopsBeforePalisade()
    {
        var zone = CreateVila();
        zone.Join(10, "Ana");

        var stop = WalkUntilStopped(zone, 10, Direction.West);

        Assert.Equal(41, stop.X);
        Assert.True(LoadVila().Grid.IsBlocked(40, stop.Y));
    }

    [Fact]
    public void Walking_OutOfGateAndWest_StopsBeforeRiver()
    {
        var zone = CreateVila();
        zone.Join(10, "Ana");

        var north = WalkUntilStopped(zone, 10, Direction.North);
        Assert.Equal(0, north.Y);

        var west = WalkUntilStopped(zone, 10, Direction.West);

        Assert.Equal(12, west.X);
        Assert.True(LoadVila().Grid.IsBlocked(11, west.Y));
    }

    [Fact]
    public void FromMap_WithoutEntryPoint_IsAcceptedButJoinThrows()
    {
        var map = LoadVila();
        var withoutEntry = map with { Points = map.Points.Where(p => p.Type != ZonePointType.Entry).ToList() };

        var zone = Zone.FromMap(Vila, withoutEntry, _clock, _sessions, gameData: TestGameData.Real);

        Assert.False(zone.HasEntry);
        var ex = Assert.Throws<InvalidOperationException>(() => zone.Join(10, "Ana"));
        Assert.Contains("entrada", ex.Message);
        // Só os NPCs da Vila (a Capitã, os quatro mestres, o quadro de avisos,
        // o Irmão Doran, Olna e o Velho Tobias).
        Assert.Equal(9, zone.Count);
        Assert.Equal(9, zone.NpcEntityIds.Count);
        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void FromMap_KeepsExitsInactive()
    {
        var zone = CreateVila();

        Assert.Single(zone.Exits);
        Assert.False(zone.IsExitActive(0));
    }

    [Fact]
    public void FromMap_Vila_HasNoGatherableNorLocalYet()
    {
        var zone = CreateVila();

        Assert.Empty(zone.GatherableIds);
        Assert.Empty(zone.Locals);
    }

    [Fact]
    public void FromMap_QuestPointsMap_HasTheGatherableAndTheLocals()
    {
        var map = TmjZoneReader.ReadFile(Path.Combine(AppContext.BaseDirectory, "Zones", "pontos-de-missao.tmj"));

        var zone = Zone.FromMap("pontos-de-missao", map, _clock, _sessions, gameData: TestGameData.Real);

        var gatherable = Assert.Single(zone.GatherableIds);
        Assert.True(zone.TryGetEntityById(gatherable, out var info));
        Assert.Equal(("Carta do Comprador", 4, 3, EntityKind.Gatherable), (info.Name, info.X, info.Y, info.Kind));
        Assert.Equal(
            [new QuestLocal("marco-de-teste", 4, 1, 1), new QuestLocal("poco-de-teste", 0, 4, 0)],
            zone.Locals);
    }

    [Fact]
    public void FromMap_GatherPointWithoutGameData_IsRejected()
    {
        var map = TmjZoneReader.ReadFile(Path.Combine(AppContext.BaseDirectory, "Zones", "pontos-de-missao.tmj"));

        var ex = Assert.Throws<ArgumentException>(() => Zone.FromMap("pontos-de-missao", map, _clock, _sessions));

        Assert.Contains("carta-do-comprador", ex.Message);
        Assert.Contains("(4, 3)", ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Vila")]
    [InlineData("../x")]
    public void FromMap_InvalidZoneId_IsRejected(string zoneId)
    {
        Assert.Throws<ArgumentException>(() => Zone.FromMap(zoneId, LoadVila(), _clock, _sessions));
    }
}
