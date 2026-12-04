namespace Valdren.Shared.World;

/// <summary>
/// Regras puras de profundidade do desenho da zona, em pixels de mundo: a
/// ordem entre as células da camada <c>objetos</c> e os bonecos (Y-sort) e a
/// regra de "o jogador está embaixo da camada <c>acima</c>".
/// </summary>
/// <remarks>
/// O cliente (Godot) só aplica o resultado: a <c>TileMapLayer</c> da camada
/// <c>objetos</c> tem Y-sort com <c>y_sort_origin</c> 0, e por isso cada célula
/// é ordenada pelo centro do tile; o boneco é ordenado pela própria
/// <c>Position.Y</c>. Ver <c>docs/tecnico/formato-de-zona.md</c>.
/// </remarks>
public static class ZoneDepth
{
    /// <summary>Tamanho do tile em pixels (decidido: 32 px).</summary>
    public const int TileSize = TmjZoneReader.TileSize;

    /// <summary>
    /// Chave Y de uma célula da camada <c>objetos</c>: o centro do tile,
    /// <c>row * 32 + 16</c>.
    /// </summary>
    /// <param name="row">Fileira da célula, a partir de 0 no topo.</param>
    public static float CellSortY(int row) => (row * TileSize) + (TileSize / 2f);

    /// <summary>
    /// Chave Y de um boneco: a própria posição Y. Parado, o boneco fica no
    /// centro do tile (<c>tile * 32 + 16</c>); durante o passo, a posição é
    /// interpolada entre os dois tiles.
    /// </summary>
    /// <param name="positionY">Posição Y do boneco, em pixels de mundo.</param>
    public static float EntitySortY(float positionY) => positionY;

    /// <summary>
    /// Diz se o boneco é desenhado na frente da célula da camada <c>objetos</c>
    /// na fileira informada: a chave do boneco é maior ou igual à da célula.
    /// No empate, o boneco fica na frente (os bonecos vêm depois da zona na
    /// árvore de cena).
    /// </summary>
    /// <param name="entityY">Posição Y do boneco, em pixels de mundo.</param>
    /// <param name="objectRow">Fileira da célula de objeto.</param>
    public static bool EntityDrawsInFront(float entityY, int objectRow) =>
        EntitySortY(entityY) >= CellSortY(objectRow);

    /// <summary>
    /// Diz se o jogador no tile (x, y) está embaixo da camada <c>acima</c>: a
    /// camada existe e tem GID não vazio (sem contar os bits de espelhamento)
    /// no tile do jogador ou no tile logo acima dele, onde fica a cabeça do
    /// boneco. Tile fora da grade conta como vazio.
    /// </summary>
    /// <param name="above">Camada <c>acima</c>; <c>null</c> se o mapa não a tem.</param>
    /// <param name="tileX">Coluna do jogador.</param>
    /// <param name="tileY">Fileira do jogador.</param>
    public static bool IsUnderAbove(ZoneTileLayer? above, int tileX, int tileY)
    {
        if (above is null)
        {
            return false;
        }

        return HasTile(above, tileX, tileY) || HasTile(above, tileX, tileY - 1);
    }

    private static bool HasTile(ZoneTileLayer layer, int x, int y)
    {
        if (x < 0 || y < 0 || x >= layer.Width || y >= layer.Height)
        {
            return false;
        }

        return (layer.GetGid(x, y) & ZoneAssets.GidMask) != 0;
    }
}
