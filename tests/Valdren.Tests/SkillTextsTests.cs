using Valdren.Shared.Messages;
using Valdren.Shared.Skills;

namespace Valdren.Tests;

/// <summary>
/// Textos curtos das skills e do diálogo (<see cref="SkillTexts"/>): um texto
/// não vazio para cada valor de cada motivo de recusa, e os textos provisórios
/// de <c>docs/design/2026-12-02-valores-provisorios-mestres-e-barra-de-skills.md</c>.
/// </summary>
public class SkillTextsTests
{
    [Fact]
    public void EverySkillRejectReason_HasAText()
    {
        Assert.All(Enum.GetValues<SkillRejectReason>(), r => Assert.False(string.IsNullOrWhiteSpace(SkillTexts.Rejected(r)), r.ToString()));
    }

    [Fact]
    public void EveryDialogRejectReason_HasAText()
    {
        Assert.All(Enum.GetValues<DialogRejectReason>(), r => Assert.False(string.IsNullOrWhiteSpace(SkillTexts.DialogRejected(r)), r.ToString()));
    }

    [Fact]
    public void EverySkillLearnRejectReason_HasAText_WithAndWithoutTheSkill()
    {
        Assert.True(TestGameData.Real.TryGetSkill("postura-de-muralha", out var skill));
        Assert.All(Enum.GetValues<SkillLearnRejectReason>(), r =>
        {
            Assert.False(string.IsNullOrWhiteSpace(SkillTexts.LearnRejected(r, skill, skill.Id)), r.ToString());
            Assert.False(string.IsNullOrWhiteSpace(SkillTexts.LearnRejected(r, null, "sumida")), r.ToString());
            Assert.False(string.IsNullOrWhiteSpace(SkillTexts.LearnRejected(r, null, null)), r.ToString());
        });
    }

    [Fact]
    public void LearnTexts_AreTheProvisionalOnes()
    {
        Assert.True(TestGameData.Real.TryGetSkill("postura-de-muralha", out var skill));

        Assert.Equal("Você aprendeu Postura de Muralha.", SkillTexts.Learned(skill.Name));
        Assert.Equal(
            "Você precisa do nível 5 para aprender Postura de Muralha.",
            SkillTexts.LearnRejected(SkillLearnRejectReason.LevelTooLow, skill, skill.Id));
        Assert.Equal(
            "Você já conhece Postura de Muralha.",
            SkillTexts.LearnRejected(SkillLearnRejectReason.AlreadyKnown, skill, skill.Id));
        Assert.Equal(
            "Este mestre não ensina a sua classe.",
            SkillTexts.LearnRejected(SkillLearnRejectReason.WrongClass, skill, skill.Id));
        Assert.Equal(
            "Chegue mais perto do mestre.",
            SkillTexts.LearnRejected(SkillLearnRejectReason.OutOfRange, skill, skill.Id));
        Assert.Equal(
            "Não foi possível aprender esta skill.",
            SkillTexts.LearnRejected(SkillLearnRejectReason.UnknownSkill, null, "sumida"));
    }

    [Fact]
    public void UseAndDialogTexts_AreTheProvisionalOnes()
    {
        Assert.Equal("Você não conhece esta skill.", SkillTexts.Rejected(SkillRejectReason.UnknownSkill));
        Assert.Equal("Skill em recarga.", SkillTexts.Rejected(SkillRejectReason.OnCooldown));
        Assert.Equal("Mana insuficiente.", SkillTexts.Rejected(SkillRejectReason.NotEnoughMana));
        Assert.Equal("Não foi possível usar a skill.", SkillTexts.Rejected(SkillRejectReason.Unknown));
        Assert.Equal("Chegue mais perto para conversar.", SkillTexts.DialogRejected(DialogRejectReason.OutOfRange));
        Assert.Equal("Não foi possível conversar.", SkillTexts.DialogRejected(DialogRejectReason.InvalidTarget));
        Assert.Equal("Você está em combate. Volte quando a luta acabar.", SkillTexts.DialogRejected(DialogRejectReason.InCombat));
        Assert.Equal("Selecione um alvo.", SkillTexts.NoTarget);
        Assert.Equal("Clique no chão para lançar. Esc cancela.", SkillTexts.AimHint);
    }
}
