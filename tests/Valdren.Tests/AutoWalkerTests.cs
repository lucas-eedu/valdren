using Valdren.Server.World;
using Valdren.Shared.Messages;
using Valdren.Shared.Navigation;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Máquina da caminhada automática (#228): direção de cada passo, recálculo
/// fora do caminho, chegada com <see cref="Direction.None"/>, travessia de
/// zona, saídas que não são alvo barradas, cancelamento e travamento.
/// </summary>
public class AutoWalkerTests
{
    private const string A = "a";
    private const string B = "b";

    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    private static WalkDestination To(string zone, params TileBounds[] areas) =>
        new("destino", new Dictionary<string, IReadOnlyList<TileBounds>>(StringComparer.Ordinal) { [zone] = areas });

    private static AutoWalker Walker(params (string Zone, ZoneExit[] Exits)[] zones)
    {
        var exits = new Dictionary<string, IReadOnlyList<ZoneExit>>(StringComparer.Ordinal);
        foreach (var (zone, list) in zones)
        {
            exits[zone] = list;
        }

        return new AutoWalker(exits);
    }

    [Fact]
    public void SendsEachStepAndArrivesWithNone()
    {
        var walker = Walker((A, []));

        var start = walker.Start(WalkDestination.ToTile(A, 4, 1), A, Open(6, 3), [], 1, 1, 0);

        Assert.Equal(AutoWalkStartResult.Started, start.Result);
        Assert.Equal(Direction.East, start.Send);
        Assert.True(walker.IsActive);

        Assert.Equal(AutoWalkUpdate.Nothing, walker.OnSelfTile(2, 1, 300, 300));
        Assert.Equal(AutoWalkUpdate.Nothing, walker.OnSelfTile(3, 1, 600, 300));

        var arrived = walker.OnSelfTile(4, 1, 900, 300);
        Assert.Equal(new AutoWalkUpdate(Direction.None, AutoWalkEvent.Arrived), arrived);
        Assert.Equal(AutoWalkState.Arrived, walker.State);
        Assert.False(walker.IsActive);
    }

    [Fact]
    public void TurnsWhenThePathTurns()
    {
        var grid = ZoneGrid.FromRows(
        [
            "....",
            "###.",
            "....",
        ]);
        var walker = Walker((A, []));

        var start = walker.Start(WalkDestination.ToTile(A, 0, 2), A, grid, [], 0, 0, 0);

        Assert.Equal(Direction.East, start.Send);
        Assert.Null(walker.OnSelfTile(1, 0, 300).Send);
        Assert.Null(walker.OnSelfTile(2, 0, 600).Send);
        Assert.Equal(Direction.South, walker.OnSelfTile(3, 0, 900).Send);

        // Sem cortar a quina do muro: desce até a fileira de baixo antes de virar.
        Assert.Null(walker.OnSelfTile(3, 1, 1200).Send);
        Assert.Equal(Direction.West, walker.OnSelfTile(3, 2, 1500).Send);
    }

    [Fact]
    public void OffThePath_RecalculatesFromTheCurrentTile()
    {
        var walker = Walker((A, []));
        walker.Start(WalkDestination.ToTile(A, 8, 1), A, Open(10, 3), [], 1, 1, 0);

        // Um passo a mais para o sul (latência): fora do caminho.
        var update = walker.OnSelfTile(1, 2, 300);

        Assert.Equal(AutoWalkEvent.None, update.Event);
        Assert.True(walker.IsActive);
        var next = walker.RemainingPath[0];
        Assert.InRange(next.X - 1, -1, 1);
        Assert.InRange(next.Y - 2, -1, 1);
        Assert.Equal((8, 1), walker.RemainingPath[^1]);
    }

    [Fact]
    public void StopsAtTheBorderOfAnArea()
    {
        var walker = Walker((A, []));
        walker.Start(To(A, TileBounds.Around(8, 1, 2)), A, Open(12, 3), [], 0, 1, 0);

        Assert.Equal((6, 1), walker.RemainingPath[^1]);
        var result = AutoWalkSimulation.Run(walker, Direction.East, Zones((A, Open(12, 3), [])), A, 0, 1);

        Assert.Equal(AutoWalkEvent.Arrived, result.Event);
        Assert.Equal((6, 1), (result.X, result.Y));
    }

    [Fact]
    public void CrossesAZone()
    {
        ZoneExit[] exitsA = [new(9, 2, 1, 1, B, 1, 2)];
        ZoneExit[] exitsB = [new(0, 2, 1, 1, A, 8, 2)];
        var zones = Zones((A, Open(10, 5), exitsA), (B, Open(10, 5), exitsB));
        var walker = Walker((A, exitsA), (B, exitsB));

        var start = walker.Start(WalkDestination.ToTile(B, 8, 2), A, Open(10, 5), exitsA, 1, 2, 0);

        Assert.Equal(AutoWalkStartResult.Started, start.Result);
        Assert.False(walker.IsFinalStage);
        Assert.Equal([new TileBounds(9, 2, 9, 2)], walker.StageAreas);

        var result = AutoWalkSimulation.Run(walker, start.Send!.Value, zones, A, 1, 2);

        Assert.Equal(AutoWalkEvent.Arrived, result.Event);
        Assert.Equal(B, result.Zone);
        Assert.Equal((8, 2), (result.X, result.Y));
        Assert.Equal(1, result.ZoneChanges);
    }

    [Fact]
    public void StopsInTheExitAndWaitsForTheZoneChange()
    {
        ZoneExit[] exitsA = [new(3, 1, 1, 1, B, 1, 1)];
        var walker = Walker((A, exitsA), (B, []));
        walker.Start(WalkDestination.ToTile(B, 2, 1), A, Open(5, 3), exitsA, 1, 1, 0);

        Assert.Null(walker.OnSelfTile(2, 1, 300).Send);
        Assert.Equal(new AutoWalkUpdate(Direction.None, AutoWalkEvent.None), walker.OnSelfTile(3, 1, 600));
        Assert.True(walker.IsActive);
        Assert.Equal(AutoWalkUpdate.Nothing, walker.OnSelfTile(3, 1, 700));

        var entered = walker.OnZoneEntered(B, Open(5, 3), [], 1, 1, 1000);

        Assert.Equal(Direction.East, entered.Send);
        Assert.True(walker.IsFinalStage);
    }

    [Fact]
    public void NeverStepsOnAnExitThatIsNotTheTarget()
    {
        // Saída para outra zona bem no meio do caminho reto.
        ZoneExit[] exits = [new(3, 1, 1, 1, B, 0, 0)];
        var walker = Walker((A, exits), (B, []));

        var start = walker.Start(To(A, new TileBounds(6, 1, 6, 1)), A, Open(7, 3), exits, 0, 1, 0);

        Assert.Equal(AutoWalkStartResult.Started, start.Result);
        Assert.DoesNotContain((3, 1), walker.RemainingPath);
        var result = AutoWalkSimulation.Run(walker, start.Send!.Value, Zones((A, Open(7, 3), exits), (B, Open(7, 3), [])), A, 0, 1);
        Assert.Equal(AutoWalkEvent.Arrived, result.Event);
        Assert.Equal(0, result.ZoneChanges);
    }

    [Fact]
    public void ClickOnAnExitTile_IsAllowed()
    {
        ZoneExit[] exits = [new(3, 1, 1, 1, B, 0, 0)];
        var walker = Walker((A, exits), (B, []));

        var start = walker.Start(WalkDestination.ToTile(A, 3, 1), A, Open(7, 3), exits, 0, 1, 0);

        Assert.Equal(AutoWalkStartResult.Started, start.Result);
        Assert.Equal((3, 1), walker.RemainingPath[^1]);
    }

    [Fact]
    public void ExitOnlyWay_WithoutBeingTheTarget_IsNoPath()
    {
        // A única passagem para a direita é uma saída para outra zona.
        var grid = ZoneGrid.FromRows(
        [
            "..#..",
            ".....",
            "..#..",
        ]);
        ZoneExit[] exits = [new(2, 1, 1, 1, B, 0, 0)];
        var walker = Walker((A, exits), (B, []));

        var start = walker.Start(To(A, new TileBounds(4, 1, 4, 1)), A, grid, exits, 0, 1, 0);

        Assert.Equal(AutoWalkStartResult.NoPath, start.Result);
        Assert.Equal(AutoWalkState.Idle, walker.State);
    }

    [Fact]
    public void UnknownZone_IsNoRoute()
    {
        var walker = Walker((A, []));

        var start = walker.Start(To("longe", new TileBounds(1, 1, 1, 1)), A, Open(5, 5), [], 0, 0, 0);

        Assert.Equal(AutoWalkStartResult.NoRoute, start.Result);
        Assert.Null(start.Send);
        Assert.False(walker.IsActive);
    }

    [Fact]
    public void AlreadyThere_ArrivesAtOnceWithTheNpc()
    {
        var walker = Walker((A, []));
        var destination = new WalkDestination(
            "Capitã",
            new Dictionary<string, IReadOnlyList<TileBounds>> { [A] = [TileBounds.Around(5, 5, 1), TileBounds.Around(1, 1, 1)] },
            "capita",
            new Dictionary<string, IReadOnlyList<(int X, int Y)>> { [A] = [(5, 5), (1, 1)] });

        var start = walker.Start(destination, A, Open(8, 8), [], 4, 4, 0);

        Assert.Equal(AutoWalkStartResult.AlreadyThere, start.Result);
        Assert.Null(start.Send);
        Assert.Equal(AutoWalkState.Arrived, walker.State);
        Assert.Equal("capita", walker.ArrivalNpcId);
        Assert.Equal((5, 5), walker.ArrivalNpcTile);
    }

    [Fact]
    public void ArrivalAtAnNpc_GivesTheNpcTile()
    {
        var walker = Walker((A, []));
        var destination = new WalkDestination(
            "Capitã",
            new Dictionary<string, IReadOnlyList<TileBounds>> { [A] = [TileBounds.Around(6, 1, 1)] },
            "capita",
            new Dictionary<string, IReadOnlyList<(int X, int Y)>> { [A] = [(6, 1)] });
        var start = walker.Start(destination, A, Open(8, 3), [], 0, 1, 0);

        var result = AutoWalkSimulation.Run(walker, start.Send!.Value, Zones((A, Open(8, 3), [])), A, 0, 1);

        Assert.Equal(AutoWalkEvent.Arrived, result.Event);
        Assert.Equal((5, 1), (result.X, result.Y));
        Assert.Equal("capita", walker.ArrivalNpcId);
        Assert.Equal((6, 1), walker.ArrivalNpcTile);
    }

    [Fact]
    public void Cancel_StopsAndSaysIfItWasActive()
    {
        var walker = Walker((A, []));
        walker.Start(WalkDestination.ToTile(A, 4, 1), A, Open(6, 3), [], 1, 1, 0);

        Assert.True(walker.Cancel());
        Assert.False(walker.IsActive);
        Assert.Null(walker.Destination);
        Assert.Equal(AutoWalkUpdate.Nothing, walker.OnSelfTile(2, 1, 300));
        Assert.False(walker.Cancel());
    }

    [Fact]
    public void Stop_HandsBackTheKeyDirection()
    {
        var walker = Walker((A, []));
        walker.Start(WalkDestination.ToTile(A, 4, 1), A, Open(6, 3), [], 1, 1, 0);

        // Tecla segurada (norte) durante a caminhada (leste): volta o norte.
        Assert.Equal(Direction.North, walker.Stop(Direction.North));
        Assert.False(walker.IsActive);
        Assert.Null(walker.Destination);

        // Parada já não manda nada.
        Assert.Null(walker.Stop(Direction.North));
    }

    [Fact]
    public void Stop_WithoutKeys_SendsNone()
    {
        var walker = Walker((A, []));
        walker.Start(WalkDestination.ToTile(A, 4, 1), A, Open(6, 3), [], 1, 1, 0);

        Assert.Equal(Direction.None, walker.Stop(Direction.None));
    }

    [Fact]
    public void Stop_SameDirectionAsTheWalk_SendsNothing()
    {
        var walker = Walker((A, []));
        walker.Start(WalkDestination.ToTile(A, 4, 1), A, Open(6, 3), [], 1, 1, 0);

        // A caminhada já mandou leste: o servidor está em dia.
        Assert.Null(walker.Stop(Direction.East));
    }

    [Fact]
    public void Stop_WhileWaitingInTheExit_HandsBackTheKeys()
    {
        ZoneExit[] exitsA = [new(3, 1, 1, 1, B, 1, 1)];
        var walker = Walker((A, exitsA), (B, []));
        walker.Start(WalkDestination.ToTile(B, 2, 1), A, Open(5, 3), exitsA, 1, 1, 0);
        walker.OnSelfTile(2, 1, 300);
        walker.OnSelfTile(3, 1, 600);

        // Na saída já mandou None: sem tecla, nada; com tecla, a dela.
        Assert.Null(walker.Stop(Direction.None));

        walker.Start(WalkDestination.ToTile(B, 2, 1), A, Open(5, 3), exitsA, 1, 1, 0);
        walker.OnSelfTile(2, 1, 300);
        walker.OnSelfTile(3, 1, 600);
        Assert.Equal(Direction.South, walker.Stop(Direction.South));
    }

    [Fact]
    public void Arrival_HandsBackTheKeyDirection()
    {
        var walker = Walker((A, []));
        walker.Start(WalkDestination.ToTile(A, 3, 1), A, Open(6, 3), [], 1, 1, 0);
        walker.OnSelfTile(2, 1, 300, 300, Direction.North);

        var arrived = walker.OnSelfTile(3, 1, 600, 300, Direction.North);

        Assert.Equal(new AutoWalkUpdate(Direction.North, AutoWalkEvent.Arrived), arrived);
    }

    [Fact]
    public void Arrival_KeyHeldInTheWalkDirection_SendsNothing()
    {
        var walker = Walker((A, []));
        walker.Start(WalkDestination.ToTile(A, 3, 1), A, Open(6, 3), [], 1, 1, 0);

        var arrived = walker.OnSelfTile(3, 1, 600, 300, Direction.East);

        Assert.Equal(new AutoWalkUpdate(null, AutoWalkEvent.Arrived), arrived);
    }

    [Fact]
    public void GivingUp_HandsBackTheKeyDirection()
    {
        var walker = Walker((A, []));
        walker.Start(WalkDestination.ToTile(A, 4, 1), A, Open(6, 3), [], 1, 1, 0);

        long now = 0;
        for (var i = 0; i < AutoWalker.MaxRecalculations; i++)
        {
            now += AutoWalker.MinStuckTimeoutMs + 1;
            walker.Tick(now, Direction.West);
        }

        now += AutoWalker.MinStuckTimeoutMs + 1;

        Assert.Equal(new AutoWalkUpdate(Direction.West, AutoWalkEvent.Stuck), walker.Tick(now, Direction.West));
    }

    [Fact]
    public void WithoutProgress_RecalculatesThenGivesUp()
    {
        var walker = Walker((A, []));
        walker.Start(WalkDestination.ToTile(A, 4, 1), A, Open(6, 3), [], 1, 1, 0);

        Assert.Equal(AutoWalkUpdate.Nothing, walker.Tick(AutoWalker.MinStuckTimeoutMs));

        long now = 0;
        for (var i = 0; i < AutoWalker.MaxRecalculations; i++)
        {
            now += AutoWalker.MinStuckTimeoutMs + 1;
            var retry = walker.Tick(now);
            Assert.Equal(new AutoWalkUpdate(Direction.East, AutoWalkEvent.None), retry);
            Assert.True(walker.IsActive);
        }

        now += AutoWalker.MinStuckTimeoutMs + 1;
        var stuck = walker.Tick(now);

        Assert.Equal(new AutoWalkUpdate(Direction.None, AutoWalkEvent.Stuck), stuck);
        Assert.Equal(AutoWalkState.Idle, walker.State);
    }

    [Fact]
    public void Progress_ResetsTheStuckCount()
    {
        var walker = Walker((A, []));
        walker.Start(WalkDestination.ToTile(A, 8, 1), A, Open(10, 3), [], 1, 1, 0);

        walker.Tick(1001);
        walker.Tick(2002);
        walker.Tick(3003);
        walker.OnSelfTile(2, 1, 3100, 300);
        walker.Tick(4200);

        Assert.True(walker.IsActive);
    }

    [Fact]
    public void StuckTimeout_FollowsTheLastStep()
    {
        var walker = Walker((A, []));
        walker.Start(WalkDestination.ToTile(A, 8, 1), A, Open(10, 3), [], 1, 1, 0);

        walker.OnSelfTile(2, 1, 100, 800);

        Assert.Equal(1600, walker.StuckTimeoutMs);
        Assert.Equal(AutoWalkUpdate.Nothing, walker.Tick(1500));
    }

    [Fact]
    public void ZoneEnteredWhileIdle_DoesNothing()
    {
        var walker = Walker((A, []));

        Assert.Equal(AutoWalkUpdate.Nothing, walker.OnZoneEntered(A, Open(3, 3), [], 1, 1, 0));
    }

    private static Dictionary<string, (ZoneGrid Grid, IReadOnlyList<ZoneExit> Exits)> Zones(
        params (string Zone, ZoneGrid Grid, ZoneExit[] Exits)[] zones)
    {
        var result = new Dictionary<string, (ZoneGrid Grid, IReadOnlyList<ZoneExit> Exits)>(StringComparer.Ordinal);
        foreach (var (zone, grid, exits) in zones)
        {
            result[zone] = (grid, exits);
        }

        return result;
    }
}

/// <summary>
/// Simulação simples do passo do servidor para os testes da caminhada: anda
/// um tile por vez na direção mandada (mesmas regras de bloqueio e quina) e,
/// no fim de cada passo dentro de uma saída para zona conhecida, troca de zona.
/// </summary>
internal static class AutoWalkSimulation
{
    /// <summary>Duração de um passo simulado, em ms.</summary>
    public const int StepMs = 300;

    public static (AutoWalkEvent Event, string Zone, int X, int Y, int ZoneChanges) Run(
        AutoWalker walker,
        Direction first,
        IReadOnlyDictionary<string, (ZoneGrid Grid, IReadOnlyList<ZoneExit> Exits)> zones,
        string zone,
        int x,
        int y,
        int maxSteps = 20000)
    {
        var direction = first;
        long now = 0;
        var changes = 0;
        for (var i = 0; i < maxSteps; i++)
        {
            var (grid, exits) = zones[zone];
            AutoWalkUpdate update;
            if (direction.TryGetOffset(out var dx, out var dy)
                && TilePathfinder.CanStep((tx, ty) => !grid.IsBlocked(tx, ty), x, y, dx, dy))
            {
                x += dx;
                y += dy;
                now += StepMs;
                update = walker.OnSelfTile(x, y, now, StepMs);
                if (Finished(update, ref direction) is { } done)
                {
                    return (done, zone, x, y, changes);
                }

                var exit = exits.FirstOrDefault(e => ZoneRouteFinder.Bounds(e).Contains(x, y) && zones.ContainsKey(e.DestinationZone));
                if (exit is null)
                {
                    continue;
                }

                zone = exit.DestinationZone;
                (x, y) = (exit.DestinationX, exit.DestinationY);
                changes++;
                direction = Direction.None;
                now += StepMs;
                var (newGrid, newExits) = zones[zone];
                update = walker.OnZoneEntered(zone, newGrid, newExits, x, y, now);
            }
            else
            {
                now += walker.StuckTimeoutMs + 1;
                update = walker.Tick(now);
            }

            if (Finished(update, ref direction) is { } end)
            {
                return (end, zone, x, y, changes);
            }

            if (!walker.IsActive)
            {
                return (AutoWalkEvent.None, zone, x, y, changes);
            }
        }

        return (AutoWalkEvent.None, zone, x, y, changes);
    }

    private static AutoWalkEvent? Finished(AutoWalkUpdate update, ref Direction direction)
    {
        if (update.Send is { } send)
        {
            direction = send;
        }

        return update.Event == AutoWalkEvent.None ? null : update.Event;
    }
}
