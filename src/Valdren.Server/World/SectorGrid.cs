namespace Valdren.Server.World;

/// <summary>
/// Divisão de uma zona em setores quadrados de tiles, para a área de
/// interesse: cada entidade enxerga as entidades do próprio setor e dos 8
/// setores vizinhos (3×3), recortados na borda da zona.
/// </summary>
/// <remarks>
/// Não conhece rede nem sessões: só guarda ids de entidade por setor. Um tile
/// (x, y) pertence ao setor (<c>x / SectorSize</c>, <c>y / SectorSize</c>).
/// Zona cujo tamanho não é múltiplo do setor tem o último setor (de cada eixo)
/// parcial. Uso exclusivo da thread do ciclo, sem trava.
/// </remarks>
public sealed class SectorGrid
{
    private readonly int _width;
    private readonly int _height;
    private readonly int _sectorSize;
    private readonly int _sectorsX;
    private readonly int _sectorsY;

    // Ids por setor, na ordem de chegada; índice = sy * _sectorsX + sx.
    private readonly List<int>[] _cells;
    private readonly Dictionary<int, int> _cellOf = new();

    /// <summary>Cria a divisão em setores.</summary>
    /// <param name="width">Largura da zona, em tiles.</param>
    /// <param name="height">Altura da zona, em tiles.</param>
    /// <param name="sectorSize">Lado do setor, em tiles.</param>
    /// <exception cref="ArgumentOutOfRangeException">Algum valor menor ou igual a zero.</exception>
    public SectorGrid(int width, int height, int sectorSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sectorSize);

        _width = width;
        _height = height;
        _sectorSize = sectorSize;
        _sectorsX = (width + sectorSize - 1) / sectorSize;
        _sectorsY = (height + sectorSize - 1) / sectorSize;
        _cells = new List<int>[_sectorsX * _sectorsY];
        for (var i = 0; i < _cells.Length; i++)
        {
            _cells[i] = [];
        }
    }

    /// <summary>Lado do setor, em tiles.</summary>
    public int SectorSize => _sectorSize;

    /// <summary>Quantidade de setores na horizontal (o último pode ser parcial).</summary>
    public int SectorsX => _sectorsX;

    /// <summary>Quantidade de setores na vertical (o último pode ser parcial).</summary>
    public int SectorsY => _sectorsY;

    /// <summary>Quantidade de entidades registradas.</summary>
    public int Count => _cellOf.Count;

    /// <summary>Diz se a entidade está registrada em algum setor.</summary>
    public bool Contains(int entityId) => _cellOf.ContainsKey(entityId);

    /// <summary>Setor do tile.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Tile fora da zona.</exception>
    public (int X, int Y) SectorOf(int x, int y)
    {
        EnsureInside(x, y);
        return (x / _sectorSize, y / _sectorSize);
    }

    /// <summary>Lê o setor em que a entidade está registrada.</summary>
    /// <returns><c>false</c> se a entidade não está registrada.</returns>
    public bool TryGetSector(int entityId, out (int X, int Y) sector)
    {
        if (_cellOf.TryGetValue(entityId, out var cell))
        {
            sector = (cell % _sectorsX, cell / _sectorsX);
            return true;
        }

        sector = default;
        return false;
    }

    /// <summary>Registra a entidade no setor do tile.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Tile fora da zona.</exception>
    /// <exception cref="InvalidOperationException">A entidade já está registrada.</exception>
    public void Add(int entityId, int x, int y)
    {
        var cell = CellOf(x, y);
        if (!_cellOf.TryAdd(entityId, cell))
        {
            throw new InvalidOperationException($"A entidade {entityId} já está num setor.");
        }

        _cells[cell].Add(entityId);
    }

    /// <summary>Tira a entidade do setor dela.</summary>
    /// <returns><c>false</c> se a entidade não estava registrada.</returns>
    public bool Remove(int entityId)
    {
        if (!_cellOf.Remove(entityId, out var cell))
        {
            return false;
        }

        _cells[cell].Remove(entityId);
        return true;
    }

    /// <summary>Atualiza o setor da entidade para o tile novo.</summary>
    /// <returns><c>true</c> se o setor mudou.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Tile fora da zona.</exception>
    /// <exception cref="InvalidOperationException">A entidade não está registrada.</exception>
    public bool Move(int entityId, int newX, int newY)
    {
        var cell = CellOf(newX, newY);
        if (!_cellOf.TryGetValue(entityId, out var current))
        {
            throw new InvalidOperationException($"A entidade {entityId} não está em nenhum setor.");
        }

        if (current == cell)
        {
            return false;
        }

        _cells[current].Remove(entityId);
        _cells[cell].Add(entityId);
        _cellOf[entityId] = cell;
        return true;
    }

    /// <summary>
    /// Diz se os dois tiles estão em setores a no máximo 1 de distância em X
    /// e em Y (o mesmo setor ou um dos 8 vizinhos). A relação é simétrica.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Algum tile fora da zona.</exception>
    public bool IsInRange(int x1, int y1, int x2, int y2)
    {
        var (sx1, sy1) = SectorOf(x1, y1);
        var (sx2, sy2) = SectorOf(x2, y2);
        return Math.Abs(sx1 - sx2) <= 1 && Math.Abs(sy1 - sy2) <= 1;
    }

    /// <summary>
    /// Setores no alcance do tile: o dele e os vizinhos que existem (canto: 4,
    /// borda: 6, meio: 9), da esquerda para a direita e de cima para baixo.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Tile fora da zona.</exception>
    public IEnumerable<(int X, int Y)> SectorsInRange(int x, int y)
    {
        var (sx, sy) = SectorOf(x, y);
        return Iterate(sx, sy);

        IEnumerable<(int X, int Y)> Iterate(int cx, int cy)
        {
            for (var ny = Math.Max(0, cy - 1); ny <= Math.Min(_sectorsY - 1, cy + 1); ny++)
            {
                for (var nx = Math.Max(0, cx - 1); nx <= Math.Min(_sectorsX - 1, cx + 1); nx++)
                {
                    yield return (nx, ny);
                }
            }
        }
    }

    /// <summary>
    /// Ids das entidades no alcance do tile (setor dele e vizinhos), setor a
    /// setor na ordem de <see cref="SectorsInRange"/> e, dentro do setor, na
    /// ordem de chegada.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Tile fora da zona.</exception>
    public IEnumerable<int> EntitiesInRange(int x, int y)
    {
        var sectors = SectorsInRange(x, y).ToArray();
        return Iterate(sectors);

        IEnumerable<int> Iterate((int X, int Y)[] list)
        {
            foreach (var (sx, sy) in list)
            {
                foreach (var id in _cells[(sy * _sectorsX) + sx])
                {
                    yield return id;
                }
            }
        }
    }

    /// <summary>Tira todas as entidades de todos os setores.</summary>
    public void Clear()
    {
        foreach (var cell in _cells)
        {
            cell.Clear();
        }

        _cellOf.Clear();
    }

    private int CellOf(int x, int y)
    {
        var (sx, sy) = SectorOf(x, y);
        return (sy * _sectorsX) + sx;
    }

    private void EnsureInside(int x, int y)
    {
        if (x < 0 || x >= _width)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x, $"A coluna precisa estar entre 0 e {_width - 1}.");
        }

        if (y < 0 || y >= _height)
        {
            throw new ArgumentOutOfRangeException(nameof(y), y, $"A fileira precisa estar entre 0 e {_height - 1}.");
        }
    }
}
