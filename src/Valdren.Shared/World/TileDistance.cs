namespace Valdren.Shared.World;

/// <summary>Distâncias entre tiles.</summary>
public static class TileDistance
{
    /// <summary>
    /// Distância de Chebyshev: o maior entre a diferença de colunas e a de
    /// fileiras. Combina com o movimento em 8 direções (um passo diagonal
    /// conta 1) e com o alcance do ataque em tiles.
    /// </summary>
    public static int Chebyshev(int x1, int y1, int x2, int y2) =>
        (int)Math.Max(Math.Abs((long)x1 - x2), Math.Abs((long)y1 - y2));
}
