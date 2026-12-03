using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Appearance;

/// <summary>
/// Pastas das camadas LPC de uma aparência, relativas a
/// <c>client/assets/provisorio/lpc/</c>, com <c>/</c> como separador (ver
/// <c>docs/arte/licencas.md</c>, seção "LPC — camadas de aparência"). Cada
/// pasta tem as 8 animações (<see cref="Animations"/>), uma folha
/// <c>&lt;animação&gt;.png</c> por animação. Usa o valor <c>lpc</c> de cada
/// id em <c>data/appearance.json</c>; id inexistente ou de outra opção dá
/// <c>null</c>.
/// </summary>
public static class AppearancePaths
{
    /// <summary>Pasta raiz das camadas de aparência.</summary>
    public const string Root = "aparencia";

    /// <summary>As animações de cada pasta, em ordem alfabética.</summary>
    public static IReadOnlyList<string> Animations { get; } =
        ["combat_idle", "hurt", "idle", "shoot", "slash", "spellcast", "thrust", "walk"];

    /// <summary>Pasta do corpo: <c>aparencia/corpo/&lt;gênero&gt;/&lt;pele&gt;</c>.</summary>
    public static string? Body(CharacterLook look, GameData data) =>
        Folder("corpo", look, data, AppearanceOption.Gender, AppearanceOption.SkinTone);

    /// <summary>Pasta da cabeça: <c>aparencia/cabeca/&lt;gênero&gt;/&lt;pele&gt;</c>.</summary>
    public static string? Head(CharacterLook look, GameData data) =>
        Folder("cabeca", look, data, AppearanceOption.Gender, AppearanceOption.SkinTone);

    /// <summary>Pasta do cabelo: <c>aparencia/cabelo/&lt;penteado&gt;/&lt;cor&gt;</c>.</summary>
    public static string? Hair(CharacterLook look, GameData data) =>
        Folder("cabelo", look, data, AppearanceOption.Hairstyle, AppearanceOption.HairColor);

    private static string? Folder(
        string layer, CharacterLook look, GameData data, AppearanceOption first, AppearanceOption second)
    {
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(data);

        return Lpc(look, data, first) is { } a && Lpc(look, data, second) is { } b
            ? $"{Root}/{layer}/{a}/{b}"
            : null;
    }

    private static string? Lpc(CharacterLook look, GameData data, AppearanceOption option) =>
        data.TryGetAppearance(CharacterLooks.IdOf(look, option), out var item) && item.Option == option
            ? item.Lpc
            : null;
}
