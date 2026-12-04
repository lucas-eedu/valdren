using Valdren.Shared.Messages;

namespace Valdren.Shared.World;

/// <summary>
/// Converte eixos de entrada (teclado) em <see cref="Direction"/>. O eixo y
/// cresce para baixo, como na grade: y = −1 é norte e y = 1 é sul.
/// </summary>
public static class DirectionInput
{
    /// <summary>
    /// Devolve a direção dos eixos x e y. Valores fora de −1..1 são limitados
    /// a −1..1; (0, 0) é <see cref="Direction.None"/>.
    /// </summary>
    public static Direction FromAxes(int x, int y)
    {
        x = Math.Clamp(x, -1, 1);
        y = Math.Clamp(y, -1, 1);

        return (x, y) switch
        {
            (0, -1) => Direction.North,
            (1, -1) => Direction.NorthEast,
            (1, 0) => Direction.East,
            (1, 1) => Direction.SouthEast,
            (0, 1) => Direction.South,
            (-1, 1) => Direction.SouthWest,
            (-1, 0) => Direction.West,
            (-1, -1) => Direction.NorthWest,
            _ => Direction.None,
        };
    }
}
