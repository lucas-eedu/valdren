using System.Globalization;

namespace Valdren.Shared.Hunting;

/// <summary>
/// Ajustes do macro de caça (ver <c>docs/tecnico/macro-de-caca.md</c>): o
/// raio da área em volta do ponto de partida e os limiares de vida e mana, em
/// porcentagem. Gravados por máquina no <c>preferencias.cfg</c> pelo texto de
/// <see cref="ToText"/>. Valores PROVISÓRIOS em
/// <c>docs/design/2026-12-04-valores-provisorios-macro-de-caca.md</c>.
/// </summary>
/// <param name="RadiusTiles">Raio da área de caça, em tiles (Chebyshev).</param>
/// <param name="HpThresholdPercent">Abaixo desta porcentagem de vida, usa a poção de vida e a cura marcadas.</param>
/// <param name="MpThresholdPercent">Abaixo desta porcentagem de mana, usa a poção de mana marcada.</param>
public sealed record HuntSettings(int RadiusTiles, int HpThresholdPercent, int MpThresholdPercent)
{
    /// <summary>Raio máximo, em tiles. PROVISÓRIO: 15.</summary>
    public const int MaxRadiusTiles = 15;

    /// <summary>Raio mínimo, em tiles. PROVISÓRIO: 3 (o menor alcance de classe).</summary>
    public const int MinRadiusTiles = 3;

    /// <summary>Raio padrão, em tiles. PROVISÓRIO: 15.</summary>
    public const int DefaultRadiusTiles = 15;

    /// <summary>Limiar padrão da vida, em porcentagem. PROVISÓRIO: 50.</summary>
    public const int DefaultHpThresholdPercent = 50;

    /// <summary>Limiar padrão da mana, em porcentagem. PROVISÓRIO: 30.</summary>
    public const int DefaultMpThresholdPercent = 30;

    /// <summary>Maior limiar aceito, em porcentagem. PROVISÓRIO: 95.</summary>
    public const int MaxThresholdPercent = 95;

    /// <summary>Passo dos limiares, em pontos de porcentagem. PROVISÓRIO: 5.</summary>
    public const int ThresholdStep = 5;

    /// <summary>Ajustes padrão: raio 15, vida 50 %, mana 30 %.</summary>
    public static HuntSettings Default { get; } =
        new(DefaultRadiusTiles, DefaultHpThresholdPercent, DefaultMpThresholdPercent);

    /// <summary>
    /// Os mesmos ajustes dentro das faixas: raio entre <see cref="MinRadiusTiles"/>
    /// e <see cref="MaxRadiusTiles"/>; limiares entre 0 e
    /// <see cref="MaxThresholdPercent"/>, arredondados para o múltiplo de
    /// <see cref="ThresholdStep"/> mais perto.
    /// </summary>
    public HuntSettings Clamp() => new(
        Math.Clamp(RadiusTiles, MinRadiusTiles, MaxRadiusTiles),
        ClampThreshold(HpThresholdPercent),
        ClampThreshold(MpThresholdPercent));

    /// <summary>Texto gravado nas preferências: <c>raio,vida,mana</c> (por exemplo, <c>15,50,30</c>).</summary>
    public string ToText() => string.Join(
        ',',
        RadiusTiles.ToString(CultureInfo.InvariantCulture),
        HpThresholdPercent.ToString(CultureInfo.InvariantCulture),
        MpThresholdPercent.ToString(CultureInfo.InvariantCulture));

    /// <summary>
    /// Lê o texto de <see cref="ToText"/>, já dentro das faixas
    /// (<see cref="Clamp"/>). Texto nulo, vazio ou inválido vira <see cref="Default"/>.
    /// </summary>
    public static HuntSettings Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Default;
        }

        var parts = text.Split(',');
        if (parts.Length != 3
            || !TryParseInt(parts[0], out var radius)
            || !TryParseInt(parts[1], out var hp)
            || !TryParseInt(parts[2], out var mp))
        {
            return Default;
        }

        return new HuntSettings(radius, hp, mp).Clamp();
    }

    private static bool TryParseInt(string text, out int value) =>
        int.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

    private static int ClampThreshold(int percent)
    {
        var clamped = Math.Clamp(percent, 0, MaxThresholdPercent);
        var rounded = (int)Math.Round(clamped / (double)ThresholdStep, MidpointRounding.AwayFromZero) * ThresholdStep;
        return Math.Clamp(rounded, 0, MaxThresholdPercent);
    }
}
