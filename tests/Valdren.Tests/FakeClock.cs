using Valdren.Server;

namespace Valdren.Tests;

/// <summary>
/// Relógio falso: o tempo só anda quando o teste manda.
/// </summary>
public sealed class FakeClock : IClock
{
    /// <inheritdoc />
    public TimeSpan Elapsed { get; private set; }

    /// <summary>Avança o relógio pela duração informada.</summary>
    public void Advance(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration), "O relógio não volta para trás.");
        }

        Elapsed += duration;
    }
}
