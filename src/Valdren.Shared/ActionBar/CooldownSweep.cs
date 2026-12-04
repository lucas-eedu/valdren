namespace Valdren.Shared.ActionBar;

/// <summary>
/// Conta da recarga radial de um espaço da barra: a fração escurecida (setor
/// que encolhe no sentido horário a partir do topo) e os segundos mostrados.
/// </summary>
public static class CooldownSweep
{
    /// <summary>
    /// Fração escurecida, de 0 a 1: o restante sobre o total. Total 0 ou
    /// negativo dá 0; restante maior que o total dá 1.
    /// </summary>
    /// <param name="remainingMs">Recarga restante, em milissegundos.</param>
    /// <param name="totalMs">Recarga total, em milissegundos.</param>
    public static float Fraction(long remainingMs, long totalMs)
    {
        if (totalMs <= 0 || remainingMs <= 0)
        {
            return 0f;
        }

        return remainingMs >= totalMs ? 1f : (float)remainingMs / totalMs;
    }

    /// <summary>Segundos restantes arredondados para cima; 0 sem recarga.</summary>
    /// <param name="remainingMs">Recarga restante, em milissegundos.</param>
    public static int Seconds(long remainingMs) => remainingMs <= 0 ? 0 : (int)((remainingMs + 999) / 1000);

    /// <summary>
    /// Ângulo final do setor escuro, em graus, medido no sentido horário a
    /// partir do topo: o setor vai de 0 até este ângulo (360 × fração).
    /// </summary>
    public static float SweepDegrees(long remainingMs, long totalMs) => 360f * Fraction(remainingMs, totalMs);
}
