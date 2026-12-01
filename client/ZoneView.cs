using Godot;
using Valdren.Shared.World;

namespace Valdren.Client;

/// <summary>
/// Desenha a zona de teste com retângulos de cor sólida, um por tile de 32 px.
/// Arte provisória gerada em código, sem nenhum arquivo de imagem; sai quando
/// as zonas do Tiled e a arte entrarem (marco 1).
/// </summary>
public partial class ZoneView : Node2D
{
    /// <summary>Tamanho do tile em pixels (decidido: 32 px).</summary>
    public const int TileSize = 32;

    /// <summary>Cor provisória do tile livre.</summary>
    public static readonly Color FreeColor = new(0.36f, 0.55f, 0.32f);

    /// <summary>Cor provisória do tile bloqueado.</summary>
    public static readonly Color BlockedColor = new(0.30f, 0.27f, 0.25f);

    public override void _Draw()
    {
        var grid = TestZone.Grid;

        for (var y = 0; y < grid.Height; y++)
        {
            for (var x = 0; x < grid.Width; x++)
            {
                var rect = new Rect2(x * TileSize, y * TileSize, TileSize, TileSize);
                DrawRect(rect, grid.IsBlocked(x, y) ? BlockedColor : FreeColor);
            }
        }
    }
}
