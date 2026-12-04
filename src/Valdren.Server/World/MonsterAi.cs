using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.World;

namespace Valdren.Server.World;

/// <summary>
/// Decisões puras da IA dos monstros: o passo de vagar, o passo de fuga, a
/// pausa entre passos e a reação a um golpe. Sem relógio, rede nem estado: a
/// <see cref="Zone"/> guarda o estado e aplica as decisões no ciclo (ver
/// <c>docs/tecnico/monstros.md</c>).
/// </summary>
public static class MonsterAi
{
    /// <summary>Sorteia a pausa até o próximo passo de vagar, em [mínima, máxima] ms.</summary>
    public static TimeSpan WanderPause(MonsterAiOptions options, ICombatRandom random)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(random);

        var ms = random.Next(options.WanderPauseMinMs, options.WanderPauseMaxMs + 1);
        return TimeSpan.FromMilliseconds(Math.Clamp(ms, options.WanderPauseMinMs, options.WanderPauseMaxMs));
    }

    /// <summary>
    /// Estado de quem é provocado (golpeado, ou do mesmo ponto de quem foi)
    /// enquanto vaga: o passivo foge, o defensivo e o agressivo perseguem.
    /// </summary>
    public static MonsterState ReactionOf(MonsterBehavior behavior) =>
        behavior == MonsterBehavior.Passive ? MonsterState.Flee : MonsterState.Chase;

    /// <summary>
    /// Passo de vagar: um vizinho válido sorteado que mantém o monstro a no
    /// máximo <paramref name="wanderRadius"/> (Chebyshev) do ponto. Se o
    /// monstro já está fora desse raio, o passo vai em direção ao ponto
    /// (<see cref="StepToward"/>).
    /// </summary>
    /// <param name="isPassable">Se um tile serve ao monstro (livre e fora de saída).</param>
    /// <param name="x">Coluna do monstro.</param>
    /// <param name="y">Fileira do monstro.</param>
    /// <param name="homeX">Coluna do ponto.</param>
    /// <param name="homeY">Fileira do ponto.</param>
    /// <param name="wanderRadius">Raio de vagar.</param>
    /// <param name="random">Sorteio.</param>
    /// <returns>O deslocamento do passo; <c>null</c> se nenhum passo vale.</returns>
    public static (int Dx, int Dy)? ChooseWanderStep(
        Func<int, int, bool> isPassable, int x, int y, int homeX, int homeY, int wanderRadius, ICombatRandom random)
    {
        ArgumentNullException.ThrowIfNull(isPassable);
        ArgumentNullException.ThrowIfNull(random);

        if (TileDistance.Chebyshev(x, y, homeX, homeY) > wanderRadius)
        {
            return StepToward(isPassable, x, y, homeX, homeY);
        }

        var options = new List<(int Dx, int Dy)>();
        foreach (var (dx, dy) in TilePathfinder.Directions)
        {
            if (TilePathfinder.CanStep(isPassable, x, y, dx, dy)
                && TileDistance.Chebyshev(x + dx, y + dy, homeX, homeY) <= wanderRadius)
            {
                options.Add((dx, dy));
            }
        }

        if (options.Count == 0)
        {
            return null;
        }

        return options[Math.Clamp(random.Next(0, options.Count), 0, options.Count - 1)];
    }

    /// <summary>
    /// Passo válido que mais aproxima do tile: menor distância de Chebyshev,
    /// depois menor distância euclidiana ao quadrado, depois a ordem fixa das
    /// direções. Só vale se aproxima (Chebyshev ou euclidiana menor que a atual).
    /// </summary>
    /// <returns>O deslocamento; <c>null</c> se nenhum passo aproxima.</returns>
    public static (int Dx, int Dy)? StepToward(Func<int, int, bool> isPassable, int x, int y, int toX, int toY)
    {
        ArgumentNullException.ThrowIfNull(isPassable);

        (int Dx, int Dy)? best = null;
        var bestKey = (TileDistance.Chebyshev(x, y, toX, toY), SquaredDistance(x, y, toX, toY));
        foreach (var (dx, dy) in TilePathfinder.Directions)
        {
            if (!TilePathfinder.CanStep(isPassable, x, y, dx, dy))
            {
                continue;
            }

            var key = (TileDistance.Chebyshev(x + dx, y + dy, toX, toY), SquaredDistance(x + dx, y + dy, toX, toY));
            if (key.CompareTo(bestKey) < 0)
            {
                best = (dx, dy);
                bestKey = key;
            }
        }

        return best;
    }

    /// <summary>
    /// Passo de fuga: o vizinho válido, a no máximo <paramref name="maxRadius"/>
    /// (Chebyshev) do ponto, que mais aumenta a distância de Chebyshev do
    /// atacante; desempate pela maior distância euclidiana ao quadrado e
    /// depois pela ordem fixa das direções. Se nenhum vizinho aumenta a
    /// distância de Chebyshev, o monstro fica parado.
    /// </summary>
    /// <param name="isPassable">Se um tile serve ao monstro (livre e fora de saída).</param>
    /// <param name="x">Coluna do monstro.</param>
    /// <param name="y">Fileira do monstro.</param>
    /// <param name="threatX">Coluna do atacante.</param>
    /// <param name="threatY">Fileira do atacante.</param>
    /// <param name="homeX">Coluna do ponto.</param>
    /// <param name="homeY">Fileira do ponto.</param>
    /// <param name="maxRadius">Distância máxima do ponto (o raio de perseguição do monstro).</param>
    /// <returns>O deslocamento; <c>null</c> para ficar parado.</returns>
    public static (int Dx, int Dy)? ChooseFleeStep(
        Func<int, int, bool> isPassable, int x, int y, int threatX, int threatY, int homeX, int homeY, int maxRadius)
    {
        ArgumentNullException.ThrowIfNull(isPassable);

        var current = TileDistance.Chebyshev(x, y, threatX, threatY);
        (int Dx, int Dy)? best = null;
        var bestKey = (Chebyshev: current, Squared: long.MinValue);
        foreach (var (dx, dy) in TilePathfinder.Directions)
        {
            var nx = x + dx;
            var ny = y + dy;
            if (!TilePathfinder.CanStep(isPassable, x, y, dx, dy)
                || TileDistance.Chebyshev(nx, ny, homeX, homeY) > maxRadius)
            {
                continue;
            }

            var chebyshev = TileDistance.Chebyshev(nx, ny, threatX, threatY);
            if (chebyshev <= current)
            {
                continue;
            }

            var key = (Chebyshev: chebyshev, Squared: SquaredDistance(nx, ny, threatX, threatY));
            if (key.CompareTo(bestKey) > 0)
            {
                best = (dx, dy);
                bestKey = key;
            }
        }

        return best;
    }

    private static long SquaredDistance(int x1, int y1, int x2, int y2)
    {
        var dx = (long)x1 - x2;
        var dy = (long)y1 - y2;
        return (dx * dx) + (dy * dy);
    }
}
