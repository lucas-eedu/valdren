namespace Valdren.ZoneGen;

/// <summary>Máscara booleana de um terreno, uma célula por tile.</summary>
public sealed class Mask
{
    private readonly bool[] _cells;

    /// <summary>Cria a máscara vazia.</summary>
    public Mask(int width, int height)
    {
        Width = width;
        Height = height;
        _cells = new bool[width * height];
    }

    /// <summary>Largura, em tiles.</summary>
    public int Width { get; }

    /// <summary>Altura, em tiles.</summary>
    public int Height { get; }

    /// <summary>Valor da célula; fora do mapa é <c>false</c>.</summary>
    public bool this[int x, int y]
    {
        get => Inside(x, y) && _cells[(y * Width) + x];
        set
        {
            if (Inside(x, y))
            {
                _cells[(y * Width) + x] = value;
            }
        }
    }

    /// <summary>Diz se a coordenada está dentro do mapa.</summary>
    public bool Inside(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    /// <summary>Valor para a regra de transição: fora do mapa conta como dentro do terreno.</summary>
    public bool InOrOutside(int x, int y) => !Inside(x, y) || _cells[(y * Width) + x];

    /// <summary>Quantas células estão marcadas.</summary>
    public int Count() => _cells.Count(c => c);

    /// <summary>Cópia da máscara.</summary>
    public Mask Clone()
    {
        var copy = new Mask(Width, Height);
        Array.Copy(_cells, copy._cells, _cells.Length);
        return copy;
    }

    /// <summary>Células marcadas nesta máscara e não na outra.</summary>
    public Mask Except(Mask other)
    {
        var result = Clone();
        for (var i = 0; i < _cells.Length; i++)
        {
            result._cells[i] = _cells[i] && !other._cells[i];
        }

        return result;
    }

    /// <summary>Marca as células da outra máscara também.</summary>
    public void UnionWith(Mask other)
    {
        for (var i = 0; i < _cells.Length; i++)
        {
            _cells[i] |= other._cells[i];
        }
    }

    /// <summary>Dilatação por vizinhança de 8 (Chebyshev) com o raio dado.</summary>
    public Mask Dilate(int radius)
    {
        var result = new Mask(Width, Height);
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                if (!this[x, y])
                {
                    continue;
                }

                for (var dy = -radius; dy <= radius; dy++)
                {
                    for (var dx = -radius; dx <= radius; dx++)
                    {
                        result[x + dx, y + dy] = true;
                    }
                }
            }
        }

        return result;
    }
}

/// <summary>
/// Regra de transição dos blocos LPC (<c>docs/arte/tileset-terreno.md</c>):
/// papel de cada célula pelos 8 vizinhos, regularização das máscaras e escolha
/// do tile.
/// </summary>
public static class Transitions
{
    /// <summary>
    /// Papel da célula (x, y), que precisa estar no terreno. Fora do mapa
    /// conta como dentro. Devolve <see cref="TileRole.None"/> quando o bloco
    /// não tem peça para o padrão: faixa de 1 tile, lados opostos faltando,
    /// mais de uma diagonal faltando com os quatro lados cheios, ou um canto
    /// ou borda cujo lado de dentro não está cheio (o terreno ficaria com
    /// menos de 2 tiles de largura ali).
    /// </summary>
    public static TileRole RoleOf(Mask mask, int x, int y)
    {
        var n = mask.InOrOutside(x, y - 1);
        var s = mask.InOrOutside(x, y + 1);
        var w = mask.InOrOutside(x - 1, y);
        var e = mask.InOrOutside(x + 1, y);
        var nw = mask.InOrOutside(x - 1, y - 1);
        var ne = mask.InOrOutside(x + 1, y - 1);
        var sw = mask.InOrOutside(x - 1, y + 1);
        var se = mask.InOrOutside(x + 1, y + 1);

        if ((!n && !s) || (!w && !e))
        {
            return TileRole.None;
        }

        if (!n && !w)
        {
            return se ? TileRole.CornerTopLeft : TileRole.None;
        }

        if (!n && !e)
        {
            return sw ? TileRole.CornerTopRight : TileRole.None;
        }

        if (!s && !w)
        {
            return ne ? TileRole.CornerBottomLeft : TileRole.None;
        }

        if (!s && !e)
        {
            return nw ? TileRole.CornerBottomRight : TileRole.None;
        }

        if (!n)
        {
            return sw && se ? TileRole.EdgeTop : TileRole.None;
        }

        if (!s)
        {
            return nw && ne ? TileRole.EdgeBottom : TileRole.None;
        }

        if (!w)
        {
            return ne && se ? TileRole.EdgeLeft : TileRole.None;
        }

        if (!e)
        {
            return nw && sw ? TileRole.EdgeRight : TileRole.None;
        }

        var missing = (nw ? 0 : 1) + (ne ? 0 : 1) + (sw ? 0 : 1) + (se ? 0 : 1);
        if (missing == 0)
        {
            return TileRole.Center;
        }

        if (missing > 1)
        {
            return TileRole.None;
        }

        if (!nw)
        {
            return TileRole.InnerMissingTopLeft;
        }

        if (!ne)
        {
            return TileRole.InnerMissingTopRight;
        }

        return !sw ? TileRole.InnerMissingBottomLeft : TileRole.InnerMissingBottomRight;
    }

