using Godot;
using Valdren.Shared.Skills;
using Valdren.Shared.World;

namespace Valdren.Client;

/// <summary>
/// Mira da skill de área, no mundo: o quadrado do raio (<c>2r+1</c> tiles,
/// Chebyshev, como no servidor) sob o tile do cursor, branco translúcido
/// dentro do alcance e vermelho translúcido fora dele. Só desenha; quem
/// entra e sai da mira é a cena principal. Valores provisórios em
/// <c>docs/design/2026-12-02-valores-provisorios-mestres-e-barra-de-skills.md</c>.
/// </summary>
public partial class AreaAimIndicator : Node2D
{
    /// <summary>Cor dentro do alcance: branco a 30 %. PROVISÓRIO.</summary>
    public static readonly Color InRangeColor = new(1f, 1f, 1f, 0.3f);

    /// <summary>Cor fora do alcance: vermelho a 30 %. PROVISÓRIO.</summary>
    public static readonly Color OutOfRangeColor = new(1f, 0f, 0f, 0.3f);

    private int _radiusTiles;
    private int _rangeTiles;
    private int _casterX;
    private int _casterY;
    private int _tileX;
    private int _tileY;

    /// <summary>Tile sob o cursor na última atualização.</summary>
    public (int X, int Y) Tile => (_tileX, _tileY);

    /// <summary>Liga a mira com o raio e o alcance da skill.</summary>
    public void Begin(int radiusTiles, int rangeTiles)
    {
        _radiusTiles = radiusTiles;
        _rangeTiles = rangeTiles;
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Desliga a mira.</summary>
    public void End()
    {
        Visible = false;
    }

    /// <summary>Atualiza o tile do cursor (pela posição do mouse no mundo) e a posição de quem usa.</summary>
    public void Refresh(int casterX, int casterY)
    {
        if (!Visible)
        {
            return;
        }

        var mouse = GetGlobalMousePosition();
        _tileX = EntityPicking.WorldToTile(mouse.X, ZoneView.TileSize);
        _tileY = EntityPicking.WorldToTile(mouse.Y, ZoneView.TileSize);
        _casterX = casterX;
        _casterY = casterY;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var side = AreaAim.SideTiles(_radiusTiles);
        var color = AreaAim.IsInRange(_casterX, _casterY, _tileX, _tileY, _rangeTiles) ? InRangeColor : OutOfRangeColor;
        var origin = new Vector2((_tileX - _radiusTiles) * ZoneView.TileSize, (_tileY - _radiusTiles) * ZoneView.TileSize);
        DrawRect(new Rect2(origin, new Vector2(side * ZoneView.TileSize, side * ZoneView.TileSize)), color);
    }
}
