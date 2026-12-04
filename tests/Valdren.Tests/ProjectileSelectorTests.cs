using Valdren.Shared.Combat;

namespace Valdren.Tests;

/// <summary>
/// Escolha do projétil de cada dano no cliente (#229): a skill anotada do
/// mesmo atacante dentro da janela, senão o básico; monstro só de longe.
/// </summary>
public class ProjectileSelectorTests
{
    private const int Ana = 1;
    private const int Brann = 2;
    private const int Javali = 10;

    [Fact]
    public void WithoutSkill_UsesTheBasicKind()
    {
        var selector = new ProjectileSelector();

        Assert.Equal(ProjectileKind.Slash, selector.ForDamage(Ana, Javali, true, ProjectileKind.Slash, 3, 1000));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(250)]
    public void NotedSkill_CountsForTheSameAttackerInsideTheWindow(long after)
    {
        var selector = new ProjectileSelector();
        selector.NoteSkill(Ana, ProjectileKind.Impact, 1000);

        Assert.Equal(ProjectileKind.Impact, selector.ForDamage(Ana, Javali, true, ProjectileKind.Slash, 3, 1000 + after));
    }

    [Fact]
    public void NotedSkill_HitsEveryTargetOfTheSameUse()
    {
        // Skill de área: vários danos do mesmo lançador no mesmo passo.
        var selector = new ProjectileSelector();
        selector.NoteSkill(Ana, ProjectileKind.Magic, 1000);

        Assert.Equal(ProjectileKind.Magic, selector.ForDamage(Ana, Javali, true, ProjectileKind.Slash, 3, 1010));
        Assert.Equal(ProjectileKind.Magic, selector.ForDamage(Ana, Javali + 1, true, ProjectileKind.Slash, 4, 1010));
    }

    [Fact]
    public void OutsideTheWindow_UsesTheBasicKind()
    {
        var selector = new ProjectileSelector();
        selector.NoteSkill(Ana, ProjectileKind.Impact, 1000);

        Assert.Equal(ProjectileKind.Slash, selector.ForDamage(Ana, Javali, true, ProjectileKind.Slash, 3, 1251));
        // Depois de vencida, a anotação não volta.
        Assert.Equal(ProjectileKind.Slash, selector.ForDamage(Ana, Javali, true, ProjectileKind.Slash, 3, 1100));
    }

    [Fact]
    public void NotedSkill_OfAnotherCaster_DoesNotCount()
    {
        var selector = new ProjectileSelector();
        selector.NoteSkill(Brann, ProjectileKind.Magic, 1000);

        Assert.Equal(ProjectileKind.Pierce, selector.ForDamage(Ana, Javali, true, ProjectileKind.Pierce, 6, 1000));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(6)]
    public void Player_AlwaysHasAProjectile(int distance)
    {
        var selector = new ProjectileSelector();

        Assert.Equal(ProjectileKind.Slash, selector.ForDamage(Ana, Javali, true, ProjectileKind.Slash, distance, 1000));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(5, true)]
    public void Monster_OnlyFromTwoTilesOrMore(int distance, bool expected)
    {
        var selector = new ProjectileSelector();
        selector.NoteSkill(Javali, ProjectileKind.Magic, 1000);

        var kind = selector.ForDamage(Javali, Ana, false, ProjectileKind.Impact, distance, 1000);

        Assert.Equal(expected, kind is not null);
        if (expected)
        {
            Assert.Equal(ProjectileKind.Magic, kind);
        }
    }

    [Fact]
    public void AttackerEqualToTarget_HasNoProjectile()
    {
        var selector = new ProjectileSelector();
        selector.NoteSkill(Ana, ProjectileKind.Magic, 1000);

        Assert.Null(selector.ForDamage(Ana, Ana, true, ProjectileKind.Slash, 0, 1000));
        Assert.Null(selector.ForDamage(Javali, Javali, false, ProjectileKind.Impact, 0, 1000));
    }

    [Fact]
    public void ForgetAndClear_DropTheNotedSkills()
    {
        var selector = new ProjectileSelector();
        selector.NoteSkill(Ana, ProjectileKind.Impact, 1000);
        selector.NoteSkill(Brann, ProjectileKind.Magic, 1000);

        selector.Forget(Ana);
        Assert.Equal(ProjectileKind.Slash, selector.ForDamage(Ana, Javali, true, ProjectileKind.Slash, 3, 1000));
        Assert.Equal(ProjectileKind.Magic, selector.ForDamage(Brann, Javali, true, ProjectileKind.Pierce, 3, 1000));

        selector.Clear();
        Assert.Equal(ProjectileKind.Pierce, selector.ForDamage(Brann, Javali, true, ProjectileKind.Pierce, 3, 1000));
    }
}
