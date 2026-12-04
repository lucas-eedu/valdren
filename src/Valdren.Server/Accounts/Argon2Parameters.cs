namespace Valdren.Server.Accounts;

/// <summary>
/// Parâmetros de custo do Argon2id.
/// </summary>
/// <param name="MemoryKib">Memória, em KiB.</param>
/// <param name="Iterations">Número de passagens sobre a memória.</param>
/// <param name="Parallelism">Grau de paralelismo (faixas).</param>
public sealed record Argon2Parameters(int MemoryKib, int Iterations, int Parallelism)
{
    /// <summary>Memória padrão: 64 MiB. PROVISÓRIO (ver <c>docs/tecnico/contas.md</c>).</summary>
    public const int DefaultMemoryKib = 65536;

    /// <summary>Iterações padrão. PROVISÓRIO (ver <c>docs/tecnico/contas.md</c>).</summary>
    public const int DefaultIterations = 3;

    /// <summary>Paralelismo padrão. PROVISÓRIO (ver <c>docs/tecnico/contas.md</c>).</summary>
    public const int DefaultParallelism = 1;

    /// <summary>Parâmetros atuais do servidor: 64 MiB, 3 iterações, paralelismo 1.</summary>
    public static Argon2Parameters Default { get; } =
        new(DefaultMemoryKib, DefaultIterations, DefaultParallelism);
}
