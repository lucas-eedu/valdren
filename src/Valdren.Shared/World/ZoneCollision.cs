namespace Valdren.Shared.World;

/// <summary>
/// Junta as duas fontes de colisão de uma zona: a camada <c>colisao</c> do
/// mapa e a propriedade <c>colide</c> dos tiles dos tilesets, usada nas
/// camadas de desenho. Usada pelo servidor e pelo cliente, para os dois terem
/// a mesma grade.
/// </summary>
public static class ZoneCollision
{
    /// <summary>
    /// Devolve o mapa com a grade combinada: um tile fica bloqueado se já
    /// estava bloqueado pela camada <c>colisao</c> ou se, em qualquer camada de
    /// desenho presente (<c>chao</c>, <c>chao_2</c>, <c>decoracao</c>,
    /// <c>objetos</c>, <c>acima</c>), o GID cai num tile com <c>colide</c>. Os
    /// bits de espelhamento do GID são ignorados.
    /// </summary>
    /// <param name="map">Mapa lido pelo <see cref="TmjZoneReader"/>.</param>
    /// <param name="tilesets">Tilesets do mapa, na ordem de <see cref="ZoneMap.Tilesets"/>.</param>
    /// <param name="mapPath">Caminho do mapa, citado nas mensagens de erro.</param>
    /// <returns>O mapa com a grade combinada; o resto fica igual.</returns>
    /// <exception cref="ArgumentException">A quantidade de tilesets não confere com o mapa.</exception>
    /// <exception cref="ZoneFormatException">
    /// GID sem tileset no mapa ou id local fora do tileset.
    /// </exception>
    public static ZoneMap Apply(ZoneMap map, IReadOnlyList<ZoneTileset> tilesets, string mapPath)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(tilesets);
        ArgumentNullException.ThrowIfNull(mapPath);

        if (tilesets.Count != map.Tilesets.Count)
        {
            throw new ArgumentException(
                $"O mapa tem {map.Tilesets.Count} tilesets, mas foram entregues {tilesets.Count}.",
                nameof(tilesets));
        }

        var width = map.Grid.Width;
        var height = map.Grid.Height;
        var blocked = new bool[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                blocked[(y * width) + x] = map.Grid.IsBlocked(x, y);
            }
        }

        foreach (var (name, layer) in map.DrawLayers())
        {
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var gid = layer.GetGid(x, y);
                    var clean = gid & ZoneAssets.GidMask;
                    if (clean != 0 && !map.Tilesets.Any(t => (uint)t.FirstGid <= clean))
                    {
                        throw new ZoneFormatException(
                            mapPath,
                            $"o tile ({x}, {y}) da camada '{name}' usa o GID {clean}, que não pertence a nenhum tileset do mapa; confira a lista 'tilesets' e os 'firstgid'.");
                    }

                    if (ZoneAssets.SplitGid(gid, map.Tilesets, mapPath) is not { } tile)
                    {
                        continue;
                    }

                    var tileset = tilesets[tile.TilesetIndex];
                    if (!tileset.Contains(tile.LocalId))
                    {
                        throw new ZoneFormatException(
                            mapPath,
                            $"o tile ({x}, {y}) da camada '{name}' usa o id local {tile.LocalId}, mas o tileset '{map.Tilesets[tile.TilesetIndex].Source}' tem {tileset.TileCount} tiles.");
                    }

                    if (tileset.Collides(tile.LocalId))
                    {
                        blocked[(y * width) + x] = true;
                    }
                }
            }
        }

        return map with { Grid = ZoneGrid.FromBlocked(width, height, blocked) };
    }
}
