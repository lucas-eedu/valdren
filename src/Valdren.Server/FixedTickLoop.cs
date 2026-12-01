namespace Valdren.Server;

/// <summary>
/// Ciclo fixo do servidor: executa a simulação em passos de duração constante,
/// independentemente de quanto tempo cada iteração do laço levou.
/// </summary>
public sealed class FixedTickLoop
{
    /// <summary>Taxa padrão, em ciclos por segundo.</summary>
    public const int DefaultTicksPerSecond = 20;

    /// <summary>Limite padrão de passos executados numa única iteração.</summary>
    public const int DefaultMaxStepsPerIteration = 5;

    private readonly IClock _clock;
    private readonly Action _step;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private TimeSpan _lastElapsed;
    private TimeSpan _accumulator;

    /// <summary>
    /// Cria o ciclo fixo.
    /// </summary>
    /// <param name="clock">Relógio usado para medir o tempo decorrido.</param>
    /// <param name="step">Ação executada a cada passo da simulação.</param>
    /// <param name="ticksPerSecond">Ciclos por segundo; precisa ser maior que zero.</param>
    /// <param name="maxStepsPerIteration">
    /// Máximo de passos por iteração; precisa ser maior que zero. O atraso que
    /// passar desse limite é descartado, para o servidor não entrar em espiral.
    /// </param>
    /// <param name="delay">
    /// Espera entre iterações. Se omitida, usa <see cref="Task.Delay(TimeSpan, CancellationToken)"/>.
    /// </param>
    public FixedTickLoop(
        IClock clock,
        Action step,
        int ticksPerSecond = DefaultTicksPerSecond,
        int maxStepsPerIteration = DefaultMaxStepsPerIteration,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(step);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ticksPerSecond);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxStepsPerIteration);

        _clock = clock;
        _step = step;
        _delay = delay ?? Task.Delay;
        TicksPerSecond = ticksPerSecond;
        MaxStepsPerIteration = maxStepsPerIteration;
        TickInterval = TimeSpan.FromTicks(TimeSpan.TicksPerSecond / ticksPerSecond);
        _lastElapsed = clock.Elapsed;
    }

    /// <summary>Ciclos por segundo configurados.</summary>
    public int TicksPerSecond { get; }

    /// <summary>Máximo de passos executados numa iteração.</summary>
    public int MaxStepsPerIteration { get; }

    /// <summary>Duração de um ciclo.</summary>
    public TimeSpan TickInterval { get; }

    /// <summary>Total de passos executados desde a criação.</summary>
    public long TotalSteps { get; private set; }

    /// <summary>Total de passos descartados por excesso de atraso.</summary>
    public long DroppedSteps { get; private set; }

    /// <summary>
    /// Lê o tempo decorrido desde a última chamada, soma no acumulador e executa
    /// um passo por ciclo acumulado, até o limite por iteração.
    /// </summary>
    /// <returns>Quantos passos foram executados nesta iteração.</returns>
    public int RunIteration()
    {
        var now = _clock.Elapsed;
        _accumulator += now - _lastElapsed;
        _lastElapsed = now;

        var steps = 0;
        while (_accumulator >= TickInterval && steps < MaxStepsPerIteration)
        {
            _step();
            _accumulator -= TickInterval;
            steps++;
            TotalSteps++;
        }

        // Limite atingido: descarta os ciclos inteiros que sobraram e mantém só
        // a fração do ciclo atual, para não acumular atraso sem fim.
        if (_accumulator >= TickInterval)
        {
            DroppedSteps += _accumulator.Ticks / TickInterval.Ticks;
            _accumulator = TimeSpan.FromTicks(_accumulator.Ticks % TickInterval.Ticks);
        }

        return steps;
    }

    /// <summary>
    /// Roda o ciclo até o cancelamento: executa uma iteração e espera até o
    /// próximo ciclo. Retorna sem exceção quando o token é cancelado.
    /// </summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            RunIteration();

            var wait = TickInterval - _accumulator;
            try
            {
                await _delay(wait, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
        }
    }
}
