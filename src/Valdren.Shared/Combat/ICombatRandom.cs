namespace Valdren.Shared.Combat;

/// <summary>
/// Sorteio usado pelo combate. Injetável para os testes passarem um gerador
/// fixo e o resultado ser determinístico.
/// </summary>
public interface ICombatRandom
{
    /// <summary>Sorteia um inteiro em [<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>).</summary>
    /// <param name="minInclusive">Menor valor possível.</param>
    /// <param name="maxExclusive">Primeiro valor fora do intervalo; maior que <paramref name="minInclusive"/>.</param>
    int Next(int minInclusive, int maxExclusive);
}

/// <summary>
/// Sorteio padrão do combate, sobre <see cref="Random"/>. Não é seguro entre
/// threads: o servidor usa uma instância por zona, só na thread do ciclo.
/// </summary>
public sealed class SystemCombatRandom : ICombatRandom
{
    private readonly Random _random;

    /// <summary>Cria com semente aleatória.</summary>
    public SystemCombatRandom()
        : this(new Random())
    {
    }

    /// <summary>Cria sobre um <see cref="Random"/> dado (por exemplo, com semente fixa).</summary>
    public SystemCombatRandom(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        _random = random;
    }

    /// <inheritdoc />
    public int Next(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);
}
