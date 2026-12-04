using Valdren.Server.World;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// A zona do servidor montada a partir de <c>data/zones/vila-de-tharn.tmj</c>,
/// como o <c>WorldLoader</c> faz: entrada no ponto <c>entrada</c>, colisão da
/// camada <c>colisao</c> somada à dos tiles com <c>colide</c> e id textual no
/// <see cref="ServerWelcome"/>.
/// </summary>
public class ServerZoneLoadingTests
{
    private const string Vila = "vila-de-tharn";

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();

    private static ZoneMap LoadVila() => VilaDeTharnZoneTests.LoadCombined(Vila);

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
    public void Walking_West_StopsBeforeABlockedTileInsideThePalisade()
    {
        var map = LoadVila();
        var entry = map.Points.First(p => p.Type == ZonePointType.Entry);
        var zone = CreateVila();
        zone.Join(10, "Ana");

        var stop = WalkUntilStopped(zone, 10, Direction.West);

        Assert.Equal(entry.Y, stop.Y);
        Assert.True(stop.X < entry.X, "A Ana não andou para o oeste.");
        Assert.True(map.Grid.IsBlocked(stop.X - 1, stop.Y), $"O tile ({stop.X - 1}, {stop.Y}) a oeste da parada está livre.");

        // A paliçada fecha a vila: a parada fica do lado de dentro da estaca
        // oeste, o primeiro tile pintado na camada 'colisao' a partir da entrada
        // indo para o oeste (o rio pode estar pintado mais a oeste na fileira).
        var painted = TmjZoneReader.ReadFile(Path.Combine(AppContext.BaseDirectory, "data", "zones", Vila + ".tmj")).Grid;
        var fence = Enumerable.Range(0, entry.X).Reverse().First(x => painted.IsBlocked(x, entry.Y));
        Assert.True(stop.X > fence, $"A Ana parou em ({stop.X}, {stop.Y}), fora da paliçada (estaca em {fence}).");
    }

    [Fact]
    public void Walking_OutOfGateAndWest_StopsBeforeABlockedTile()
    {
        // Fora da paliçada, logo ao sul da saída norte: andando para o oeste, a
        // Ana para antes de um tile bloqueado (o rio, na Vila do gerador v2).
        var map = LoadVila();
        var exit = Assert.Single(map.Exits);
        var zone = CreateVila();
        var startY = exit.Y + exit.Height;
        zone.JoinAt(10, "Ana", exit.X, startY);

        var west = WalkUntilStopped(zone, 10, Direction.West);

        Assert.Equal(startY, west.Y);
        Assert.True(west.X < exit.X, "A Ana não andou para o oeste.");
        Assert.True(west.X == 0 || map.Grid.IsBlocked(west.X - 1, west.Y), $"O tile ({west.X - 1}, {west.Y}) a oeste da parada está livre.");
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
