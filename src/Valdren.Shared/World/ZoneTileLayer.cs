namespace Valdren.Shared.World;

/// <summary>
/// Camada de tiles desenhável de uma zona (<c>chao</c> ou <c>decoracao</c>),
/// com os GIDs do Tiled como foram lidos, incluindo os bits de espelhamento.
/// GID 0 é célula vazia. Coordenadas em tiles, origem no canto superior esquerdo.
/// </summary>
/// <remarks>
/// Os GIDs ficam num vetor interno copiado na criação; só se leem por
/// <see cref="GetGid"/>, sem expor nada mutável.
/// </remarks>
public sealed class ZoneTileLayer
{
    private readonly uint[] _gids;

    private ZoneTileLayer(int width, int height, uint[] gids)
    {
        Width = width;
        Height = height;
        _gids = gids;
    }

    /// <summary>Largura da camada, em tiles.</summary>
    public int Width { get; }

    /// <summary>Altura da camada, em tiles.</summary>
    public int Height { get; }

    /// <summary>GID do tile em (x, y), como está no arquivo (com os bits de espelhamento).</summary>
    /// <param name="x">Coluna do tile, a partir de 0 na esquerda.</param>
    /// <param name="y">Fileira do tile, a partir de 0 no topo.</param>
    /// <exception cref="ArgumentOutOfRangeException">Coordenada fora da camada.</exception>
    public uint GetGid(int x, int y)
    {
        if (x < 0 || x >= Width)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x, $"A coluna precisa estar entre 0 e {Width - 1}.");
        }

        if (y < 0 || y >= Height)
        {
            throw new ArgumentOutOfRangeException(nameof(y), y, $"A fileira precisa estar entre 0 e {Height - 1}.");
        }

        return _gids[(y * Width) + x];
    }

    /// <summary>
    /// Cria a camada a partir de largura, altura e GIDs em ordem de fileiras
    /// (índice <c>y * width + x</c>). O vetor é copiado.
    /// </summary>
    /// <param name="width">Largura em tiles, maior que zero.</param>
    /// <param name="height">Altura em tiles, maior que zero.</param>
    /// <param name="gids">Um GID por tile.</param>
    /// <exception cref="ArgumentException">
    /// Dimensões não positivas ou vetor com tamanho diferente de largura vezes altura.
    /// </exception>
    public static ZoneTileLayer FromGids(int width, int height, IReadOnlyList<uint> gids)
    {
        ArgumentNullException.ThrowIfNull(gids);

        if (width <= 0 || height <= 0)
        {
            throw new ArgumentException(
                $"A largura e a altura da camada precisam ser maiores que zero (recebido {width}×{height}).",
                nameof(width));
        }

        if ((long)width * height != gids.Count)
        {
            throw new ArgumentException(
                $"A camada tem {gids.Count} GIDs, mas {width}×{height} precisa de {(long)width * height}.",
                nameof(gids));
        }

        var copy = new uint[gids.Count];
        for (var i = 0; i < copy.Length; i++)
        {
            copy[i] = gids[i];
        }

        return new ZoneTileLayer(width, height, copy);
    }
}