    /// <summary>
    /// Papel da peça do bloco <c>grama</c> que recorta por cima de um piso
    /// vizinho (regra da Vila feita à mão, <c>tools/arte/compor-vila-de-tharn.mjs</c>):
    /// <paramref name="other"/> diz se a célula é do piso. Primeiro os cantos
    /// (dois lados), depois as bordas (um lado), depois os internos (só a
    /// diagonal). Sem piso em volta, <see cref="TileRole.None"/>.
    /// </summary>
    public static TileRole GrassOverRole(Func<int, int, bool> other, int x, int y)
    {
        var n = other(x, y - 1);
        var s = other(x, y + 1);
        var w = other(x - 1, y);
        var e = other(x + 1, y);
        if (n && w)
        {
            return TileRole.CornerTopLeft;
        }

        if (n && e)
        {
            return TileRole.CornerTopRight;
        }

        if (s && w)
        {
            return TileRole.CornerBottomLeft;
        }

        if (s && e)
        {
            return TileRole.CornerBottomRight;
        }

        if (n)
        {
            return TileRole.EdgeTop;
        }

        if (s)
        {
            return TileRole.EdgeBottom;
        }

        if (w)
        {
            return TileRole.EdgeLeft;
        }

        if (e)
        {
            return TileRole.EdgeRight;
        }

        if (other(x - 1, y - 1))
        {
            return TileRole.InnerMissingTopLeft;
        }

        if (other(x + 1, y - 1))
        {
            return TileRole.InnerMissingTopRight;
        }

        if (other(x - 1, y + 1))
        {
            return TileRole.InnerMissingBottomLeft;
        }

        return other(x + 1, y + 1) ? TileRole.InnerMissingBottomRight : TileRole.None;
    }

    /// <summary>
    /// Remove, repetidamente, as células sem peça válida até estabilizar.
    /// Altera a própria máscara e a devolve.
    /// </summary>
    public static Mask Regularize(Mask mask)
    {
        var changed = true;
        var remove = new List<(int X, int Y)>();
        while (changed)
        {
            remove.Clear();
            for (var y = 0; y < mask.Height; y++)
            {
                for (var x = 0; x < mask.Width; x++)
                {
                    if (mask[x, y] && RoleOf(mask, x, y) == TileRole.None)
                    {
                        remove.Add((x, y));
                    }
                }
            }

            foreach (var (x, y) in remove)
            {
                mask[x, y] = false;
            }

            changed = remove.Count > 0;
        }

        return mask;
    }

    /// <summary>
    /// Id local do tile da célula: a peça do papel; no miolo, uma das
    /// variações escolhida por hash da célula com a semente, quando o bloco
    /// tem variações diferentes do miolo.
    /// </summary>
    public static int TileFor(TerrainBlock block, TileRole role, int x, int y, ulong seed, ulong channel)
    {
        if (role == TileRole.None)
        {
            throw new ArgumentException("A célula não tem peça válida.", nameof(role));
        }

        if (role != TileRole.Center || !block.HasRealVariations)
        {
            return block.Roles[role];
        }

        var pick = (int)(Noise.Hash(x, y, seed, channel) % (ulong)(block.Variations.Count + 1));
        return pick == 0 ? block.Roles[TileRole.Center] : block.Variations[pick - 1];
    }

    /// <summary>Pinta a máscara (já regularizada) na camada, em ids locais + 1 (GID com firstgid 1).</summary>
    public static void Paint(Mask mask, TerrainBlock block, uint[] layer, ulong seed, ulong channel)
    {
        for (var y = 0; y < mask.Height; y++)
        {
            for (var x = 0; x < mask.Width; x++)
            {
                if (!mask[x, y])
                {
                    continue;
                }

                var role = RoleOf(mask, x, y);
                layer[(y * mask.Width) + x] = (uint)TileFor(block, role, x, y, seed, channel) + 1;
            }
        }
    }
}
