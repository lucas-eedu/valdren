namespace Valdren.Server.World;

/// <summary>
/// Valores do movimento por tile numa zona. Os padrões (250 ms por passo reto
/// e fator 1,4 na diagonal) são PROVISÓRIOS e configuráveis: servem ao marco 0
/// e podem mudar quando o movimento for ajustado em jogo.
/// </summary>
public sealed record ZoneOptions
{
    /// <summary>Duração padrão, provisória, de um passo reto, em milissegundos.</summary>
    public const int DefaultStepDurationMs = 250;

    /// <summary>Fator padrão, provisório, da duração do passo diagonal sobre o reto.</summary>
    public const double DefaultDiagonalFactor = 1.4;

    /// <summary>Duração de um passo reto, em milissegundos. Provisória; padrão 250.</summary>
    public int StepDurationMs { get; init; } = DefaultStepDurationMs;

    /// <summary>
    /// Quanto o passo diagonal dura a mais que o reto (multiplicador). Provisório;
    /// padrão 1,4.
    /// </summary>
    public double DiagonalFactor { get; init; } = DefaultDiagonalFactor;

    /// <summary>
    /// Duração de um passo diagonal, em milissegundos inteiros:
    /// <see cref="StepDurationMs"/> vezes <see cref="DiagonalFactor"/>,
    /// arredondado (250 × 1,4 = 350).
    /// </summary>
    public int DiagonalStepDurationMs => (int)Math.Round(StepDurationMs * DiagonalFactor);

    /// <summary>Confere os valores.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Passo menor ou igual a zero, fator menor que 1 (ou não numérico) ou
    /// duração diagonal grande demais para milissegundos inteiros.
    /// </exception>
    public void Validate()
    {
        if (StepDurationMs <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(StepDurationMs),
                StepDurationMs,
                "A duração do passo precisa ser maior que zero.");
        }

        if (!double.IsFinite(DiagonalFactor) || DiagonalFactor < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(DiagonalFactor),
                DiagonalFactor,
                "O fator da diagonal precisa ser um número maior ou igual a 1.");
        }

        if (Math.Round(StepDurationMs * DiagonalFactor) > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(DiagonalFactor),
                DiagonalFactor,
                "A duração do passo diagonal passa do limite de milissegundos inteiros.");
        }
    }
}
