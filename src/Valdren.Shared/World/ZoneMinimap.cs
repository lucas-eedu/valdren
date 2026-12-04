namespace Valdren.Shared.World;

/// <summary>
/// Classificação dos tiles de uma zona para o minimapa: livre, bloqueado ou
/// saída, em ordem de fileiras (índice <c>y * Width + x</c>).
/// </summary>
public sealed class ZoneMinimap
{
    private readonly MinimapCell[] _cells;

    private ZoneMinimap(int width, int height, MinimapCell[] cells)
    {
        Width = width;
        Height = height;
        _cells = cells;
    }

    /// <summary>Largura da zona, em tiles.</summary>
    public int Width { get; }

    /// <summary>Altura da zona, em tiles.</summary>
    public int Height { get; }

    /// <summary>Células em ordem de fileiras (índice <c>y * Width + x</c>).</summary>
    public IReadOnlyList<MinimapCell> Cells => _cells;

    /// <summary>Classe do tile em (x, y); fora dos limites conta como bloqueado.</summary>
    public MinimapCell Get(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return MinimapCell.Blocked;
        }

        return _cells[(y * Width) + x];
    }

    /// <summary>Classifica os tiles de uma zona lida do Tiled.</summary>
    public static ZoneMinimap FromMap(ZoneMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return FromGrid(map.Grid, map.Exits);
    }

    /// <summary>
    /// Classifica os tiles a partir da grade e das saídas: tile dentro do
    /// retângulo de qualquer saída é <see cref="MinimapCell.Exit"/> (mesmo
    /// bloqueado); o resto vem de <see cref="ZoneGrid.IsBlocked"/>. A parte de
    /// uma saída fora da grade é ignorada.
    /// </summary>
    public static ZoneMinimap FromGrid(ZoneGrid grid, IReadOnlyList<ZoneExit> exits)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(exits);

        var width = grid.Width;
        var height = grid.Height;
        var cells = new MinimapCell[width * height];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                cells[(y * width) + x] = grid.IsBlocked(x, y) ? MinimapCell.Blocked : MinimapCell.Free;
            }
        }

        foreach (var exit in exits)
        {
            var startX = Math.Max(exit.X, 0);
            var startY = Math.Max(exit.Y, 0);
            var endX = Math.Min((long)exit.X + exit.Width, width);
            var endY = Math.Min((long)exit.Y + exit.Height, height);

            for (var y = startY; y < endY; y++)
            {
                for (var x = startX; x < endX; x++)
                {
                    cells[(y * width) + x] = MinimapCell.Exit;
                }
            }
        }

        return new ZoneMinimap(width, height, cells);
    }
}
