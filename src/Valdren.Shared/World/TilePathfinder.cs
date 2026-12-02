namespace Valdren.Shared.World;

/// <summary>Retângulo de tiles, com as bordas incluídas.</summary>
/// <param name="MinX">Menor coluna.</param>
/// <param name="MinY">Menor fileira.</param>
/// <param name="MaxX">Maior coluna.</param>
/// <param name="MaxY">Maior fileira.</param>
public readonly record struct TileBounds(int MinX, int MinY, int MaxX, int MaxY)
{
    /// <summary>
    /// Quadrado de tiles a no máximo <paramref name="radius"/> (Chebyshev) do
    /// tile central.
    /// </summary>
    public static TileBounds Around(int x, int y, int radius) => new(x - radius, y - radius, x + radius, y + radius);

    /// <summary>Diz se o tile está dentro do retângulo.</summary>
    public bool Contains(int x, int y) => x >= MinX && x <= MaxX && y >= MinY && y <= MaxY;
}

/// <summary>
/// Busca de caminho A* em 8 direções sobre a grade da zona, usada pela IA
/// dos monstros. Classe pura, só com inteiros, determinística.
/// </summary>
/// <remarks>
/// Regras (ver <c>docs/tecnico/monstros.md</c>):
/// <list type="bullet">
/// <item>Movimento em 8 direções, como o do jogador: diagonal não corta quina
/// (os dois vizinhos ortogonais do passo precisam ser passáveis).</item>
/// <item>Custo <see cref="StraightCost"/> no passo reto e
/// <see cref="DiagonalCost"/> na diagonal; heurística octil (admissível).</item>
/// <item>Um tile é passável se está livre na grade, dentro da caixa de busca
/// (quando há) e aceito pelo predicado extra (quando há; o servidor o usa
/// para barrar os tiles de saída).</item>
/// <item>A busca para depois de expandir <c>maxExpandedNodes</c> tiles
/// (padrão <see cref="DefaultMaxExpandedNodes"/>) e devolve <c>null</c>: custo
/// previsível por chamada.</item>
/// <item>Desempate: menor custo estimado total, depois menor heurística,
/// depois a ordem de descoberta; os vizinhos são vistos sempre na ordem
/// N, NE, L, SE, S, SO, O, NO. O mesmo pedido dá sempre o mesmo caminho.</item>
/// </list>
/// </remarks>
public static class TilePathfinder
{
    /// <summary>Custo de um passo reto.</summary>
    public const int StraightCost = 10;

    /// <summary>Custo de um passo diagonal (≈ 10 × √2).</summary>
    public const int DiagonalCost = 14;

    /// <summary>
    /// Limite padrão de tiles expandidos por busca. PROVISÓRIO: 1024 (ver
    /// <c>docs/design/2026-12-02-valores-provisorios-monstros.md</c>).
    /// </summary>
    public const int DefaultMaxExpandedNodes = 1024;

    /// <summary>Deslocamentos das 8 direções, na ordem fixa N, NE, L, SE, S, SO, O, NO.</summary>
    public static IReadOnlyList<(int Dx, int Dy)> Directions { get; } =
    [
        (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1),
    ];

    /// <summary>
    /// Diz se o passo de (x, y) para o vizinho (x + dx, y + dy) vale: destino
    /// passável e, na diagonal, os dois vizinhos ortogonais também.
    /// </summary>
    /// <param name="isPassable">Se um tile é passável.</param>
    /// <param name="x">Coluna de origem.</param>
    /// <param name="y">Fileira de origem.</param>
    /// <param name="dx">Deslocamento na coluna (−1, 0 ou 1).</param>
    /// <param name="dy">Deslocamento na fileira (−1, 0 ou 1).</param>
    public static bool CanStep(Func<int, int, bool> isPassable, int x, int y, int dx, int dy)
    {
        ArgumentNullException.ThrowIfNull(isPassable);

        if ((dx == 0 && dy == 0) || !isPassable(x + dx, y + dy))
        {
            return false;
        }

        return dx == 0 || dy == 0 || (isPassable(x + dx, y) && isPassable(x, y + dy));
    }

