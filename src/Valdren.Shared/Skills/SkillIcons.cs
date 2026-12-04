using Valdren.Shared.Data;

namespace Valdren.Shared.Skills;

/// <summary>
/// Chave do ícone de cada skill na barra: <c>skills/&lt;id&gt;</c>. O ícone é
/// o arquivo <c>client/assets/provisorio/icones/skills/&lt;id&gt;.png</c>,
/// PROVISÓRIO, de cor sólida, gerado por
/// <c>tools/gerar-icones-de-skills-provisorios.cs</c> (as cores ficam no
/// script), na mesma pasta dos ícones de item (<c>ItemIcons</c>).
/// </summary>
public static class SkillIcons
{
    /// <summary>Subpasta dos ícones de skill dentro da pasta dos ícones.</summary>
    public const string Folder = "skills";

    /// <summary>Chave do ícone da skill, relativa à pasta dos ícones e sem extensão.</summary>
    /// <param name="skillId">Id da skill.</param>
    public static string KeyFor(string skillId)
    {
        ArgumentNullException.ThrowIfNull(skillId);
        return $"{Folder}/{skillId}";
    }

    /// <summary>Chave do ícone da skill (ver <see cref="KeyFor(string)"/>).</summary>
    /// <param name="skill">A skill.</param>
    public static string KeyFor(SkillData skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        return KeyFor(skill.Id);
    }
}
