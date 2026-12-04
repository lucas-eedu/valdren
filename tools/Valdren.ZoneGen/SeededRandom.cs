namespace Valdren.ZoneGen;

/// <summary>
/// Gerador de números determinístico (SplitMix64). Mesma semente, mesma
/// sequência, em qualquer máquina e em qualquer execução.
/// </summary>
public sealed class SeededRandom
{
    private ulong _state;

    /// <summary>Cria o gerador com a semente informada.</summary>
    public SeededRandom(ulong seed)
    {
        _state = seed;
    }

    /// <summary>Próximo valor de 64 bits.</summary>
    public ulong NextUInt64()
    {
        _state += 0x9E3779B97F4A7C15UL;
        return Noise.Mix(_state);
    }

    /// <summary>Inteiro em [0, <paramref name="maxExclusive"/>).</summary>
    public int NextInt(int maxExclusive)
    {
        if (maxExclusive <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxExclusive));
        }

        return (int)(NextUInt64() % (ulong)maxExclusive);
    }

    /// <summary>Número em [0, 1).</summary>
    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / 9007199254740992.0);
}

/// <summary>
/// Ruído de valor por hash inteiro da coordenada e da semente, com
/// interpolação suave feita só com soma, subtração, multiplicação, divisão e
/// <see cref="Math.Floor(double)"/>, para dar o mesmo resultado em qualquer
/// processador.
/// </summary>
public static class Noise
{
    /// <summary>Finalizador do SplitMix64: espalha os bits de um valor.</summary>
    public static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>Hash de uma célula inteira com a semente e um canal.</summary>
    public static ulong Hash(long x, long y, ulong seed, ulong channel)
    {
        var h = Mix(seed ^ (channel * 0xD6E8FEB86659FD93UL));
        h = Mix(h ^ unchecked((ulong)x * 0x9E3779B97F4A7C15UL));
        h = Mix(h ^ unchecked((ulong)y * 0xC2B2AE3D27D4EB4FUL));
        return h;
    }

    /// <summary>Valor em [0, 1) do hash da célula.</summary>
    public static double Value(long x, long y, ulong seed, ulong channel) =>
        (Hash(x, y, seed, channel) >> 11) * (1.0 / 9007199254740992.0);

    /// <summary>Ruído de valor 2D numa oitava, em [0, 1).</summary>
    public static double Value2D(double x, double y, ulong seed, ulong channel)
    {
        var fx = Math.Floor(x);
        var fy = Math.Floor(y);
        var ix = (long)fx;
        var iy = (long)fy;
        var tx = Smooth(x - fx);
        var ty = Smooth(y - fy);

        var v00 = Value(ix, iy, seed, channel);
        var v10 = Value(ix + 1, iy, seed, channel);
        var v01 = Value(ix, iy + 1, seed, channel);
        var v11 = Value(ix + 1, iy + 1, seed, channel);

        var top = v00 + ((v10 - v00) * tx);
        var bottom = v01 + ((v11 - v01) * tx);
        return top + ((bottom - top) * ty);
    }

    /// <summary>Ruído de valor 1D numa oitava, em [0, 1).</summary>
    public static double Value1D(double x, ulong seed, ulong channel)
    {
        var fx = Math.Floor(x);
        var ix = (long)fx;
        var t = Smooth(x - fx);
        var a = Value(ix, 0, seed, channel);
        var b = Value(ix + 1, 0, seed, channel);
        return a + ((b - a) * t);
    }

    /// <summary>
    /// Ruído 2D com oitavas, em [0, 1): <paramref name="scale"/> é o tamanho,
    /// em tiles, das manchas da primeira oitava.
    /// </summary>
    public static double Fractal2D(double x, double y, double scale, int octaves, ulong seed, ulong channel)
    {
        var sum = 0.0;
        var amplitude = 1.0;
        var total = 0.0;
        var frequency = 1.0 / scale;
        for (var i = 0; i < octaves; i++)
        {
            sum += Value2D(x * frequency, y * frequency, seed, channel + (ulong)i) * amplitude;
            total += amplitude;
            amplitude *= 0.5;
            frequency *= 2.0;
        }

        return sum / total;
    }

    /// <summary>Ruído 1D com oitavas, em [0, 1).</summary>
    public static double Fractal1D(double x, double scale, int octaves, ulong seed, ulong channel)
    {
        var sum = 0.0;
        var amplitude = 1.0;
        var total = 0.0;
        var frequency = 1.0 / scale;
        for (var i = 0; i < octaves; i++)
        {
            sum += Value1D(x * frequency, seed, channel + (ulong)i) * amplitude;
            total += amplitude;
            amplitude *= 0.5;
            frequency *= 2.0;
        }

        return sum / total;
    }

    private static double Smooth(double t) => t * t * (3.0 - (2.0 * t));
}
