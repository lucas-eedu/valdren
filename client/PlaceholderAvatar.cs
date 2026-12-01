using Godot;
using Valdren.Shared.World;

namespace Valdren.Client;

/// <summary>
/// Boneco provisório: um círculo de cor sólida, menor que o tile, posicionado
/// no ponto de entrada da zona de teste. Desenhado em código, sem nenhum
/// arquivo de imagem; sai quando a arte dos personagens entrar.
/// </summary>
public partial class PlaceholderAvatar : Node2D
{
    /// <summary>Cor provisória do boneco.</summary>
    public static readonly Color AvatarColor = new(0.85f, 0.25f, 0.20f);

    /// <summary>Raio do círculo em pixels, menor que meio tile.</summary>
    public const float Radius = ZoneView.TileSize * 0.375f;

    public override void _Ready()
    {
        // O nó fica no centro do tile de entrada; o desenho é centrado na origem.
        Position = new Vector2(
            (TestZone.EntryX * ZoneView.TileSize) + (ZoneView.TileSize / 2f),
            (TestZone.EntryY * ZoneView.TileSize) + (ZoneView.TileSize / 2f));
    }

    public override void _Draw()
    {
        DrawCircle(Vector2.Zero, Radius, AvatarColor);
    }
}
