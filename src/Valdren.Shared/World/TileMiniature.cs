namespace Valdren.Shared.World;

/// <summary>
/// Miniatura de um tile do atlas para o minimapa detalhado (#234): o tile é
/// dividido em N × N blocos iguais, e cada bloco vira uma célula com a média
/// de cor ponderada pelo alfa e o alfa médio, em RGBA empacotado
/// (<c>0xRRGGBBAA</c>). A região do tile segue a margem e o espaçamento do
/// tileset, como em <see cref="TileAverageColor"/>.
/// </summary>
public static class TileMiniature
{
    /// <summary>Reduz o tile de id local informado a N × N células.</summary>
    /// <param name="rgba">Pixels da imagem do tileset em RGBA8, em ordem de fileiras.</param>
    /// <param name="imageWidth">Largura da imagem, em pixels.</param>
    /// <param name="tileset">Tileset dono da imagem.</param>
    /// <param name="localId">Id local do tile.</param>
    /// <param name="cells">Células por lado (N), pelo menos 1.</param>
    /// <returns>
    /// As N × N células em ordem de fileiras, ou <c>null</c> quando o tile é
    /// todo transparente.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// Largura ou altura do tile não múltipla de N, largura da imagem não
    /// positiva, buffer menor que a imagem ou tile fora da imagem.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">N menor que 1 ou id local fora do tileset.</exception>
    public static uint[]? Compute(ReadOnlySpan<byte> rgba, int imageWidth, ZoneTileset tileset, int localId, int cells)
    {
        ArgumentNullException.ThrowIfNull(tileset);
        ArgumentOutOfRangeException.ThrowIfLessThan(cells, 1);

        if (tileset.TileWidth % cells != 0 || tileset.TileHeight % cells != 0)
        {
            throw new ArgumentException(
                $"O tile de {tileset.TileWidth}×{tileset.TileHeight} px não se divide em {cells}×{cells} células iguais.",
                nameof(cells));
        }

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

        var blockW = tileset.TileWidth / cells;
        var blockH = tileset.TileHeight / cells;
        var pixels = (long)blockW * blockH;
        var result = new uint[cells * cells];
        var anyAlpha = false;
        for (var cy = 0; cy < cells; cy++)
        {
            for (var cx = 0; cx < cells; cx++)
            {
                long sumR = 0;
                long sumG = 0;
                long sumB = 0;
                long sumA = 0;
                for (var y = top + (cy * blockH); y < top + ((cy + 1) * blockH); y++)
                {
                    var rowStart = ((long)y * imageWidth) + left + (cx * blockW);
                    for (var x = 0; x < blockW; x++)
                    {
                        var i = (int)((rowStart + x) * 4);
                        long alpha = rgba[i + 3];
                        sumR += rgba[i] * alpha;
                        sumG += rgba[i + 1] * alpha;
                        sumB += rgba[i + 2] * alpha;
                        sumA += alpha;
                    }
                }

                if (sumA == 0)
                {
                    result[(cy * cells) + cx] = 0;
                    continue;
                }

                anyAlpha = true;
                var r = (uint)((sumR + (sumA / 2)) / sumA);
                var g = (uint)((sumG + (sumA / 2)) / sumA);
                var b = (uint)((sumB + (sumA / 2)) / sumA);
                var a = (uint)((sumA + (pixels / 2)) / pixels);
                result[(cy * cells) + cx] = (r << 24) | (g << 16) | (b << 8) | a;
            }
        }

        return anyAlpha ? result : null;
    }
}