    /// <summary>Acha um caminho de menor custo entre dois tiles.</summary>
    /// <param name="grid">Grade de bloqueio.</param>
    /// <param name="startX">Coluna de partida (não precisa ser passável).</param>
    /// <param name="startY">Fileira de partida.</param>
    /// <param name="goalX">Coluna de destino.</param>
    /// <param name="goalY">Fileira de destino.</param>
    /// <param name="canEnter">Predicado extra de passagem; nulo aceita todo tile livre.</param>
    /// <param name="bounds">Caixa de busca; nula é a grade inteira.</param>
    /// <param name="maxExpandedNodes">Limite de tiles expandidos (pelo menos 1).</param>
    /// <returns>
    /// Os tiles do caminho, sem o de partida e terminando no destino (lista
    /// vazia se partida e destino são o mesmo tile); <c>null</c> se o destino
    /// não é passável, não há caminho dentro da caixa ou o limite foi atingido.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">Limite menor que 1.</exception>
    public static List<(int X, int Y)>? FindPath(
        ZoneGrid grid,
        int startX,
        int startY,
        int goalX,
        int goalY,
        Func<int, int, bool>? canEnter = null,
        TileBounds? bounds = null,
        int maxExpandedNodes = DefaultMaxExpandedNodes)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxExpandedNodes, 1);

        if (startX == goalX && startY == goalY)
        {
            return [];
        }

        bool IsPassable(int x, int y) =>
            !grid.IsBlocked(x, y)
            && (bounds is not { } box || box.Contains(x, y))
            && (canEnter is null || canEnter(x, y));

        if (!IsPassable(goalX, goalY))
        {
            return null;
        }

        var width = grid.Width;
        int Key(int x, int y) => (y * width) + x;

        var cost = new Dictionary<int, int> { [Key(startX, startY)] = 0 };
        var cameFrom = new Dictionary<int, int>();
        var closed = new HashSet<int>();
        var open = new PriorityQueue<(int X, int Y), (int F, int H, long Order)>();
        long order = 0;
        var startH = Heuristic(startX, startY, goalX, goalY);
        open.Enqueue((startX, startY), (startH, startH, order++));
        var expanded = 0;

        while (open.TryDequeue(out var current, out _))
        {
            var currentKey = Key(current.X, current.Y);
            if (!closed.Add(currentKey))
            {
                continue;
            }

            if (current.X == goalX && current.Y == goalY)
            {
                return Rebuild(cameFrom, currentKey, Key(startX, startY), width);
            }

            if (++expanded > maxExpandedNodes)
            {
                return null;
            }

            var currentCost = cost[currentKey];
            foreach (var (dx, dy) in Directions)
            {
                if (!CanStep(IsPassable, current.X, current.Y, dx, dy))
                {
                    continue;
                }

                var nx = current.X + dx;
                var ny = current.Y + dy;
                var nextKey = Key(nx, ny);
                if (closed.Contains(nextKey))
                {
                    continue;
                }

                var nextCost = currentCost + (dx != 0 && dy != 0 ? DiagonalCost : StraightCost);
                if (cost.TryGetValue(nextKey, out var known) && known <= nextCost)
                {
                    continue;
                }

                cost[nextKey] = nextCost;
                cameFrom[nextKey] = currentKey;
                var h = Heuristic(nx, ny, goalX, goalY);
                open.Enqueue((nx, ny), (nextCost + h, h, order++));
            }
        }

        return null;
    }

    /// <summary>Heurística octil: custo do caminho sem obstáculos.</summary>
    public static int Heuristic(int x, int y, int goalX, int goalY)
    {
        var dx = Math.Abs(goalX - x);
        var dy = Math.Abs(goalY - y);
        return (StraightCost * Math.Max(dx, dy)) + ((DiagonalCost - StraightCost) * Math.Min(dx, dy));
    }

    private static List<(int X, int Y)> Rebuild(Dictionary<int, int> cameFrom, int goalKey, int startKey, int width)
    {
        var path = new List<(int X, int Y)>();
        var key = goalKey;
        while (key != startKey)
        {
            path.Add((key % width, key / width));
            key = cameFrom[key];
        }

        path.Reverse();
        return path;
    }
}
