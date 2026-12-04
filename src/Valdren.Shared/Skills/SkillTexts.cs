using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Skills;

/// <summary>
/// Textos curtos, em português, dos avisos das skills e do diálogo no
/// cliente. PROVISÓRIOS (ver
/// <c>docs/design/2026-12-02-valores-provisorios-mestres-e-barra-de-skills.md</c>).
/// </summary>
public static class SkillTexts
{
    /// <summary>Recusa local: skill <c>inimigo</c> sem monstro no alvo.</summary>
    public const string NoTarget = "Selecione um alvo.";

    /// <summary>Aviso ao entrar na mira de área.</summary>
    public const string AimHint = "Clique no chão para lançar. Esc cancela.";

    /// <summary>Aviso do aprendizado.</summary>
    /// <param name="skillName">Nome da skill.</param>
    public static string Learned(string skillName) => $"Você aprendeu {skillName}.";

    /// <summary>
    /// Texto da recusa de aprender. Com a skill conhecida pelo cliente, o
    /// nome e o nível exigido entram no texto; sem ela, usa o id.
    /// </summary>
    /// <param name="reason">Motivo.</param>
    /// <param name="skill">Skill pedida, se o cliente a conhece.</param>
    /// <param name="skillId">Id como veio na mensagem.</param>
    public static string LearnRejected(SkillLearnRejectReason reason, SkillData? skill, string? skillId)
    {
        var name = skill?.Name ?? skillId ?? string.Empty;
        return reason switch
        {
            SkillLearnRejectReason.WrongClass => "Este mestre não ensina a sua classe.",
            SkillLearnRejectReason.LevelTooLow when skill is not null =>
                $"Você precisa do nível {skill.RequiredLevel} para aprender {name}.",
            SkillLearnRejectReason.LevelTooLow => $"Seu nível ainda não basta para aprender {name}.",
            SkillLearnRejectReason.AlreadyKnown => $"Você já conhece {name}.",
            SkillLearnRejectReason.OutOfRange => "Chegue mais perto do mestre.",
            _ => "Não foi possível aprender esta skill.",
        };
    }

    /// <summary>Texto da recusa de usar a skill (<see cref="SkillRejected"/>).</summary>
    /// <param name="reason">Motivo.</param>
    public static string Rejected(SkillRejectReason reason) => reason switch
    {
        SkillRejectReason.UnknownSkill => "Você não conhece esta skill.",
        SkillRejectReason.InvalidTarget => "Alvo inválido.",
        SkillRejectReason.SafeZone => "Não é possível atacar em zona segura.",
        SkillRejectReason.OnCooldown => "Skill em recarga.",
        SkillRejectReason.NotEnoughMana => "Mana insuficiente.",
        SkillRejectReason.OutOfRange => "Alvo fora de alcance.",
        SkillRejectReason.NoLineOfSight => "Sem linha de visão.",
        _ => "Não foi possível usar a skill.",
    };

    /// <summary>Texto da recusa do diálogo (<see cref="DialogRejected"/>).</summary>
    /// <param name="reason">Motivo.</param>
    public static string DialogRejected(DialogRejectReason reason) => reason switch
    {
        DialogRejectReason.OutOfRange => "Chegue mais perto para conversar.",
        DialogRejectReason.InCombat => "Você está em combate. Volte quando a luta acabar.",
        DialogRejectReason.Karma => Pvp.PvpTexts.NpcRefusal,
        _ => "Não foi possível conversar.",
    };
}
