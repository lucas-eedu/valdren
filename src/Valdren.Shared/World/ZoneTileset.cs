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
    private static readonly IReadOnlySet<int> NoTiles = new HashSet<int>();
    private static readonly IReadOnlyDictionary<int, IReadOnlyList<ZoneTileFrame>> NoAnimations =
        new Dictionary<int, IReadOnlyList<ZoneTileFrame>>();
    private static readonly IReadOnlyDictionary<int, ZoneTileLight> NoLights = new Dictionary<int, ZoneTileLight>();

    /// <summary>
    /// Ids locais dos tiles com a propriedade <c>colide</c> igual a <c>true</c>:
    /// bloqueiam a passagem em qualquer camada de desenho. Vazio por padrão.
    /// </summary>
    public IReadOnlySet<int> CollidingTiles { get; init; } = NoTiles;

    /// <summary>
    /// Animações dos tiles (lista <c>animation</c> do Tiled), por id local do
    /// tile animado, com os quadros na ordem do arquivo. Vazio por padrão. O
    /// servidor não as usa.
    /// </summary>
    public IReadOnlyDictionary<int, IReadOnlyList<ZoneTileFrame>> Animations { get; init; } = NoAnimations;

    /// <summary>
    /// Luz dos tiles com a propriedade <c>luz</c> (e a opcional
    /// <c>luz_raio</c>), por id local. Vazio por padrão. Só o cliente usa
    /// (<see cref="ZoneLights.Collect"/>).
    /// </summary>
    public IReadOnlyDictionary<int, ZoneTileLight> LightTiles { get; init; } = NoLights;

    /// <summary>Quantidade de fileiras de tiles no atlas.</summary>
    public int Rows => (TileCount + Columns - 1) / Columns;

    /// <summary>Diz se o tile de id local informado tem <c>colide</c> igual a <c>true</c>.</summary>
    /// <param name="localId">Id do tile dentro do tileset, a partir de 0.</param>
    public bool Collides(int localId) => CollidingTiles.Contains(localId);

    /// <summary>
    /// Igualdade por valor, inclusive dos tiles com <c>colide</c>, das
    /// animações e das luzes dos tiles (comparadas pelo conteúdo, não pela
    /// referência das coleções).
    /// </summary>
    /// <param name="other">Tileset a comparar.</param>
    public bool Equals(ZoneTileset? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null
            || Image != other.Image
            || ImageWidth != other.ImageWidth
            || ImageHeight != other.ImageHeight
            || Columns != other.Columns
            || TileCount != other.TileCount
            || TileWidth != other.TileWidth
            || TileHeight != other.TileHeight
            || Margin != other.Margin
            || Spacing != other.Spacing
            || !CollidingTiles.SetEquals(other.CollidingTiles)
            || Animations.Count != other.Animations.Count
            || LightTiles.Count != other.LightTiles.Count)
        {
            return false;
        }

        foreach (var (id, frames) in Animations)
        {
            if (!other.Animations.TryGetValue(id, out var otherFrames) || !frames.SequenceEqual(otherFrames))
            {
                return false;
            }
        }

        foreach (var (id, light) in LightTiles)
        {
            if (!other.LightTiles.TryGetValue(id, out var otherLight) || light != otherLight)
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Image);
        hash.Add(ImageWidth);
        hash.Add(ImageHeight);
        hash.Add(Columns);
        hash.Add(TileCount);
        hash.Add(TileWidth);
        hash.Add(TileHeight);
        hash.Add(Margin);
        hash.Add(Spacing);
        hash.Add(CollidingTiles.Count);
        hash.Add(Animations.Count);
        hash.Add(LightTiles.Count);
        return hash.ToHashCode();
    }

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
