namespace Valdren.Shared.Audio;

/// <summary>Variação de tom dos efeitos (#273), para o mesmo som não cansar.</summary>
public static class SoundPitch
{
    /// <summary>Variação máxima do tom, para cima ou para baixo (±5 %, valor da issue).</summary>
    public const double MaxVariation = 0.05;

    /// <summary>
    /// Leva <paramref name="u"/> de [0, 1] (sorteado) ao tom em
    /// [1 − <see cref="MaxVariation"/>, 1 + <see cref="MaxVariation"/>]; fora da
    /// faixa, preso às pontas.
    /// </summary>
    /// <param name="u">Número de 0 a 1.</param>
    public static double FromUnit(double u)
    {
        var clamped = double.IsNaN(u) ? 0.5 : Math.Clamp(u, 0, 1);
        return 1 - MaxVariation + (2 * MaxVariation * clamped);
    }
}
