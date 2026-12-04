using Valdren.Shared.World;

namespace Valdren.Shared.Interface;

/// <summary>
/// Recorte circular do minimapa (#234): copia a região do nível de zoom em
/// volta do centro da vista para uma imagem quadrada de lado igual ao
/// diâmetro. Função pura, sem Godot; ver <c>docs/tecnico/minimapa.md</c>.
/// </summary>
public static class MinimapViewport
{
    /// <summary>Monta os pixels do círculo.</summary>
    /// <param name="level">Imagem do nível de zoom (pixels do minimapa).</param>
    /// <param name="centerX">Centro da vista em x, em pixels do nível.</param>
    /// <param name="centerY">Centro da vista em y, em pixels do nível.</param>
    /// <param name="diameter">Diâmetro do círculo, em pixels (lado da imagem).</param>
    /// <param name="outsideColor">Cor, em RGBA empacotado, do que fica dentro do círculo e fora da zona.</param>
    /// <returns>
    /// <c>diâmetro²</c> pixels em RGBA empacotado, em ordem de fileiras. O
    /// pixel cujo centro fica fora do círculo sai com alfa 0; dentro dele e
    /// fora da zona, <paramref name="outsideColor"/>; o resto copia 1:1 o
    /// pixel do nível, com o canto do recorte (centro menos o raio)
    /// arredondado para baixo.
    /// </returns>
    public static uint[] Render(MinimapImage level, float centerX, float centerY, int diameter, uint outsideColor)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentOutOfRangeException.ThrowIfLessThan(diameter, 1);

        var result = new uint[diameter * diameter];
        Render(level, centerX, centerY, diameter, outsideColor, result);
        return result;
    }

    /// <summary>
    /// Igual a <see cref="Render(MinimapImage, float, float, int, uint)"/>,
    /// escrevendo num buffer já criado (para o cliente não alocar a cada quadro).
    /// </summary>
    /// <exception cref="ArgumentException">Buffer com tamanho diferente de <c>diâmetro²</c>.</exception>
    public static void Render(MinimapImage level, float centerX, float centerY, int diameter, uint outsideColor, uint[] target)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentOutOfRangeException.ThrowIfLessThan(diameter, 1);
        if (target.Length != diameter * diameter)
        {
            throw new ArgumentException($"O buffer precisa de {diameter * diameter} pixels (recebido {target.Length}).", nameof(target));
        }

        var radius = diameter / 2f;
        var left = (int)MathF.Floor(centerX - radius);
        var top = (int)MathF.Floor(centerY - radius);
        var radiusSquared = radius * radius;
        for (var j = 0; j < diameter; j++)
        {
            var dy = j + 0.5f - radius;
            for (var i = 0; i < diameter; i++)
            {
                var dx = i + 0.5f - radius;
                var index = (j * diameter) + i;
                if ((dx * dx) + (dy * dy) > radiusSquared)
                {
                    target[index] = 0;
                    continue;
                }

                var x = left + i;
                var y = top + j;
                target[index] = x < 0 || y < 0 || x >= level.Width || y >= level.Height
                    ? outsideColor
                    : level.Pixels[(y * level.Width) + x];
            }
        }
    }
}
