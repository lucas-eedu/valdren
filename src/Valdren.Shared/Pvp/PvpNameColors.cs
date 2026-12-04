namespace Valdren.Shared.Pvp;

/// <summary>
/// Cor do nome de um jogador pelo status de PvP, em RGB (0 a 255). O cliente
/// converte para a cor do Godot. PROVISÓRIO, decidido por delegação, a revisar
/// (ver <c>docs/design/2026-12-04-valores-provisorios-pvp.md</c>).
/// </summary>
public static class PvpNameColors
{
    /// <summary>Branco <c>#FFFFFF</c>: <see cref="PvpStatus.Normal"/>.</summary>
    public static (byte R, byte G, byte B) Normal { get; } = (0xFF, 0xFF, 0xFF);

    /// <summary>Roxo <c>#B070FF</c>: <see cref="PvpStatus.Flagged"/>.</summary>
    public static (byte R, byte G, byte B) Flagged { get; } = (0xB0, 0x70, 0xFF);

    /// <summary>Vermelho <c>#FF4040</c>: <see cref="PvpStatus.Karma"/>.</summary>
    public static (byte R, byte G, byte B) Karma { get; } = (0xFF, 0x40, 0x40);

    /// <summary>A cor do status; valor desconhecido vira a do <see cref="PvpStatus.Normal"/>.</summary>
    /// <param name="status">Status de PvP.</param>
    public static (byte R, byte G, byte B) Of(PvpStatus status) => status switch
    {
        PvpStatus.Flagged => Flagged,
        PvpStatus.Karma => Karma,
        _ => Normal,
    };
}
