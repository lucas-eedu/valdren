namespace Valdren.Shared.World;

/// <summary>
/// Tileset externo (<c>.tsj</c>) lido pelo <see cref="TsjTilesetReader"/>: uma
/// imagem em grade (atlas) com tiles de 32×32 px.
/// </summary>
/// <param name="Image">Caminho da imagem como está no arquivo, relativo à pasta do <c>.tsj</c>.</param>
/// <param name="ImageWidth">Largura da imagem, em pixels.</param>
/// <param name="ImageHeight">Altura da imagem, em pixels.</param>
/// <param name="Columns">Quantidade de colunas de tiles no atlas.</param>
/// <param name="TileCount">Quantidade de tiles do tileset.</param>
/// <param name="TileWidth">Largura do tile, em pixels (sempre 32).</param>
/// <param name="TileHeight">Altura do tile, em pixels (sempre 32).</param>
/// <param name="Margin">Borda da imagem antes do primeiro tile, em pixels.</param>
/// <param name="Spacing">Espaço entre tiles vizinhos, em pixels.</param>
public sealed record ZoneTileset(
    string Image,
    int ImageWidth,
    int ImageHeight,
    int Columns,
    int TileCount,
    int TileWidth,
    int TileHeight,
    int Margin,
    int Spacing)
{
    /// <summary>Quantidade de fileiras de tiles no atlas.</summary>
    public int Rows => (TileCount + Columns - 1) / Columns;

    /// <summary>Diz se o id local existe no tileset (de 0 a <see cref="TileCount"/> − 1).</summary>
    public bool Contains(int localId) => localId >= 0 && localId < TileCount;

    /// <summary>Coluna e fileira, no atlas, do tile de id local informado.</summary>
    /// <param name="localId">Id do tile dentro do tileset, a partir de 0.</param>
    /// <exception cref="ArgumentOutOfRangeException">Id fora do tileset.</exception>
    public (int Column, int Row) GetAtlasCoords(int localId)
    {
        if (!Contains(localId))
        {
            throw new ArgumentOutOfRangeException(
                nameof(localId),
                localId,
                $"O tileset tem {TileCount} tiles; o id local precisa estar entre 0 e {TileCount - 1}.");
        }

        return (localId % Columns, localId / Columns);
    }
}
