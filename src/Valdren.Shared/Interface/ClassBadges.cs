namespace Valdren.Shared.Interface;

/// <summary>Selo de uma classe no cartão da seleção: sigla e cor de fundo (<c>#RRGGBB</c>).</summary>
/// <param name="Abbreviation">Sigla mostrada no selo.</param>
/// <param name="Color">Cor de fundo do selo.</param>
public readonly record struct ClassBadge(string Abbreviation, string Color);

/// <summary>
/// Selo de cada classe no cartão da tela de seleção, no lugar do ícone da
/// classe enquanto não há arte (<c>docs/arte/interface.md</c>, "O que falta").
/// PROVISÓRIO: siglas e cores (ver
/// <c>docs/design/2026-12-03-valores-provisorios-selecao-de-personagem.md</c>);
/// "DK" segue como nome de trabalho.
/// </summary>
public static class ClassBadges
{
    /// <summary>PROVISÓRIO: cor da sigla sobre o selo.</summary>
    public const string TextColor = "#FFF8E8";

    /// <summary>PROVISÓRIO: selo de classe desconhecida.</summary>
    public static readonly ClassBadge Unknown = new("?", "#9A9A9A");

    // PROVISÓRIO: um selo por id de data/classes.json.
    private static readonly Dictionary<string, ClassBadge> Badges = new(StringComparer.Ordinal)
    {
        ["dk"] = new("DK", "#8B2E2E"),
        ["arqueiro"] = new("AR", "#3E7A3A"),
        ["mago"] = new("MA", "#3A4E9A"),
        ["healer"] = new("HE", "#C8A260"),
    };

    /// <summary>Selo da classe; <see cref="Unknown"/> para id nulo ou desconhecido.</summary>
    public static ClassBadge For(string? classId) =>
        classId is not null && Badges.TryGetValue(classId, out var badge) ? badge : Unknown;

    /// <summary>Se a classe tem selo próprio.</summary>
    public static bool HasBadge(string? classId) => classId is not null && Badges.ContainsKey(classId);
}
