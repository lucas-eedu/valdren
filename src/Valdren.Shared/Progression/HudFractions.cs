using Valdren.Shared.Data;
using Valdren.Shared.Stats;

namespace Valdren.Shared.Progression;

/// <summary>Frações (0 a 1) das barras da interface: vida, mana, experiência e vida do alvo.</summary>
public static class HudFractions
{
    /// <summary>
    /// <paramref name="current"/> sobre <paramref name="max"/>, presa a 0..1;
    /// máximo 0 ou negativo dá 0.
    /// </summary>
    public static float Fraction(long current, long max)
    {
        if (max <= 0)
        {
            return 0f;
        }

        return Math.Clamp((float)((double)current / max), 0f, 1f);
    }

    /// <summary>Milésimos (0 a 1000) como fração 0..1, presa ao intervalo.</summary>
    public static float FromPermille(int permille) => Math.Clamp(permille / 1000f, 0f, 1f);

    /// <summary>
    /// Fração da experiência do nível: <paramref name="experience"/> sobre a
    /// experiência para o próximo nível, presa a 0..1. No teto
    /// (<see cref="StatCalculator.MaxLevel"/> ou acima) dá 1 (barra cheia);
    /// nível sem experiência para o próximo fora do teto (curva vazia ou nível
    /// fora dela) dá 0.
    /// </summary>
    public static float Experience(GameData data, int level, long experience)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (level >= StatCalculator.MaxLevel)
        {
            return 1f;
        }

        return Fraction(experience, data.ExperienceToNext(level));
    }
}
