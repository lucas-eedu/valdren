namespace Valdren.Shared.World;

/// <summary>
/// Linha de visão entre dois tiles sobre a grade de bloqueio da zona. Usada
/// pelo servidor para validar o ataque e, depois, pelo cliente para mostrar
/// se o alvo está à vista. Classe pura, só com inteiros.
/// </summary>
/// <remarks>
/// Regras (ver <c>docs/tecnico/combate.md</c>):
/// <list type="bullet">
/// <item>A linha é traçada pelo algoritmo de Bresenham entre os centros dos tiles.</item>
/// <item>Os tiles de origem e de destino não são conferidos: quem está num
/// tile bloqueado (ou mira num) ainda pode ver e ser visto.</item>
/// <item>Mesmo tile: sempre tem linha de visão.</item>
/// <item>Cada tile intermediário bloqueado (inclusive fora da grade) corta a visão.</item>
/// <item>Canto raspado: num passo diagonal da linha (x e y mudam juntos), a
/// visão é cortada só se os <b>dois</b> vizinhos ortogonais daquele passo
/// estiverem bloqueados. Uma parede de um lado só não corta; duas paredes
/// encostadas pela quina cortam.</item>
/// <item>Simetria: a linha é sempre traçada do ponto de menor (y, x) para o de
/// maior, então A vê B se e só se B vê A.</item>
/// </list>
/// </remarks>
public static class LineOfSight
{
    /// <summary>Diz se há linha de visão entre os dois tiles.</summary>
    /// <param name="grid">Grade de bloqueio.</param>
    /// <param name="fromX">Coluna de um dos tiles.</param>
    /// <param name="fromY">Fileira de um dos tiles.</param>
    /// <param name="toX">Coluna do outro tile.</param>
    /// <param name="toY">Fileira do outro tile.</param>
    public static bool HasLineOfSight(ZoneGrid grid, int fromX, int fromY, int toX, int toY)
    {
        ArgumentNullException.ThrowIfNull(grid);

        if (fromX == toX && fromY == toY)
        {
            return true;
        }

        // Ordem canônica: do menor (y, x) para o maior, para a regra ser simétrica.
        if (toY < fromY || (toY == fromY && toX < fromX))
        {
            (fromX, toX) = (toX, fromX);
            (fromY, toY) = (toY, fromY);
        }

        var dx = Math.Abs(toX - fromX);
        var dy = Math.Abs(toY - fromY);
        var sx = fromX < toX ? 1 : -1;
        var sy = fromY < toY ? 1 : -1;
        var error = dx - dy;

        var x = fromX;
        var y = fromY;
        while (true)
        {
            var doubled = 2 * error;
            var nextX = x;
            var nextY = y;
            if (doubled > -dy)
            {
                error -= dy;
                nextX += sx;
            }

            if (doubled < dx)
            {
                error += dx;
                nextY += sy;
            }

            // Canto raspado: só corta com os dois vizinhos ortogonais do passo bloqueados.
            if (nextX != x && nextY != y && grid.IsBlocked(nextX, y) && grid.IsBlocked(x, nextY))
            {
                return false;
            }

            x = nextX;
            y = nextY;
            if (x == toX && y == toY)
            {
                return true;
            }

            if (grid.IsBlocked(x, y))
            {
                return false;
            }
        }
    }
}
