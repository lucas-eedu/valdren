using System.Numerics;
using Valdren.Shared.Appearance;
using Valdren.Shared.World;

namespace Valdren.Shared.Interface;

/// <summary>
/// Geometria dos marcadores e botões do minimapa redondo (#234). Funções
/// puras, sem Godot; coordenadas de tela, com x para a direita e y para baixo.
/// </summary>
public static class MinimapGeometry
{
    /// <summary>
    /// Os 3 vértices da seta do jogador, centrada em (0, 0), com a ponta na
    /// direção do <paramref name="facing"/>: ponta a meio lado do centro e a
    /// base a meio lado do outro lado.
    /// </summary>
    /// <param name="facing">Direção do boneco.</param>
    /// <param name="size">Lado da seta, em pixels.</param>
    public static Vector2[] Arrow(SpriteFacing facing, float size)
    {
        var h = size / 2f;
        return facing switch
        {
            SpriteFacing.Up => [new(0f, -h), new(h, h), new(-h, h)],
            SpriteFacing.Down => [new(0f, h), new(-h, -h), new(h, -h)],
            SpriteFacing.Left => [new(-h, 0f), new(h, -h), new(h, h)],
            SpriteFacing.Right => [new(h, 0f), new(-h, h), new(-h, -h)],
            _ => [new(0f, h), new(-h, -h), new(h, -h)],
        };
    }

    /// <summary>
    /// Ponto do círculo no ângulo dado (graus a partir do leste, no sentido
    /// anti-horário, como no círculo trigonométrico), em coordenadas de tela
    /// com y para baixo.
    /// </summary>
    public static Vector2 PointOnCircle(double angleDegrees, float radius)
    {
        var radians = angleDegrees * Math.PI / 180.0;
        return new Vector2((float)(Math.Cos(radians) * radius), (float)(-Math.Sin(radians) * radius));
    }

    /// <summary>
    /// Centro (em tiles, com fração) da área mais próxima do jogador; empate
    /// fica com a primeira da lista. <c>null</c> sem área.
    /// </summary>
    /// <param name="areas">Áreas do objetivo na zona atual.</param>
    /// <param name="playerTile">Posição do jogador, em tiles com fração.</param>
    public static Vector2? NearestAreaCenter(IReadOnlyList<TileBounds> areas, Vector2 playerTile)
    {
        ArgumentNullException.ThrowIfNull(areas);
        Vector2? best = null;
        var bestDistance = float.MaxValue;
        foreach (var area in areas)
        {
            var center = AreaCenter(area);
            var distance = Vector2.DistanceSquared(center, playerTile);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = center;
            }
        }

        return best;
    }

    /// <summary>Centro da área em tiles com fração (o meio dos tiles das bordas).</summary>
    public static Vector2 AreaCenter(TileBounds area) =>
        new((area.MinX + area.MaxX + 1) / 2f, (area.MinY + area.MaxY + 1) / 2f);
}
