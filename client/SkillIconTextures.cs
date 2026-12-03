using Godot;
using Valdren.Shared.Skills;

namespace Valdren.Client;

/// <summary>
/// Texturas dos ícones provisórios da barra de skills, pela chave de
/// <see cref="SkillIcons"/> (<c>skills/&lt;id&gt;</c>). Os ícones ficam na
/// mesma pasta dos de item, então a carga e o cache são os do
/// <see cref="ItemIconTextures"/> (PNG cru montado em código; sem ele, no
/// cliente exportado, a textura importada pelo Godot; arquivo ausente nos dois
/// caminhos vira um erro no log e o espaço mostra só o fundo).
/// </summary>
public static class SkillIconTextures
{
    /// <summary>A textura do ícone da skill, ou <c>null</c> se o arquivo falta ou não é um PNG legível.</summary>
    /// <param name="skillId">Id da skill.</param>
    public static Texture2D? Get(string skillId) => ItemIconTextures.Get(SkillIcons.KeyFor(skillId));
}
