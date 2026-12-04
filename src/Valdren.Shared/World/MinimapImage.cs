namespace Valdren.Shared.World;

/// <summary>
/// Imagem do minimapa detalhado (#234), em RGBA empacotado (<c>0xRRGGBBAA</c>),
/// em ordem de fileiras (índice <c>y * Width + x</c>).
/// </summary>
public sealed class MinimapImage
{
    /// <summary>Cria a imagem com os pixels dados.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Largura ou altura menor que 1.</exception>
    /// <exception cref="ArgumentException">Quantidade de pixels diferente de largura × altura.</exception>
    public MinimapImage(int width, int height, uint[] pixels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentNullException.ThrowIfNull(pixels);
        if (pixels.Length != width * height)
        {
            throw new ArgumentException(
                $"A imagem de {width}×{height} precisa de {width * height} pixels (recebido {pixels.Length}).", nameof(pixels));
        }

        Width = width;
        Height = height;
        Pixels = pixels;
    }

    /// <summary>Largura, em pixels.</summary>
    public int Width { get; }

    /// <summary>Altura, em pixels.</summary>
    public int Height { get; }

    /// <summary>Pixels em RGBA empacotado, em ordem de fileiras.</summary>
    public uint[] Pixels { get; }

    /// <summary>Pixel em (x, y).</summary>
    public uint this[int x, int y] => Pixels[(y * Width) + x];

    /// <summary>
    /// Reduz a imagem pela média de cada bloco fator × fator (média simples de
    /// cada canal, com arredondamento). Fator 1 devolve uma cópia.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Fator menor que 1.</exception>
    /// <exception cref="ArgumentException">Largura ou altura não múltipla do fator.</exception>
    public MinimapImage Downscale(int factor)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(factor, 1);
        if (Width % factor != 0 || Height % factor != 0)
        {
            throw new ArgumentException(
                $"A imagem de {Width}×{Height} não se reduz por {factor}: o tamanho precisa ser múltiplo do fator.", nameof(factor));
        }

        var width = Width / factor;
        var height = Height / factor;
        var count = factor * factor;
        var result = new uint[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                long r = 0;
                long g = 0;
                long b = 0;
                long a = 0;
                for (var dy = 0; dy < factor; dy++)
                {
                    var rowStart = (((y * factor) + dy) * Width) + (x * factor);
                    for (var dx = 0; dx < factor; dx++)
                    {
                        var p = Pixels[rowStart + dx];
                        r += (p >> 24) & 0xFF;
                        g += (p >> 16) & 0xFF;
                        b += (p >> 8) & 0xFF;
                        a += p & 0xFF;
                    }
                }

                var half = count / 2;
                result[(y * width) + x] =
                    ((uint)((r + half) / count) << 24)
                    | ((uint)((g + half) / count) << 16)
                    | ((uint)((b + half) / count) << 8)
                    | (uint)((a + half) / count);
            }
        }

        return new MinimapImage(width, height, result);
    }
}
