using Valdren.Server;

namespace Valdren.Tests;

public class FixedTickLoopTests
{
    [Fact]
    public void DefaultRate_IsTwentyTicksPerSecond()
    {
        var loop = new FixedTickLoop(new FakeClock(), () => { });

        Assert.Equal(20, loop.TicksPerSecond);
        Assert.Equal(TimeSpan.FromMilliseconds(50), loop.TickInterval);
    }

    [Fact]
    public void RunIteration_WithoutElapsedTime_RunsNoStep()
    {
        var steps = 0;
        var loop = new FixedTickLoop(new FakeClock(), () => steps++);

        Assert.Equal(0, loop.RunIteration());
        Assert.Equal(0, steps);
    }

    [Fact]
    public void RunIteration_RunsOneStepPerAccumulatedInterval()
    {
        var clock = new FakeClock();
        var steps = 0;
        var loop = new FixedTickLoop(clock, () => steps++);

        clock.Advance(TimeSpan.FromMilliseconds(150));

        Assert.Equal(3, loop.RunIteration());
        Assert.Equal(3, steps);
        Assert.Equal(3, loop.TotalSteps);
    }

    [Fact]
    public void RunIteration_KeepsFractionOfIntervalForNextIteration()
    {
        var clock = new FakeClock();
        var loop = new FixedTickLoop(clock, () => { });

        clock.Advance(TimeSpan.FromMilliseconds(30));
        Assert.Equal(0, loop.RunIteration());

        clock.Advance(TimeSpan.FromMilliseconds(30));
        Assert.Equal(1, loop.RunIteration());

        clock.Advance(TimeSpan.FromMilliseconds(40));
        Assert.Equal(1, loop.RunIteration());
        Assert.Equal(2, loop.TotalSteps);
    }

    [Fact]
    public void RunIteration_LimitsStepsAndDropsExcessDelay()
    {
        var clock = new FakeClock();
        var loop = new FixedTickLoop(clock, () => { }, maxStepsPerIteration: 5);

        // Um segundo de atraso equivale a 20 ciclos; só 5 rodam.
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(5, loop.RunIteration());
        Assert.Equal(15, loop.DroppedSteps);

        // O atraso descartado não volta na iteração seguinte.
        Assert.Equal(0, loop.RunIteration());
        Assert.Equal(5, loop.TotalSteps);
    }

    [Theory]
    [InlineData(10, 10)]
    [InlineData(20, 20)]
    [InlineData(30, 30)]
    public void RunIteration_RespectsConfiguredRate(int ticksPerSecond, int expectedSteps)
    {
        var clock = new FakeClock();
        var loop = new FixedTickLoop(clock, () => { }, ticksPerSecond, maxStepsPerIteration: 1000);

        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(expectedSteps, loop.RunIteration());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_RejectsInvalidRate(int ticksPerSecond)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new FixedTickLoop(new FakeClock(), () => { }, ticksPerSecond));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_RejectsInvalidStepLimit(int maxStepsPerIteration)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new FixedTickLoop(new FakeClock(), () => { }, maxStepsPerIteration: maxStepsPerIteration));
    }

    [Fact]
    public void Constructor_RejectsNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new FixedTickLoop(null!, () => { }));
        Assert.Throws<ArgumentNullException>(() => new FixedTickLoop(new FakeClock(), null!));
    }

    [Fact]
    public async Task RunAsync_StopsCleanlyWhenCancelledDuringWait()
    {
        var clock = new FakeClock();
        using var cancellation = new CancellationTokenSource();
        var waits = 0;

        // Espera falsa: avança o relógio um ciclo e, na terceira espera,
        // cancela e lança como faria o Task.Delay real.
        Task FakeDelay(TimeSpan wait, CancellationToken token)
        {
            waits++;
            clock.Advance(wait);
            if (waits == 3)
            {
                cancellation.Cancel();
                token.ThrowIfCancellationRequested();
            }

            return Task.CompletedTask;
        }

        var loop = new FixedTickLoop(clock, () => { }, delay: FakeDelay);

        await loop.RunAsync(cancellation.Token);

        Assert.Equal(3, waits);
        Assert.Equal(2, loop.TotalSteps);
    }

    [Fact]
    public async Task RunAsync_ReturnsImmediatelyWhenAlreadyCancelled()
    {
        var steps = 0;
        var loop = new FixedTickLoop(new FakeClock(), () => steps++);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await loop.RunAsync(cancellation.Token);

        Assert.Equal(0, steps);
    }
}
