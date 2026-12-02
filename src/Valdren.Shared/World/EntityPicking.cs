namespace Valdren.Shared.World;

/// <summary>Uma entidade que pode ser escolhida pelo clique, no centro em que está desenhada.</summary>
/// <param name="EntityId">Id da entidade.</param>
/// <param name="CenterX">Centro desenhado, em pixels do mundo (X).</param>
/// <param name="CenterY">Centro desenhado, em pixels do mundo (Y).</param>
public readonly record struct PickCandidate(int EntityId, float CenterX, float CenterY);

/// <summary>Escolha da entidade sob o clique do mouse, em pixels do mundo.</summary>
public static class EntityPicking
{
    /// <summary>
    /// Id da entidade cujo centro desenhado está a no máximo
    /// <paramref name="halfSize"/> do ponto em X e em Y (uma caixa do tamanho de
    /// um tile em volta do centro, que equivale ao tile da entidade parada).
    /// Com várias, a de menor distância euclidiana ao ponto e, empatadas, a de
    /// menor id; nenhuma, <c>null</c>.
    /// </summary>
    /// <param name="worldX">Ponto do clique em pixels do mundo (X), já com a câmera aplicada.</param>
    /// <param name="worldY">Ponto do clique em pixels do mundo (Y), já com a câmera aplicada.</param>
    /// <param name="candidates">Entidades que podem ser escolhidas.</param>
    /// <param name="halfSize">Meia largura da caixa, em pixels.</param>
    public static int? PickAt(float worldX, float worldY, IEnumerable<PickCandidate> candidates, float halfSize)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        int? best = null;
        var bestDistance = double.MaxValue;
        foreach (var candidate in candidates)
        {
            double dx = candidate.CenterX - worldX;
            double dy = candidate.CenterY - worldY;
            if (Math.Abs(dx) > halfSize || Math.Abs(dy) > halfSize)
            {
                continue;
            }

            var distance = (dx * dx) + (dy * dy);
            if (best is null
                || distance < bestDistance
                || (distance == bestDistance && candidate.EntityId < best.Value))
            {
                best = candidate.EntityId;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>
    /// Tile que contém o pixel do mundo, arredondando para baixo: pixel
    /// negativo dá tile negativo (−1 a −<paramref name="tileSize"/> dão −1).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="tileSize"/> não positivo.</exception>
    public static int WorldToTile(float worldPixel, int tileSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tileSize);
        return (int)Math.Floor(worldPixel / tileSize);
    }
}
