namespace Valdren.Shared.World;

/// <summary>
/// Grade de tiles de uma zona, com a informação de quais tiles bloqueiam a
/// passagem. Coordenadas em tiles: (0, 0) é o canto superior esquerdo, x cresce
/// para a direita e y para baixo. Fora dos limites conta como bloqueado.
/// </summary>
/// <remarks>
/// As zonas do Tiled são lidas pelo <see cref="TmjZoneReader"/>, que preenche
/// este tipo por <see cref="FromBlocked"/> a partir da camada de colisão. O
/// formato de texto de <see cref="FromRows"/> serve às grades escritas nos
/// testes.
/// </remarks>
public sealed class ZoneGrid
{
    /// <summary>Caractere de tile bloqueado no formato de texto.</summary>
    public const char BlockedChar = '#';

    /// <summary>Caractere de tile livre no formato de texto.</summary>
    public const char FreeChar = '.';

    private readonly bool[] _blocked;

    private ZoneGrid(int width, int height, bool[] blocked)
    {
        Width = width;
        Height = height;
        _blocked = blocked;
    }

    /// <summary>Largura da zona, em tiles.</summary>
    public int Width { get; }

    /// <summary>Altura da zona, em tiles.</summary>
    public int Height { get; }

    /// <summary>
    /// Diz se o tile em (x, y) bloqueia a passagem. Qualquer coordenada fora
    /// dos limites da zona devolve <c>true</c>.
    /// </summary>
    /// <param name="x">Coluna do tile, a partir de 0 na esquerda.</param>
    /// <param name="y">Fileira do tile, a partir de 0 no topo.</param>
    public bool IsBlocked(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return true;
        }

        return _blocked[(y * Width) + x];
    }

    /// <summary>
    /// Cria a grade a partir de largura, altura e um vetor de bloqueio em ordem
    /// de fileiras (índice <c>y * width + x</c>). O vetor é copiado.
    /// </summary>
    /// <param name="width">Largura em tiles, maior que zero.</param>
    /// <param name="height">Altura em tiles, maior que zero.</param>
    /// <param name="blocked">Um valor por tile; <c>true</c> é bloqueado.</param>
    /// <exception cref="ArgumentException">
    /// Dimensões não positivas ou vetor com tamanho diferente de largura vezes altura.
    /// </exception>
    public static ZoneGrid FromBlocked(int width, int height, IReadOnlyList<bool> blocked)
    {
        ArgumentNullException.ThrowIfNull(blocked);

        if (width <= 0 || height <= 0)
        {
            throw new ArgumentException(
                $"A largura e a altura da zona precisam ser maiores que zero (recebido {width}×{height}).",
                nameof(width));
        }

        if ((long)width * height != blocked.Count)
        {
            throw new ArgumentException(
                $"O vetor de bloqueio tem {blocked.Count} valores, mas a zona {width}×{height} precisa de {(long)width * height}.",
                nameof(blocked));
        }

        var copy = new bool[blocked.Count];
        for (var i = 0; i < copy.Length; i++)
        {
            copy[i] = blocked[i];
        }

        return new ZoneGrid(width, height, copy);
    }

    /// <summary>
    /// Cria a grade a partir de fileiras de texto, uma por linha de tiles, em
    /// que <c>#</c> é bloqueado e <c>.</c> é livre.
    /// </summary>
    /// <param name="rows">Fileiras de cima para baixo, todas da mesma largura.</param>
    /// <exception cref="ArgumentException">
    /// Lista vazia, fileira vazia, fileiras de larguras diferentes ou caractere desconhecido.
    /// </exception>
    public static ZoneGrid FromRows(IReadOnlyList<string> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        if (rows.Count == 0)
        {
            throw new ArgumentException("A zona precisa ter pelo menos uma fileira.", nameof(rows));
        }

        var width = rows[0]?.Length ?? 0;
        if (width == 0)
        {
            throw new ArgumentException("A primeira fileira da zona está vazia.", nameof(rows));
        }

        var height = rows.Count;
        var blocked = new bool[width * height];

        for (var y = 0; y < height; y++)
        {
            var row = rows[y];
            if (row is null || row.Length != width)
            {
                throw new ArgumentException(
                    $"A fileira {y} tem largura {row?.Length ?? 0}, mas a zona tem largura {width}; todas as fileiras precisam ter a mesma largura.",
                    nameof(rows));
            }

            for (var x = 0; x < width; x++)
            {
                blocked[(y * width) + x] = row[x] switch
                {
                    BlockedChar => true,
                    FreeChar => false,
                    var c => throw new ArgumentException(
                        $"Caractere desconhecido '{c}' na fileira {y}, coluna {x}; use '{BlockedChar}' para bloqueado e '{FreeChar}' para livre.",
                        nameof(rows)),
                };
            }
        }

        return new ZoneGrid(width, height, blocked);
    }
}
