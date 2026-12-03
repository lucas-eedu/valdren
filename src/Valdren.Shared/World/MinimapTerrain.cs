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
