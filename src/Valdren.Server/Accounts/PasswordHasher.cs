using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

namespace Valdren.Server.Accounts;

/// <summary>
/// Hash de senha com Argon2id (Konscious), sal aleatório por conta e
/// comparação em tempo constante.
/// </summary>
/// <remarks>
/// Formato gravado, no estilo PHC:
/// <c>$argon2id$v=19$m=&lt;KiB&gt;,t=&lt;iterações&gt;,p=&lt;paralelismo&gt;$&lt;sal&gt;$&lt;hash&gt;</c>,
/// com sal e hash em base64 sem o preenchimento <c>=</c>. A verificação lê os
/// parâmetros do próprio texto gravado, não dos atuais, para uma troca de
/// parâmetros não invalidar as contas antigas. Cada hash usa a memória dos
/// parâmetros (64 MiB no padrão): quem chama limita os hashes simultâneos.
/// </remarks>
public sealed class PasswordHasher
{
    /// <summary>Tamanho do sal, em bytes. PROVISÓRIO (ver <c>docs/tecnico/contas.md</c>).</summary>
    public const int SaltLength = 16;

    /// <summary>Tamanho do hash, em bytes. PROVISÓRIO (ver <c>docs/tecnico/contas.md</c>).</summary>
    public const int HashLength = 32;

    private const string Prefix = "$argon2id$v=19$";

    // Limites de leitura do texto gravado, para um texto adulterado não pedir
    // memória ou tempo absurdos na verificação.
    private const int MaxMemoryKib = 1024 * 1024;
    private const int MaxIterations = 64;
    private const int MaxParallelism = 16;
    private const int MinStoredBytes = 8;
    private const int MaxStoredBytes = 64;

    private readonly Argon2Parameters _parameters;

    /// <summary>Cria o hasher.</summary>
    /// <param name="parameters">
    /// Parâmetros dos hashes novos; padrão <see cref="Argon2Parameters.Default"/>.
    /// Os testes usam valores baixos.
    /// </param>
    public PasswordHasher(Argon2Parameters? parameters = null)
    {
        var effective = parameters ?? Argon2Parameters.Default;
        if (!IsWithinLimits(effective))
        {
            throw new ArgumentOutOfRangeException(nameof(parameters), "parâmetros do Argon2id fora dos limites");
        }

        _parameters = effective;
    }

    /// <summary>Parâmetros usados nos hashes novos.</summary>
    public Argon2Parameters Parameters => _parameters;

    /// <summary>Calcula o hash da senha com um sal novo e devolve o texto a gravar.</summary>
    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        var salt = RandomNumberGenerator.GetBytes(SaltLength);
        var hash = Compute(password, salt, _parameters, HashLength);
        try
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{Prefix}m={_parameters.MemoryKib},t={_parameters.Iterations},p={_parameters.Parallelism}${ToBase64(salt)}${ToBase64(hash)}");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(hash);
        }
    }

    /// <summary>
    /// Confere a senha contra o texto gravado, com os parâmetros lidos dele e
    /// comparação em tempo constante. Texto malformado devolve <c>false</c>,
    /// sem exceção.
    /// </summary>
    public bool Verify(string? password, string? stored)
    {
        // Senha vazia nunca é válida (e o Argon2 da biblioteca a recusa).
        if (string.IsNullOrEmpty(password) || !TryParse(stored, out var parameters, out var salt, out var expected))
        {
            return false;
        }

        var actual = Compute(password, salt, parameters, expected.Length);
        try
        {
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(actual);
        }
    }

    /// <summary>
    /// Diz se o texto gravado foi feito com parâmetros diferentes dos atuais
    /// (ou está malformado). O rehash automático no login fica para depois.
    /// </summary>
    public bool NeedsRehash(string? stored) =>
        !TryParse(stored, out var parameters, out var salt, out var hash)
        || parameters != _parameters
        || salt.Length != SaltLength
        || hash.Length != HashLength;

    private static byte[] Compute(string password, byte[] salt, Argon2Parameters parameters, int length)
    {
        var passwordBytes = Encoding.UTF8.GetBytes(password);
        try
        {
            using var argon = new Argon2id(passwordBytes)
            {
                Salt = salt,
                MemorySize = parameters.MemoryKib,
                Iterations = parameters.Iterations,
                DegreeOfParallelism = parameters.Parallelism,
            };
            return argon.GetBytes(length);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }

    private static bool TryParse(
        string? stored,
        out Argon2Parameters parameters,
        out byte[] salt,
        out byte[] hash)
    {
        parameters = Argon2Parameters.Default;
        salt = [];
        hash = [];

        if (stored is null || !stored.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var parts = stored[Prefix.Length..].Split('$');
        if (parts.Length != 3)
        {
            return false;
        }

        var settings = parts[0].Split(',');
        if (settings.Length != 3
            || !TryReadSetting(settings[0], "m=", out var memory)
            || !TryReadSetting(settings[1], "t=", out var iterations)
            || !TryReadSetting(settings[2], "p=", out var parallelism))
        {
            return false;
        }

        var parsed = new Argon2Parameters(memory, iterations, parallelism);
        if (!IsWithinLimits(parsed)
            || !TryFromBase64(parts[1], out var parsedSalt)
            || !TryFromBase64(parts[2], out var parsedHash))
        {
            return false;
        }

        parameters = parsed;
        salt = parsedSalt;
        hash = parsedHash;
        return true;
    }

    private static bool TryReadSetting(string text, string name, out int value)
    {
        value = 0;
        return text.StartsWith(name, StringComparison.Ordinal)
            && int.TryParse(text.AsSpan(name.Length), NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private static bool IsWithinLimits(Argon2Parameters parameters) =>
        parameters.Parallelism is >= 1 and <= MaxParallelism
        && parameters.Iterations is >= 1 and <= MaxIterations
        && parameters.MemoryKib >= 8 * parameters.Parallelism
        && parameters.MemoryKib <= MaxMemoryKib;

    private static string ToBase64(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=');

    private static bool TryFromBase64(string text, out byte[] bytes)
    {
        bytes = [];
        if (text.Length == 0 || text.Contains('=', StringComparison.Ordinal))
        {
            return false;
        }

        var padded = (text.Length % 4) switch
        {
            0 => text,
            2 => text + "==",
            3 => text + "=",
            _ => null,
        };

        if (padded is null)
        {
            return false;
        }

        var buffer = new byte[padded.Length / 4 * 3];
        if (!Convert.TryFromBase64String(padded, buffer, out var written)
            || written < MinStoredBytes
            || written > MaxStoredBytes)
        {
            return false;
        }

        bytes = buffer[..written];
        return true;
    }
}
