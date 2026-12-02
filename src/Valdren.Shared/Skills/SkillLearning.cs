using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Skills;

/// <summary>
/// Regra pura de aprender uma skill com o mestre da classe (ver
/// <c>docs/tecnico/mestres-e-barra-de-skills.md</c>). A primeira falha, na
/// ordem abaixo, decide o motivo da recusa.
/// </summary>
public static class SkillLearning
{
    /// <summary>
    /// Confere se o personagem pode aprender a skill, nesta ordem: skill
    /// inexistente (<see cref="SkillLearnRejectReason.UnknownSkill"/>), mestre
    /// longe demais (<see cref="SkillLearnRejectReason.OutOfRange"/>), skill de
    /// outra classe (<see cref="SkillLearnRejectReason.WrongClass"/>), nível
    /// abaixo do exigido (<see cref="SkillLearnRejectReason.LevelTooLow"/>) e
    /// skill já aprendida (<see cref="SkillLearnRejectReason.AlreadyKnown"/>).
    /// </summary>
    /// <param name="skill">Skill pedida, resolvida pelo id; nula se o id não existe.</param>
    /// <param name="classId">Classe do personagem.</param>
    /// <param name="level">Nível do personagem.</param>
    /// <param name="learned">Ids das skills que o personagem já aprendeu; nulo é nenhuma.</param>
    /// <param name="distanceTiles">Distância (Chebyshev) do personagem ao mestre.</param>
    /// <param name="rangeTiles">Alcance máximo da conversa com NPC.</param>
    /// <returns><c>null</c> quando pode aprender; senão, o motivo da recusa.</returns>
    public static SkillLearnRejectReason? Check(
        SkillData? skill,
        string? classId,
        int level,
        IEnumerable<string>? learned,
        int distanceTiles,
        int rangeTiles)
    {
        if (skill is null)
        {
            return SkillLearnRejectReason.UnknownSkill;
        }

        if (distanceTiles > rangeTiles)
        {
            return SkillLearnRejectReason.OutOfRange;
        }

        // Skill de monstro (sem classe) é de outra classe para qualquer personagem.
        if (skill.ClassId is null || !string.Equals(skill.ClassId, classId, StringComparison.Ordinal))
        {
            return SkillLearnRejectReason.WrongClass;
        }

        if (skill.RequiredLevel > level)
        {
            return SkillLearnRejectReason.LevelTooLow;
        }

        if (learned is not null && learned.Contains(skill.Id, StringComparer.Ordinal))
        {
            return SkillLearnRejectReason.AlreadyKnown;
        }

        return null;
    }
}
