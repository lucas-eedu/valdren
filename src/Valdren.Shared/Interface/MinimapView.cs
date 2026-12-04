using System.Numerics;

namespace Valdren.Shared.Interface;

/// <summary>
/// Estado e geometria da vista do minimapa redondo (#234): o nível de zoom
/// (pixels por tile), o deslocamento feito pelo arrasto (em tiles) e a
/// conversão entre tiles e pixels a partir do centro do círculo. Classe pura,
/// sem Godot; ver <c>docs/tecnico/minimapa.md</c>.
/// </summary>
/// <remarks>
/// Posições em tiles têm fração: o centro do tile (x, y) é (x + 0,5, y + 0,5).
/// Deslocamentos em pixels são medidos a partir do centro do círculo, com x
/// para a direita e y para baixo, como na tela.
/// </remarks>
public sealed class MinimapView
{
    /// <summary>Níveis de zoom, em pixels por tile, do mais afastado ao mais próximo. PROVISÓRIO: 1, 2 e 4.</summary>
    public static readonly IReadOnlyList<int> ZoomLevels = [1, 2, 4];

    /// <summary>Índice do zoom padrão em <see cref="ZoomLevels"/>. PROVISÓRIO: 1 (2 px por tile).</summary>
    public const int DefaultZoomIndex = 1;

    /// <summary>
    /// Distância, em pixels, a partir da qual o botão esquerdo apertado no
    /// círculo vira arrasto (e não clique para andar). PROVISÓRIO: 3.
    /// </summary>
    public const float DragThreshold = 3f;

    /// <summary>Índice do zoom atual em <see cref="ZoomLevels"/>.</summary>
    public int ZoomIndex { get; private set; } = DefaultZoomIndex;

    /// <summary>Pixels de minimapa por tile no zoom atual.</summary>
    public int PixelsPerTile => ZoomLevels[ZoomIndex];

    /// <summary>Deslocamento da vista em relação ao jogador, em tiles.</summary>
    public Vector2 Offset { get; private set; }

    /// <summary>Se ainda dá para aproximar.</summary>
    public bool CanZoomIn => ZoomIndex < ZoomLevels.Count - 1;

    /// <summary>Se ainda dá para afastar.</summary>
    public bool CanZoomOut => ZoomIndex > 0;

    /// <summary>Aproxima um nível, se der.</summary>
    /// <returns><c>true</c> se o zoom mudou.</returns>
    public bool ZoomIn()
    {
        if (!CanZoomIn)
        {
            return false;
        }

        ZoomIndex++;
        return true;
    }

    /// <summary>Afasta um nível, se der.</summary>
    /// <returns><c>true</c> se o zoom mudou.</returns>
    public bool ZoomOut()
    {
        if (!CanZoomOut)
        {
            return false;
        }

        ZoomIndex--;
        return true;
    }

    /// <summary>
    /// Arrasto do mouse em pixels: o mapa acompanha o mouse, então a vista
    /// anda no sentido contrário, dividido pelo zoom atual.
    /// </summary>
    public void Pan(float dxPx, float dyPx)
    {
        var ppt = PixelsPerTile;
        Offset -= new Vector2(dxPx / ppt, dyPx / ppt);
    }

    /// <summary>Zera o deslocamento: a vista volta ao jogador.</summary>
    public void Center() => Offset = Vector2.Zero;

    /// <summary>
    /// Trava o deslocamento para o centro da vista ficar dentro da zona, para
    /// o arrasto além da borda não se acumular.
    /// </summary>
    public void ClampOffset(Vector2 playerTile, int mapWidth, int mapHeight) =>
        Offset = ViewCenter(playerTile, mapWidth, mapHeight) - playerTile;

    /// <summary>
    /// Centro da vista em tiles: o jogador mais o deslocamento, limitado a
    /// [0, largura] e [0, altura] da zona.
    /// </summary>
    public Vector2 ViewCenter(Vector2 playerTile, int mapWidth, int mapHeight)
    {
        var center = playerTile + Offset;
        return new Vector2(
            Math.Clamp(center.X, 0f, Math.Max(mapWidth, 0)),
            Math.Clamp(center.Y, 0f, Math.Max(mapHeight, 0)));
    }

    /// <summary>Deslocamento em pixels, a partir do centro do círculo, de uma posição em tiles (com fração).</summary>
    public Vector2 ToView(Vector2 tilePosition, Vector2 viewCenter) => (tilePosition - viewCenter) * PixelsPerTile;

    /// <summary>Deslocamento em pixels, a partir do centro do círculo, do centro do tile (x, y).</summary>
    public Vector2 ToView(int tileX, int tileY, Vector2 viewCenter) =>
        ToView(new Vector2(tileX + 0.5f, tileY + 0.5f), viewCenter);

    /// <summary>
    /// Tile sob o ponto (deslocamento em pixels a partir do centro do círculo);
    /// <c>null</c> fora do círculo ou fora da zona.
    /// </summary>
    public (int X, int Y)? FromView(Vector2 offsetPx, Vector2 viewCenter, float radius, int mapWidth, int mapHeight)
    {
        if (!IsInside(offsetPx, radius))
        {
            return null;
        }

        var tile = viewCenter + (offsetPx / PixelsPerTile);
        var x = (int)MathF.Floor(tile.X);
        var y = (int)MathF.Floor(tile.Y);
        if (x < 0 || y < 0 || x >= mapWidth || y >= mapHeight)
        {
            return null;
        }

        return (x, y);
    }

    /// <summary>Se o deslocamento cai dentro do círculo de raio dado (a borda conta).</summary>
    public static bool IsInside(Vector2 offset, float radius) => offset.LengthSquared() <= radius * radius;

    /// <summary>O deslocamento, trazido até a borda do círculo quando cai fora dele.</summary>
    public static Vector2 ClampToCircle(Vector2 offset, float radius)
    {
        var length = offset.Length();
        if (length <= radius || length == 0f)
        {
            return offset;
        }

        return offset * (radius / length);
    }

    /// <summary>Se o movimento total do mouse, em pixels, já é arrasto (<see cref="DragThreshold"/>).</summary>
    public static bool IsDrag(Vector2 totalPx) => totalPx.Length() >= DragThreshold;
}
