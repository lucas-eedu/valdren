using System.Collections.Generic;
using Godot;
using Valdren.Shared.World;

namespace Valdren.Client;

/// <summary>
/// Destino da caminhada automática no mundo: o contorno de cada área (ou do
/// tile) da etapa atual na zona atual, em cor sólida, desenhado em código,
/// sem arte. Só desenha; quem liga, troca e esconde é a cena principal. Ver
/// <c>docs/tecnico/caminhada-automatica.md</c>.
/// </summary>
public partial class AutoWalkMarker : Node2D
{
    /// <summary>Cor do destino (a mesma do minimapa). PROVISÓRIO: <c>#40e0a0</c>.</summary>
    public static readonly Color DestinationColor = Color.FromHtml("#40e0a0");

    /// <summary>Espessura do contorno, em pixels. PROVISÓRIO: 2.</summary>
    public const float LineWidth = 2f;

    private readonly List<TileBounds> _areas = new();

    /// <summary>Mostra o contorno das áreas dadas; lista vazia esconde.</summary>
    public void SetAreas(IReadOnlyList<TileBounds> areas)
    {
        _areas.Clear();
        _areas.AddRange(areas);
        Visible = _areas.Count > 0;
        QueueRedraw();
    }

    /// <summary>Esconde o contorno.</summary>
    public void HideMarker()
    {
        _areas.Clear();
        Visible = false;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var size = ZoneView.TileSize;
        var half = LineWidth / 2f;
        foreach (var area in _areas)
        {
            var rect = new Rect2(
                (area.MinX * size) + half,
                (area.MinY * size) + half,
                ((area.MaxX - area.MinX + 1) * size) - LineWidth,
                ((area.MaxY - area.MinY + 1) * size) - LineWidth);
            DrawRect(rect, DestinationColor, filled: false, width: LineWidth);
        }
    }
}
