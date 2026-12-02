using Valdren.Shared.World;

namespace Valdren.Shared.Skills;

/// <summary>
/// Conta da mira de área no cliente, igual à do servidor: a área é o quadrado
/// de Chebyshev de lado <c>2r+1</c> em volta do tile central, e o ponto vale
/// a no máximo o alcance (Chebyshev) de quem usa.
/// </summary>
public static class AreaAim
{
    /// <summary>Lado do quadrado da área, em tiles (<c>2r+1</c>); raio negativo conta como 0.</summary>
    /// <param name="radiusTiles">Raio da área.</param>
    public static int SideTiles(int radiusTiles) => (2 * Math.Max(0, radiusTiles)) + 1;

    /// <summary>Tiles cobertos pelo raio em volta do tile central, fileira por fileira.</summary>
    /// <param name="centerX">Coluna do tile central.</param>
    /// <param name="centerY">Fileira do tile central.</param>
    /// <param name="radiusTiles">Raio da área.</param>
    public static IReadOnlyList<(int X, int Y)> CoveredTiles(int centerX, int centerY, int radiusTiles)
    {
        var r = Math.Max(0, radiusTiles);
        var tiles = new List<(int X, int Y)>(SideTiles(r) * SideTiles(r));
        for (var y = centerY - r; y <= centerY + r; y++)
        {
            for (var x = centerX - r; x <= centerX + r; x++)
            {
                tiles.Add((x, y));
            }
        }

        return tiles;
    }

    /// <summary>Diz se o ponto está no alcance (Chebyshev) de quem usa.</summary>
    /// <param name="casterX">Coluna de quem usa.</param>
    /// <param name="casterY">Fileira de quem usa.</param>
    /// <param name="x">Coluna do ponto.</param>
    /// <param name="y">Fileira do ponto.</param>
    /// <param name="rangeTiles">Alcance da skill.</param>
    public static bool IsInRange(int casterX, int casterY, int x, int y, int rangeTiles) =>
        TileDistance.Chebyshev(casterX, casterY, x, y) <= rangeTiles;
}
