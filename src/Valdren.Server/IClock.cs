using System.Diagnostics;

namespace Valdren.Server;

/// <summary>
/// Relógio monotônico injetável. Permite que os testes controlem o tempo
/// sem depender do relógio real.
/// </summary>
public interface IClock
{
    /// <summary>
    /// Tempo decorrido desde um ponto de origem fixo. Nunca volta para trás.
    /// </summary>
    TimeSpan Elapsed { get; }
}

/// <summary>
/// Relógio real, baseado em <see cref="Stopwatch"/>.
/// </summary>
public sealed class SystemClock : IClock
{
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

    /// <inheritdoc />
    public TimeSpan Elapsed => _stopwatch.Elapsed;
}
