namespace Valdren.Shared.World;

/// <summary>
/// Cores do terreno do minimapa, um RGBA empacotado (<c>0xRRGGBBAA</c>) por
/// tile, em ordem de fileiras (índice <c>y * Width + x</c>).
/// </summary>
/// <remarks>
/// Regras de cada tile:
/// <list type="number">
/// <item>Tile de saída (<see cref="ZoneMinimap"/>) tem <see cref="MinimapPalette.Exit"/>.</item>
/// <item>Senão, vale a cor do tile visível mais de cima, nesta ordem: <c>acima</c>,
/// <c>objetos</c>, <c>decoracao</c>, <c>chao_2</c>, <c>chao</c>. Camada ausente,
/// GID vazio ou tile sem cor passa para a camada de baixo.</item>
/// <item>Sem cor de nenhuma camada, vale <see cref="MinimapPalette.Free"/> ou
/// <see cref="MinimapPalette.Blocked"/>.</item>
/// <item>Tile bloqueado na grade que pegou cor de camada sai escurecido por
/// <see cref="MinimapPalette.BlockedShade"/>.</item>
/// </list>
/// </remarks>
public static class MinimapTerrain
{
    private const string SourceName = "minimapa";

    /// <summary>Monta as cores do minimapa da zona.</summary>
    /// <param name="map">Zona, com a grade já combinada pela <see cref="ZoneCollision"/>.</param>
    /// <param name="tileColor">
    /// Cor de um tile (índice do tileset, id local) em RGBA empacotado, ou
    /// <c>null</c> se o tile é quase todo transparente.
    /// </param>
    /// <param name="palette">Cores de reserva e escurecimento.</param>
    public static uint[] Compose(ZoneMap map, Func<int, int, uint?> tileColor, MinimapPalette palette)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(tileColor);

        var minimap = ZoneMinimap.FromMap(map);
        var width = minimap.Width;
        var height = minimap.Height;

        // De cima para baixo: o inverso de ZoneMap.DrawLayers().
        var layers = new List<ZoneTileLayer>();
        foreach (var (_, layer) in map.DrawLayers())
        {
            layers.Insert(0, layer);
        }

