namespace Valdren.Shared.Interface;

/// <summary>
/// Escala da cena de fundo das telas de entrada dentro da área do jogo. A
/// imagem é escalada por igual nos dois eixos e sempre cobre a tela inteira
/// (o que sobra é cortado nas bordas). A regra prefere a escala inteira,
/// que deixa a pixel art nítida: usa a menor escala inteira que cobre a tela
/// quando ela corta no máximo <see cref="MaxCrop"/> da imagem em cada eixo;
/// senão, usa a menor escala que cobre, mesmo fracionária (o filtro nearest
/// continua). No caso atual, a área do jogo tem 1152×648 (a resolução base
/// padrão do Godot) e a cena tem 960×540: a escala 2 cortaria 40% da
/// imagem, então o resultado é 1,2.
/// </summary>
public static class BackdropScale
{
    /// <summary>
    /// Corte máximo aceito em cada eixo para usar a escala inteira, como
    /// fração da imagem escalada. PROVISÓRIO: acima disso, a escala inteira
    /// esconde muito da cena.
    /// </summary>
    public const float MaxCrop = 0.10f;

    /// <summary>
    /// Escala da textura de <paramref name="textureWidth"/>×<paramref name="textureHeight"/>
    /// para cobrir a vista de <paramref name="viewWidth"/>×<paramref name="viewHeight"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Algum tamanho menor ou igual a zero.</exception>
    public static float Compute(int viewWidth, int viewHeight, int textureWidth, int textureHeight, float maxCrop = MaxCrop)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(viewWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(viewHeight);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(textureWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(textureHeight);

        var cover = Math.Max((double)viewWidth / textureWidth, (double)viewHeight / textureHeight);
        var integer = Math.Max(1.0, Math.Ceiling(cover));

        // Escala de cobrir já inteira: é a própria escala inteira.
        if (integer == cover)
        {
            return (float)integer;
        }

        var cropX = (integer * textureWidth - viewWidth) / (integer * textureWidth);
        var cropY = (integer * textureHeight - viewHeight) / (integer * textureHeight);
        if (cropX <= maxCrop && cropY <= maxCrop)
        {
            return (float)integer;
        }

        // A conversão para float pode arredondar para baixo; sobe o mínimo
        // para a imagem continuar cobrindo a tela.
        var scale = (float)cover;
        while (scale * textureWidth < viewWidth || scale * textureHeight < viewHeight)
        {
            scale = MathF.BitIncrement(scale);
        }

        return scale;
    }
}
