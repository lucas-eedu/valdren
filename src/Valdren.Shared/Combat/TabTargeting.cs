using Valdren.Shared.World;

namespace Valdren.Shared.Combat;

/// <summary>Uma entidade que pode ser escolhida pelo Tab, no tile em que está.</summary>
/// <param name="EntityId">Id da entidade.</param>
/// <param name="X">Coluna do tile.</param>
/// <param name="Y">Linha do tile.</param>
public readonly record struct TargetCandidate(int EntityId, int X, int Y);

/// <summary>
/// Escolha de alvo pela tecla Tab: percorre os candidatos do mais próximo ao
/// mais distante, em ciclo. A lista é refeita a cada Tab, com as posições do
/// momento: se as entidades se mexem, a ordem acompanha.
/// </summary>
public static class TabTargeting
{
    /// <summary>
    /// Id do próximo alvo do Tab, ou <c>null</c> sem candidato no alcance.
    /// Descarta quem está a mais de <paramref name="maxRangeTiles"/> (distância
    /// de Chebyshev); ordena por Chebyshev crescente, desempata pela distância
    /// euclidiana ao quadrado e depois pelo menor id. Se o alvo atual está na
    /// lista, devolve o seguinte a ele (depois do último, volta ao primeiro);
    /// senão, devolve o primeiro.
    /// </summary>
    /// <param name="selfX">Coluna do tile do próprio jogador.</param>
    /// <param name="selfY">Linha do tile do próprio jogador.</param>
    /// <param name="candidates">Candidatos, já filtrados pelo chamador (por exemplo, monstros vivos).</param>
    /// <param name="currentTargetId">Alvo atual, ou <c>null</c> sem alvo.</param>
    /// <param name="maxRangeTiles">Alcance máximo, em tiles (Chebyshev).</param>
    public static int? Next(
        int selfX,
        int selfY,
        IEnumerable<TargetCandidate> candidates,
        int? currentTargetId,
        int maxRangeTiles)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        var ordered = candidates
            .Select(c => (
                Candidate: c,
                Chebyshev: TileDistance.Chebyshev(selfX, selfY, c.X, c.Y),
                Squared: SquaredDistance(selfX, selfY, c.X, c.Y)))
            .Where(e => e.Chebyshev <= maxRangeTiles)
            .OrderBy(e => e.Chebyshev)
            .ThenBy(e => e.Squared)
            .ThenBy(e => e.Candidate.EntityId)
            .Select(e => e.Candidate.EntityId)
            .ToList();

        if (ordered.Count == 0)
        {
            return null;
        }

        if (currentTargetId is { } current)
        {
            var index = ordered.IndexOf(current);
            if (index >= 0)
            {
                return ordered[(index + 1) % ordered.Count];
            }
        }

        return ordered[0];
    }

    private static long SquaredDistance(int x1, int y1, int x2, int y2)
    {
        var dx = (long)x1 - x2;
        var dy = (long)y1 - y2;
        return (dx * dx) + (dy * dy);
    }
}
