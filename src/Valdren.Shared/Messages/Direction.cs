namespace Valdren.Shared.Messages;

/// <summary>
/// Direção do movimento por tile: parado ou uma das 8 direções.
/// Ocupa 1 byte no formato serializado.
/// </summary>
public enum Direction : byte
{
    /// <summary>Parar (nenhuma direção).</summary>
    None = 0,

    /// <summary>Norte (para cima).</summary>
    North = 1,

    /// <summary>Nordeste.</summary>
    NorthEast = 2,

    /// <summary>Leste (para a direita).</summary>
    East = 3,

    /// <summary>Sudeste.</summary>
    SouthEast = 4,

    /// <summary>Sul (para baixo).</summary>
    South = 5,

    /// <summary>Sudoeste.</summary>
    SouthWest = 6,

    /// <summary>Oeste (para a esquerda).</summary>
    West = 7,

    /// <summary>Noroeste.</summary>
    NorthWest = 8,
}
