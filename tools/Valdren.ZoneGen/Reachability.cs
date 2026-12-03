namespace Valdren.ZoneGen;

/// <summary>
/// Alcance na grade combinada, com vizinhança de 4 (mais rígida que o
/// movimento em 8 direções), e o caminho de menor número de células
/// bloqueadas para abrir uma passagem.
/// </summary>
public static class Reachability
{
    private static readonly (int Dx, int Dy)[] Steps = { (0, -1), (1, 0), (0, 1), (-1, 0) };

    /// <summary>
    /// Busca em largura a partir das origens livres. Devolve a máscara das
    /// células alcançadas.
    /// </summary>
    /// <param name="blocked">Grade combinada; <c>true</c> é bloqueado.</param>
    /// <param name="sources">Células de origem; as bloqueadas são ignoradas.</param>
    public static Mask Flood(Mask blocked, IEnumerable<(int X, int Y)> sources)
    {
        var reached = new Mask(blocked.Width, blocked.Height);
        var queue = new Queue<(int X, int Y)>();
        foreach (var (x, y) in sources)
        {
            if (blocked.Inside(x, y) && !blocked[x, y] && !reached[x, y])
            {
                reached[x, y] = true;
                queue.Enqueue((x, y));
            }
        }

        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            foreach (var (dx, dy) in Steps)
            {
                var nx = x + dx;
                var ny = y + dy;
                if (blocked.Inside(nx, ny) && !blocked[nx, ny] && !reached[nx, ny])
                {
                    reached[nx, ny] = true;
                    queue.Enqueue((nx, ny));
                }
            }
        }

        return reached;
    }

    /// <summary>
    /// Caminho (vizinhança de 4) das células alcançadas até o alvo mais
    /// próximo de <paramref name="targets"/>, passando pelo menor número de
    /// células bloqueadas (Dijkstra) e, no empate, pelo caminho mais curto,
    /// para a passagem ficar onde a travessia é mais direta. Devolve as
    /// células do caminho, da origem ao alvo, ou lista vazia se não há
    /// caminho dentro do mapa.
    /// </summary>
    /// <param name="blocked">Grade combinada; cada célula bloqueada custa caro.</param>
    /// <param name="reached">Células de partida (já alcançadas).</param>
    /// <param name="targets">Alvos.</param>
    /// <param name="impassable">Células que o caminho nunca atravessa (opcional).</param>
    public static IReadOnlyList<(int X, int Y)> CheapestPath(Mask blocked, Mask reached, IReadOnlyList<(int X, int Y)> targets, Mask? impassable = null)
    {
        // Uma célula bloqueada custa mais que qualquer caminho livre no mapa.
        const long BlockedCost = 1L << 32;
        var width = blocked.Width;
        var height = blocked.Height;
        var cost = new long[width * height];
        Array.Fill(cost, long.MaxValue);
        var previous = new int[width * height];
        Array.Fill(previous, -1);
        var queue = new PriorityQueue<int, long>();

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (reached[x, y])
                {
                    cost[(y * width) + x] = 0;
                    queue.Enqueue((y * width) + x, 0);
                }
            }
        }

        var isTarget = new Mask(width, height);
        foreach (var (x, y) in targets)
        {
            isTarget[x, y] = true;
        }

        var found = -1;
        while (queue.TryDequeue(out var index, out var priority))
        {
            if (priority > cost[index])
            {
                continue;
            }

            var x = index % width;
            var y = index / width;
            if (isTarget[x, y])
            {
                found = index;
                break;
            }

            foreach (var (dx, dy) in Steps)
            {
                var nx = x + dx;
                var ny = y + dy;
                if (!blocked.Inside(nx, ny) || (impassable is not null && impassable[nx, ny]))
                {
                    continue;
                }

                var next = (ny * width) + nx;
                var step = blocked[nx, ny] ? BlockedCost : 1;
                if (cost[index] + step < cost[next])
                {
                    cost[next] = cost[index] + step;
                    previous[next] = index;
                    queue.Enqueue(next, cost[next]);
                }
            }
        }

        if (found < 0)
        {
            return Array.Empty<(int, int)>();
        }

        var path = new List<(int X, int Y)>();
        for (var at = found; at >= 0; at = previous[at])
        {
            path.Add((at % width, at / width));
        }

        path.Reverse();
        return path;
    }
}
