using System.Globalization;

namespace Valdren.Shared.Audio;

/// <summary>
/// Volumes do som (#273), em porcentagem, e a opção de silenciar com a janela
/// fora de foco. Gravados por máquina no <c>preferencias.cfg</c> pelo texto de
/// <see cref="ToText"/>. Valores PROVISÓRIOS em
/// <c>docs/design/2026-12-04-valores-provisorios-som.md</c>.
/// </summary>
/// <param name="MasterPercent">Volume geral (barramento <c>Master</c>).</param>
/// <param name="MusicPercent">Volume da música e do ambiente.</param>
/// <param name="EffectsPercent">Volume dos efeitos.</param>
/// <param name="InterfacePercent">Volume da interface.</param>
/// <param name="MuteWhenUnfocused">Silenciar com a janela fora de foco.</param>
public sealed record SoundSettings(
    int MasterPercent, int MusicPercent, int EffectsPercent, int InterfacePercent, bool MuteWhenUnfocused)
{
    /// <summary>Volume geral padrão. PROVISÓRIO: 80.</summary>
    public const int DefaultMasterPercent = 80;

    /// <summary>Volume padrão da música. PROVISÓRIO: 60.</summary>
    public const int DefaultMusicPercent = 60;

    /// <summary>Volume padrão dos efeitos. PROVISÓRIO: 80.</summary>
    public const int DefaultEffectsPercent = 80;

    /// <summary>Volume padrão da interface. PROVISÓRIO: 70.</summary>
    public const int DefaultInterfacePercent = 70;

    /// <summary>Maior volume, em porcentagem.</summary>
    public const int MaxPercent = 100;

    /// <summary>Volume usado no barramento silenciado, em dB (o barramento também é mudo).</summary>
    public const double SilentDb = -80;

    /// <summary>Quanto o ambiente fica abaixo da música, em dB. PROVISÓRIO: −6.</summary>
    public const double AmbientOffsetDb = -6;

    /// <summary>Ajustes padrão: geral 80, música 60, efeitos 80, interface 70, silenciar fora de foco ligado.</summary>
    public static SoundSettings Default { get; } = new(
        DefaultMasterPercent, DefaultMusicPercent, DefaultEffectsPercent, DefaultInterfacePercent, true);

    /// <summary>Os mesmos ajustes com os volumes entre 0 e <see cref="MaxPercent"/>.</summary>
    public SoundSettings Clamp() => new(
        Math.Clamp(MasterPercent, 0, MaxPercent),
        Math.Clamp(MusicPercent, 0, MaxPercent),
        Math.Clamp(EffectsPercent, 0, MaxPercent),
        Math.Clamp(InterfacePercent, 0, MaxPercent),
        MuteWhenUnfocused);

    /// <summary>
    /// Texto gravado nas preferências: <c>geral,musica,efeitos,interface,silenciar</c>,
    /// com <c>silenciar</c> 1 ou 0 (por exemplo, <c>80,60,80,70,1</c>).
    /// </summary>
    public string ToText() => string.Join(
        ',',
        MasterPercent.ToString(CultureInfo.InvariantCulture),
        MusicPercent.ToString(CultureInfo.InvariantCulture),
        EffectsPercent.ToString(CultureInfo.InvariantCulture),
        InterfacePercent.ToString(CultureInfo.InvariantCulture),
        MuteWhenUnfocused ? "1" : "0");

    /// <summary>
    /// Lê o texto de <see cref="ToText"/>, já dentro das faixas
    /// (<see cref="Clamp"/>). Texto nulo, vazio ou inválido vira <see cref="Default"/>.
    /// </summary>
    public static SoundSettings Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Default;
        }

        var parts = text.Split(',');
        if (parts.Length != 5
            || !TryParseInt(parts[0], out var master)
            || !TryParseInt(parts[1], out var music)
            || !TryParseInt(parts[2], out var effects)
            || !TryParseInt(parts[3], out var ui)
            || !TryParseFlag(parts[4], out var mute))
        {
            return Default;
        }

        return new SoundSettings(master, music, effects, ui, mute).Clamp();
    }

    /// <summary>
    /// Volume em dB de uma porcentagem: 0 (ou menos) silencia
    /// (<see cref="SilentDb"/>); acima disso, <c>20·log10(p/100)</c>.
    /// </summary>
    /// <param name="percent">Volume, em porcentagem.</param>
    public static double ToDb(int percent)
    {
        if (percent <= 0)
        {
            return SilentDb;
        }

        var clamped = Math.Min(percent, MaxPercent);
        return Math.Max(SilentDb, 20 * Math.Log10(clamped / 100.0));
    }

    private static bool TryParseInt(string text, out int value) =>
        int.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

    private static bool TryParseFlag(string text, out bool value)
    {
        switch (text.Trim())
        {
            case "1":
                value = true;
                return true;
            case "0":
                value = false;
                return true;
            default:
                value = false;
                return false;
        }
    }
}
