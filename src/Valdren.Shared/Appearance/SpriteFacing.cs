using Valdren.Shared.Messages;

namespace Valdren.Shared.Appearance;

/// <summary>
/// Direção desenhada do boneco. O valor é a linha da folha LPC (cima, esquerda,
/// baixo, direita); folhas de uma linha só (a <c>hurt</c>) usam sempre a linha 0.
/// </summary>
public enum SpriteFacing
{
    /// <summary>Para cima (linha 0).</summary>
    Up = 0,

    /// <summary>Para a esquerda (linha 1).</summary>
    Left = 1,

    /// <summary>Para baixo (linha 2).</summary>
    Down = 2,

    /// <summary>Para a direita (linha 3).</summary>
    Right = 3,
}

/// <summary>
/// Regra das 8 direções do movimento para as 4 do boneco: na diagonal ganha a
/// horizontal (<c>|dx| &gt;= |dy|</c> vai para esquerda ou direita), como está em
/// <c>docs/arte/licencas.md</c> e <c>docs/tecnico/boneco-em-camadas.md</c>.
/// </summary>
public static class SpriteFacingRules
{
    /// <summary>
    /// Direção pelo deslocamento (x para a direita, y para baixo). Deslocamento
    /// zero mantém a direção atual; <c>|dx| &gt;= |dy|</c> dá esquerda ou
    /// direita pelo sinal de <paramref name="dx"/>; senão cima (<c>dy &lt; 0</c>) ou baixo.
    /// </summary>
    /// <param name="dx">Deslocamento horizontal.</param>
    /// <param name="dy">Deslocamento vertical (positivo para baixo).</param>
    /// <param name="current">Direção atual, mantida com deslocamento zero.</param>
    public static SpriteFacing FromDelta(double dx, double dy, SpriteFacing current)
    {
        if (dx == 0 && dy == 0)
        {
            return current;
        }

        if (Math.Abs(dx) >= Math.Abs(dy))
        {
            return dx < 0 ? SpriteFacing.Left : SpriteFacing.Right;
        }

        return dy < 0 ? SpriteFacing.Up : SpriteFacing.Down;
    }

    /// <summary>
    /// Direção de uma das 8 direções do movimento, com a mesma regra de
    /// <see cref="FromDelta"/>; <see cref="Direction.None"/> mantém a atual.
    /// </summary>
    /// <param name="direction">Direção do movimento.</param>
    /// <param name="current">Direção atual.</param>
    public static SpriteFacing FromDirection(Direction direction, SpriteFacing current) => direction switch
    {
        Direction.North => FromDelta(0, -1, current),
        Direction.NorthEast => FromDelta(1, -1, current),
        Direction.East => FromDelta(1, 0, current),
        Direction.SouthEast => FromDelta(1, 1, current),
        Direction.South => FromDelta(0, 1, current),
        Direction.SouthWest => FromDelta(-1, 1, current),
        Direction.West => FromDelta(-1, 0, current),
        Direction.NorthWest => FromDelta(-1, -1, current),
        _ => current,
    };

    /// <summary>
    /// Direção para um NPC num dos 4 tiles ortogonais vizinhos, usada na
    /// entrada no mundo enquanto o personagem não se mexeu (ver
    /// <c>docs/tecnico/personagens.md</c>; decidido por delegação, 2026-12-03,
    /// a revisar). Com mais de um vizinho, a prioridade segue a ordem em que o
    /// servidor escolhe o tile de nascimento: NPC ao norte (o jogador nasce ao
    /// sul dele), depois a oeste, a leste e ao sul. Diagonal ou mais longe não
    /// conta; sem vizinho, mantém <paramref name="current"/>.
    /// </summary>
    /// <param name="selfX">Coluna do personagem.</param>
    /// <param name="selfY">Fileira do personagem (cresce para baixo).</param>
    /// <param name="npcTiles">Tiles dos NPCs.</param>
    /// <param name="current">Direção atual, mantida sem NPC vizinho.</param>
    public static SpriteFacing TowardAdjacent(
        int selfX, int selfY, IEnumerable<(int X, int Y)> npcTiles, SpriteFacing current)
    {
        ArgumentNullException.ThrowIfNull(npcTiles);

        bool north = false, west = false, east = false, south = false;
        foreach (var (x, y) in npcTiles)
        {
            if (x == selfX && y == selfY - 1)
            {
                north = true;
            }
            else if (x == selfX - 1 && y == selfY)
            {
                west = true;
            }
            else if (x == selfX + 1 && y == selfY)
            {
                east = true;
            }
            else if (x == selfX && y == selfY + 1)
            {
                south = true;
            }
        }

        return north ? SpriteFacing.Up
            : west ? SpriteFacing.Left
            : east ? SpriteFacing.Right
            : south ? SpriteFacing.Down
            : current;
    }
}
