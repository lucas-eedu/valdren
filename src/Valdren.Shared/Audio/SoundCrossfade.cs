namespace Valdren.Shared.Audio;

/// <summary>Troca suave (crossfade) linear entre duas faixas (#273).</summary>
public static class SoundCrossfade
{
    /// <summary>
    /// O volume linear (0 a 1) de quem sai e de quem entra depois de
    /// <paramref name="elapsedSeconds"/> segundos de uma troca de
    /// <paramref name="durationSeconds"/> segundos, preso às pontas. Duração
    /// 0 ou menor troca na hora.
    /// </summary>
    /// <param name="elapsedSeconds">Tempo desde o começo da troca.</param>
    /// <param name="durationSeconds">Duração da troca.</param>
    public static (double Outgoing, double Incoming) Gains(double elapsedSeconds, double durationSeconds)
    {
        if (durationSeconds <= 0 || double.IsNaN(durationSeconds))
        {
            return (0, 1);
        }

        var progress = double.IsNaN(elapsedSeconds) ? 0 : Math.Clamp(elapsedSeconds / durationSeconds, 0, 1);
        return (1 - progress, progress);
    }
}
