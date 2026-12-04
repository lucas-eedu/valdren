using Valdren.Shared.Combat;
using Valdren.Shared.World;

namespace Valdren.Shared.Dialogs;

/// <summary>
/// Alcance da conversa com NPC e escolha do NPC mais próximo, para a tecla F
/// sem alvo e para a dica "F — Falar" no cliente.
/// </summary>
public static class NpcInteraction
{
    /// <summary>
    /// Alcance da conversa com NPC, em tiles (Chebyshev). PROVISÓRIO: 3, o
    /// mesmo que o servidor aceita (o servidor usa esta constante como padrão).
    /// </summary>
    public const int RangeTiles = 3;

    /// <summary>
    /// Id do candidato mais próximo dentro do alcance, ou <c>null</c> sem
    /// candidato. Descarta quem está a mais de <paramref name="rangeTiles"/>
    /// (Chebyshev); ordena por Chebyshev, desempata pela distância euclidiana
    /// ao quadrado e depois pelo menor id (a mesma ordem do Tab).
    /// </summary>
    /// <param name="selfX">Coluna do tile do próprio jogador.</param>
    /// <param name="selfY">Linha do tile do próprio jogador.</param>
    /// <param name="candidates">Candidatos, já filtrados pelo chamador (por exemplo, só NPCs).</param>
    /// <param name="rangeTiles">Alcance máximo, em tiles (Chebyshev).</param>
    public static int? Nearest(int selfX, int selfY, IEnumerable<TargetCandidate> candidates, int rangeTiles)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        int? best = null;
        var bestChebyshev = int.MaxValue;
        var bestSquared = long.MaxValue;
        foreach (var c in candidates)
        {
            var chebyshev = TileDistance.Chebyshev(selfX, selfY, c.X, c.Y);
            if (chebyshev > rangeTiles)
            {
                continue;
            }

            var squared = SquaredDistance(selfX, selfY, c.X, c.Y);
            var better = best is not { } current
                || chebyshev < bestChebyshev
                || (chebyshev == bestChebyshev && squared < bestSquared)
                || (chebyshev == bestChebyshev && squared == bestSquared && c.EntityId < current);
            if (better)
            {
                best = c.EntityId;
                bestChebyshev = chebyshev;
                bestSquared = squared;
            }
        }

        return best;
    }

    /// <summary>
    /// Se o tile (<paramref name="x"/>, <paramref name="y"/>) está a até
    /// <paramref name="rangeTiles"/> tiles (Chebyshev) do jogador.
    /// </summary>
    public static bool InRange(int selfX, int selfY, int x, int y, int rangeTiles) =>
        TileDistance.Chebyshev(selfX, selfY, x, y) <= rangeTiles;

    private static long SquaredDistance(int x1, int y1, int x2, int y2)
    {
        var dx = (long)x1 - x2;
        var dy = (long)y1 - y2;
        return (dx * dx) + (dy * dy);
    }
}
