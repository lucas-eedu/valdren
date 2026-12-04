namespace Valdren.Shared.World;

/// <summary>
/// Limites da câmera em pixels: as bordas da zona, para a tela não mostrar o
/// vazio além do mapa.
/// </summary>
/// <param name="Left">Borda esquerda, em pixels (sempre 0).</param>
/// <param name="Top">Borda de cima, em pixels (sempre 0).</param>
/// <param name="Right">Borda direita, em pixels (largura vezes tamanho do tile).</param>
/// <param name="Bottom">Borda de baixo, em pixels (altura vezes tamanho do tile).</param>
public readonly record struct CameraBounds(int Left, int Top, int Right, int Bottom)
{
    /// <summary>
    /// Limites para uma zona de <paramref name="width"/> × <paramref name="height"/>
    /// tiles de <paramref name="tileSize"/> pixels.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Algum valor não positivo.</exception>
    public static CameraBounds ForZone(int width, int height, int tileSize = TmjZoneReader.TileSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tileSize);

        return new CameraBounds(0, 0, checked(width * tileSize), checked(height * tileSize));
    }

    /// <summary>Limites para a grade de uma zona, com tiles de 32 px.</summary>
    public static CameraBounds ForZone(ZoneGrid grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        return ForZone(grid.Width, grid.Height);
    }
}
