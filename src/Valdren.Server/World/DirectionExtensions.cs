using Valdren.Shared.Messages;

namespace Valdren.Server.World;

/// <summary>
/// Deslocamento em tiles de cada <see cref="Direction"/>: norte é y − 1, leste
/// é x + 1, sul é y + 1 e oeste é x − 1 (y cresce para baixo, como na grade).
/// </summary>
public static class DirectionExtensions
{
    /// <summary>
    /// Lê o deslocamento (dx, dy) de uma das 8 direções.
    /// </summary>
    /// <returns>
    /// <c>false</c> para <see cref="Direction.None"/> e para qualquer valor
    /// fora de 1..8, que não são direções de movimento.
    /// </returns>
    public static bool TryGetOffset(this Direction direction, out int dx, out int dy)
    {
        (dx, dy) = direction switch
        {
            Direction.North => (0, -1),
            Direction.NorthEast => (1, -1),
            Direction.East => (1, 0),
            Direction.SouthEast => (1, 1),
            Direction.South => (0, 1),
            Direction.SouthWest => (-1, 1),
            Direction.West => (-1, 0),
            Direction.NorthWest => (-1, -1),
            _ => (0, 0),
        };

        return dx != 0 || dy != 0;
    }

    /// <summary>Diz se a direção é uma das 4 diagonais.</summary>
    public static bool IsDiagonal(this Direction direction) =>
        direction is Direction.NorthEast or Direction.SouthEast or Direction.SouthWest or Direction.NorthWest;

    /// <summary>
    /// Diz se o valor é uma direção conhecida (de <see cref="Direction.None"/>
    /// a <see cref="Direction.NorthWest"/>).
    /// </summary>
    public static bool IsDefined(this Direction direction) =>
        direction <= Direction.NorthWest; // Direction é byte: nunca fica abaixo de None (0).
}
