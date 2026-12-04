namespace Valdren.Shared.World;

/// <summary>
/// Cor média de um tile do atlas, para o minimapa: média das cores ponderada
/// pelo alfa, na região do tile (com <see cref="ZoneTileset.Margin"/> e
/// <see cref="ZoneTileset.Spacing"/>).
/// </summary>
public static class TileAverageColor
{
    /// <summary>
    /// Cobertura mínima de alfa (média do alfa no tile, de 0 a 1) para o tile
    /// ter cor. Abaixo disso o tile é tratado como transparente e o minimapa
    /// passa para a camada de baixo. PROVISÓRIO: 50%.
    /// </summary>
    public const double MinCoverage = 0.5;

    /// <summary>
    /// Calcula a cor média do tile de id local informado.
    /// </summary>
    /// <param name="rgba">Pixels da imagem do tileset em RGBA8, em ordem de fileiras.</param>
    /// <param name="imageWidth">Largura da imagem, em pixels.</param>
    /// <param name="tileset">Tileset dono da imagem (altura da imagem, margem, espaçamento e colunas).</param>
    /// <param name="localId">Id local do tile.</param>
    /// <returns>
    /// A cor em RGBA empacotado (<c>0xRRGGBBAA</c>, alfa 255), ou <c>null</c>
    /// quando a cobertura de alfa fica abaixo de <see cref="MinCoverage"/>.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// Buffer menor que a imagem declarada, largura não positiva ou tile fora da imagem.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Id local fora do tileset.</exception>
    public static uint? Compute(ReadOnlySpan<byte> rgba, int imageWidth, ZoneTileset tileset, int localId)
    {
        ArgumentNullException.ThrowIfNull(tileset);

        if (imageWidth <= 0)
        {
            throw new ArgumentException($"A largura da imagem precisa ser maior que zero (recebido {imageWidth}).", nameof(imageWidth));
        }

        var imageHeight = tileset.ImageHeight;
        var needed = (long)imageWidth * imageHeight * 4;
        if (rgba.Length < needed)
        {
            throw new ArgumentException(
                $"O buffer tem {rgba.Length} bytes, mas a imagem de {imageWidth}×{imageHeight} px em RGBA8 precisa de {needed}.",
                nameof(rgba));
        }

        var (column, row) = tileset.GetAtlasCoords(localId);
        var left = tileset.Margin + (column * (tileset.TileWidth + tileset.Spacing));
        var top = tileset.Margin + (row * (tileset.TileHeight + tileset.Spacing));
        if (left + tileset.TileWidth > imageWidth || top + tileset.TileHeight > imageHeight)
        {
            throw new ArgumentException(
                $"O tile {localId} ocupa ({left}, {top}) a ({left + tileset.TileWidth}, {top + tileset.TileHeight}), fora da imagem de {imageWidth}×{imageHeight} px.",
                nameof(localId));
        }

        long sumR = 0;
        long sumG = 0;
        long sumB = 0;
        long sumA = 0;
        for (var y = top; y < top + tileset.TileHeight; y++)
        {
            var rowStart = ((long)y * imageWidth) + left;
            for (var x = 0; x < tileset.TileWidth; x++)
            {
                var i = (int)((rowStart + x) * 4);
                long alpha = rgba[i + 3];
                sumR += rgba[i] * alpha;
                sumG += rgba[i + 1] * alpha;
                sumB += rgba[i + 2] * alpha;
                sumA += alpha;
            }
        }

        var pixels = (long)tileset.TileWidth * tileset.TileHeight;
        var coverage = sumA / (255.0 * pixels);
        if (sumA == 0 || coverage < MinCoverage)
        {
            return null;
        }

        var r = (uint)((sumR + (sumA / 2)) / sumA);
        var g = (uint)((sumG + (sumA / 2)) / sumA);
        var b = (uint)((sumB + (sumA / 2)) / sumA);
        return (r << 24) | (g << 16) | (b << 8) | 0xFFu;
    }
}
