namespace Valdren.Shared.World;

/// <summary>
/// Lê os tilesets externos de um mapa já lido, usado pelo servidor e pelo
/// cliente. Não lê arquivo: quem chama entrega a função que transforma o
/// caminho lógico (começando em <c>data/</c>) no texto do arquivo.
/// </summary>
public static class ZoneTilesetLoader
{
    /// <summary>
    /// Resolve cada <see cref="ZoneTilesetRef.Source"/> de <see cref="ZoneMap.Tilesets"/>
    /// a partir de <paramref name="mapPath"/> e lê o <c>.tsj</c> com o
    /// <see cref="TsjTilesetReader"/>.
    /// </summary>
    /// <param name="map">Mapa lido pelo <see cref="TmjZoneReader"/>.</param>
    /// <param name="mapPath">Caminho lógico do mapa, como <c>data/zones/&lt;id&gt;.tmj</c>.</param>
    /// <param name="readText">Lê o texto do arquivo do caminho lógico informado.</param>
    /// <returns>Os tilesets, na ordem de <see cref="ZoneMap.Tilesets"/>.</returns>
    /// <exception cref="ZoneFormatException">
    /// Caminho fora de <c>data/</c> ou tileset fora do formato aceito.
    /// </exception>
    public static IReadOnlyList<ZoneTileset> LoadAll(ZoneMap map, string mapPath, Func<string, string> readText)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(mapPath);
        ArgumentNullException.ThrowIfNull(readText);

        var tilesets = new List<ZoneTileset>(map.Tilesets.Count);
        foreach (var reference in map.Tilesets)
        {
            var path = ZoneAssets.ResolveRelativePath(mapPath, reference.Source);
            tilesets.Add(TsjTilesetReader.Read(readText(path), path));
        }

        return tilesets;
    }
}