        var colors = new uint[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = (y * width) + x;
                var cell = minimap.Cells[index];
                if (cell == MinimapCell.Exit)
                {
                    colors[index] = palette.Exit;
                    continue;
                }

                var blocked = cell == MinimapCell.Blocked;
                var layerColor = TopColor(layers, map.Tilesets, tileColor, x, y);
                colors[index] = layerColor switch
                {
                    null => blocked ? palette.Blocked : palette.Free,
                    { } color => blocked ? Shade(color, palette.BlockedShade) : color,
                };
            }
        }

        return colors;
    }

    /// <summary>
    /// Monta a imagem detalhada do minimapa (#234), com N × N pixels por tile.
    /// </summary>
    /// <remarks>
    /// Regras de cada tile:
    /// <list type="number">
    /// <item>Tile de saída: todas as células com <see cref="MinimapPalette.Exit"/>.</item>
    /// <item>Senão, começa em <see cref="MinimapPalette.Free"/> ou
    /// <see cref="MinimapPalette.Blocked"/> e compõe "por cima" (alfa) as
    /// miniaturas das camadas, de baixo para cima, na ordem de
    /// <see cref="ZoneMap.DrawLayers"/>. Camada ausente, GID vazio ou
    /// miniatura <c>null</c> não muda nada.</item>
    /// <item>Tile bloqueado na grade sai escurecido por <see cref="MinimapPalette.BlockedShade"/>.</item>
    /// <item>O resultado é sempre opaco.</item>
    /// </list>
    /// </remarks>
    /// <param name="map">Zona, com a grade já combinada pela <see cref="ZoneCollision"/>.</param>
    /// <param name="miniature">
    /// Miniatura de um tile (índice do tileset, id local): N × N células em
    /// RGBA empacotado, em ordem de fileiras, ou <c>null</c> para tile todo transparente.
    /// </param>
    /// <param name="palette">Cores de fundo, saída e escurecimento.</param>
    /// <param name="cellsPerTile">Pixels por lado de cada tile (N), pelo menos 1.</param>
    /// <exception cref="ArgumentException">Miniatura com quantidade de células diferente de N × N.</exception>
    public static MinimapImage ComposeDetailed(
        ZoneMap map, Func<int, int, uint[]?> miniature, MinimapPalette palette, int cellsPerTile)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(miniature);
        ArgumentOutOfRangeException.ThrowIfLessThan(cellsPerTile, 1);

        var minimap = ZoneMinimap.FromMap(map);
        var n = cellsPerTile;
        var width = minimap.Width * n;
        var height = minimap.Height * n;
        var pixels = new uint[width * height];

        // De baixo para cima: a ordem de ZoneMap.DrawLayers().
        var layers = map.DrawLayers().Select(pair => pair.Layer).ToArray();
        var cells = new uint[n * n];

        for (var ty = 0; ty < minimap.Height; ty++)
        {
            for (var tx = 0; tx < minimap.Width; tx++)
            {
                var cell = minimap.Cells[(ty * minimap.Width) + tx];
                if (cell == MinimapCell.Exit)
                {
                    Array.Fill(cells, palette.Exit);
                }
                else
                {
                    var blocked = cell == MinimapCell.Blocked;
                    Array.Fill(cells, Opaque(blocked ? palette.Blocked : palette.Free));
                    foreach (var layer in layers)
                    {
                        if (tx >= layer.Width || ty >= layer.Height)
                        {
                            continue;
                        }

                        if (ZoneAssets.SplitGid(layer.GetGid(tx, ty), map.Tilesets, SourceName) is not { } tile)
                        {
                            continue;
                        }

                        if (miniature(tile.TilesetIndex, tile.LocalId) is not { } mini)
                        {
                            continue;
                        }

                        if (mini.Length != cells.Length)
                        {
                            throw new ArgumentException(
                                $"A miniatura do tile {tile.LocalId} tem {mini.Length} células, mas o minimapa usa {n}×{n}.",
                                nameof(miniature));
                        }

                        for (var i = 0; i < cells.Length; i++)
                        {
                            cells[i] = Over(mini[i], cells[i]);
                        }
                    }

                    if (blocked)
                    {
                        for (var i = 0; i < cells.Length; i++)
                        {
                            cells[i] = Shade(cells[i], palette.BlockedShade);
                        }
                    }
                }

                for (var cy = 0; cy < n; cy++)
                {
                    var rowStart = (((ty * n) + cy) * width) + (tx * n);
                    for (var cx = 0; cx < n; cx++)
                    {
                        pixels[rowStart + cx] = Opaque(cells[(cy * n) + cx]);
                    }
                }
            }
        }

        return new MinimapImage(width, height, pixels);
    }

    // Composição "por cima" de src sobre dst opaco; o resultado é opaco.
    private static uint Over(uint src, uint dst)
    {
        var a = src & 0xFF;
        if (a == 0)
        {
            return dst;
        }

        if (a == 0xFF)
        {
            return src;
        }

        var inv = 255 - a;
        uint Mix(int shift) => ((((src >> shift) & 0xFF) * a) + (((dst >> shift) & 0xFF) * inv) + 127) / 255;
        return (Mix(24) << 24) | (Mix(16) << 16) | (Mix(8) << 8) | 0xFFu;
    }

    private static uint Opaque(uint rgba) => rgba | 0xFFu;

    private static uint? TopColor(
        List<ZoneTileLayer> layers,
        IReadOnlyList<ZoneTilesetRef> refs,
        Func<int, int, uint?> tileColor,
        int x,
        int y)
    {
        foreach (var layer in layers)
        {
            if (x >= layer.Width || y >= layer.Height)
            {
                continue;
            }

            if (ZoneAssets.SplitGid(layer.GetGid(x, y), refs, SourceName) is not { } tile)
            {
                continue;
            }

            if (tileColor(tile.TilesetIndex, tile.LocalId) is { } color)
            {
                return color;
            }
        }

        return null;
    }

    private static uint Shade(uint rgba, float factor)
    {
        var f = Math.Clamp(factor, 0f, 1f);
        var r = (uint)MathF.Round(((rgba >> 24) & 0xFF) * f);
        var g = (uint)MathF.Round(((rgba >> 16) & 0xFF) * f);
        var b = (uint)MathF.Round(((rgba >> 8) & 0xFF) * f);
        return (r << 24) | (g << 16) | (b << 8) | (rgba & 0xFF);
    }
}
