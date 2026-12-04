using System.Globalization;

namespace Valdren.Shared.World;

/// <summary>
/// Cor de uma propriedade do Tiled (tipo <c>color</c>), em RGB de 8 bits por
/// canal. Usada na luz ambiente da zona e nas fontes de luz.
/// </summary>
/// <param name="R">Vermelho, de 0 a 255.</param>
/// <param name="G">Verde, de 0 a 255.</param>
/// <param name="B">Azul, de 0 a 255.</param>
public readonly record struct ZoneColor(byte R, byte G, byte B)
{
    /// <summary>Branco (luz de dia, sem escurecimento).</summary>
    public static ZoneColor White => new(255, 255, 255);

    /// <summary>
    /// Luminância relativa, de 0 (preto) a 1 (branco):
    /// 0,2126 R + 0,7152 G + 0,0722 B, com os canais de 0 a 1.
    /// </summary>
    public double Luminance => ((0.2126 * R) + (0.7152 * G) + (0.0722 * B)) / 255.0;

    /// <summary>
    /// Lê a cor como o Tiled grava: <c>#RRGGBB</c> ou <c>#AARRGGBB</c>, em
    /// hexadecimal (maiúsculas ou minúsculas). O alfa é ignorado: a
    /// intensidade da luz fica na energia, não na cor.
    /// </summary>
    /// <param name="text">Texto da propriedade.</param>
    /// <param name="color">A cor lida; <see langword="default"/> se o texto for recusado.</param>
    /// <returns><c>true</c> se o texto está num dos dois formatos.</returns>
    public static bool TryParseTiled(string? text, out ZoneColor color)
    {
        color = default;
        if (text is null || text.Length is not (7 or 9) || text[0] != '#')
        {
            return false;
        }

        for (var i = 1; i < text.Length; i++)
        {
            if (!Uri.IsHexDigit(text[i]))
            {
                return false;
            }
        }

        // Em #AARRGGBB, o RGB começa depois dos dois dígitos do alfa.
        var start = text.Length == 9 ? 3 : 1;
        color = new ZoneColor(Channel(text, start), Channel(text, start + 2), Channel(text, start + 4));
        return true;
    }

    private static byte Channel(string text, int start) =>
        byte.Parse(text.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}
