using Valdren.Shared.Appearance;
using Valdren.Shared.Combat;
using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Decisões de desenho do monstro (<see cref="MonsterVisuals"/>, #271): o
/// desenho escolhido, a animação do ataque e o golpe a distância.
/// </summary>
public class MonsterVisualsTests
{
    private static MonsterData Monster(MonsterAppearance? appearance, AttackType basicAttack = AttackType.Physical) =>
        new("teste", "Teste", 1, 1, MonsterBehavior.Aggressive, BasicAttack: basicAttack, Appearance: appearance);

    private static MonsterAppearance LayeredWith(CharacterAnimation attack) =>
        MonsterAppearance.Layered("body/bodies/skeleton", "head/heads/skeleton/adult", [], attack);

    [Fact]
    public void Resolve_NullMonster_IsTheCircle()
    {
        Assert.Equal(MonsterVisualKind.Circle, MonsterVisuals.Resolve(null).Kind);
    }

    [Fact]
    public void Resolve_WithoutAppearance_IsTheCircle()
    {
        var visual = MonsterVisuals.Resolve(Monster(null));

        Assert.Equal(MonsterVisualKind.Circle, visual.Kind);
        Assert.Null(visual.Composition);
        Assert.Null(visual.Creature);
    }

    [Fact]
    public void Resolve_UnknownCreature_IsTheCircle()
    {
        Assert.Equal(MonsterVisualKind.Circle, MonsterVisuals.Resolve(Monster(MonsterAppearance.OfCreature("dragao"))).Kind);
    }

    [Fact]
    public void Resolve_InvalidBody_IsTheCircle()
    {
        var appearance = MonsterAppearance.Layered("body/bodies/troll", "head/heads/skeleton/adult", [], CharacterAnimation.Slash);

        Assert.Equal(MonsterVisualKind.Circle, MonsterVisuals.Resolve(Monster(appearance)).Kind);
    }

    [Fact]
    public void Resolve_KnownCreature_IsTheCreatureSheet()
    {
        var visual = MonsterVisuals.Resolve(Monster(MonsterAppearance.OfCreature(CreatureSheets.Golem)));

        Assert.Equal(MonsterVisualKind.Creature, visual.Kind);
        Assert.Equal(CreatureSheets.Golem, visual.Creature?.Id);
        Assert.Null(visual.Composition);
    }

    [Fact]
    public void Resolve_Layered_IsTheComposition()
    {
        var visual = MonsterVisuals.Resolve(Monster(LayeredWith(CharacterAnimation.Slash)));

        Assert.Equal(MonsterVisualKind.Layered, visual.Kind);
        Assert.Equal("body/bodies/skeleton", visual.Composition?.Layers[0].PieceId);
        Assert.Null(visual.Creature);
    }

    [Theory]
    [InlineData(CharacterAnimation.Slash)]
    [InlineData(CharacterAnimation.Thrust)]
    [InlineData(CharacterAnimation.Shoot)]
    [InlineData(CharacterAnimation.Spellcast)]
    public void AttackAnimation_IsTheOneOfTheAppearance(CharacterAnimation attack)
    {
        Assert.Equal(attack, MonsterVisuals.AttackAnimation(Monster(LayeredWith(attack))));
    }

    [Fact]
    public void AttackAnimation_WithoutLayeredAppearance_IsSlash()
    {
        Assert.Equal(CharacterAnimation.Slash, MonsterVisuals.AttackAnimation(Monster(null)));
        Assert.Equal(
            CharacterAnimation.Slash, MonsterVisuals.AttackAnimation(Monster(MonsterAppearance.OfCreature(CreatureSheets.Boar))));
    }

    [Theory]
    [InlineData(CharacterAnimation.Slash)]
    [InlineData(CharacterAnimation.Thrust)]
    [InlineData(CharacterAnimation.Shoot)]
    [InlineData(CharacterAnimation.Spellcast)]
    public void ProjectileFor_MagicBasicAttack_IsMagic(CharacterAnimation attack)
    {
        Assert.Equal(ProjectileKind.Magic, MonsterVisuals.ProjectileFor(Monster(LayeredWith(attack), AttackType.Magic)));
    }

    [Fact]
    public void ProjectileFor_MagicCreatureOrCircle_IsMagic()
    {
        Assert.Equal(ProjectileKind.Magic, MonsterVisuals.ProjectileFor(Monster(null, AttackType.Magic)));
        Assert.Equal(
            ProjectileKind.Magic,
            MonsterVisuals.ProjectileFor(Monster(MonsterAppearance.OfCreature(CreatureSheets.Rabbit), AttackType.Magic)));
    }

    [Theory]
    [InlineData(CharacterAnimation.Shoot)]
    [InlineData(CharacterAnimation.Thrust)]
    public void ProjectileFor_ShootOrThrust_IsPierce(CharacterAnimation attack)
    {
        Assert.Equal(ProjectileKind.Pierce, MonsterVisuals.ProjectileFor(Monster(LayeredWith(attack))));
    }

    [Theory]
    [InlineData(CharacterAnimation.Slash)]
    [InlineData(CharacterAnimation.Spellcast)]
    public void ProjectileFor_OtherPhysicalAttacks_IsImpact(CharacterAnimation attack)
    {
        Assert.Equal(ProjectileKind.Impact, MonsterVisuals.ProjectileFor(Monster(LayeredWith(attack))));
    }

    [Fact]
    public void ProjectileFor_CreatureCircleAndNull_IsImpact()
    {
        Assert.Equal(
            ProjectileKind.Impact, MonsterVisuals.ProjectileFor(Monster(MonsterAppearance.OfCreature(CreatureSheets.Golem))));
        Assert.Equal(ProjectileKind.Impact, MonsterVisuals.ProjectileFor(Monster(null)));
        Assert.Equal(ProjectileKind.Impact, MonsterVisuals.ProjectileFor(null));
    }

    [Theory]
    [InlineData("saqueador-arqueiro", ProjectileKind.Pierce)]
    [InlineData("besteiro-morto", ProjectileKind.Pierce)]
    [InlineData("acolito-do-culto", ProjectileKind.Magic)]
    [InlineData("arauto-cinzento", ProjectileKind.Magic)]
    [InlineData("saqueador", ProjectileKind.Impact)]
    [InlineData("cavaleiro-morto", ProjectileKind.Impact)]
    [InlineData("guardiao-de-pedra", ProjectileKind.Impact)]
    public void ProjectileFor_RealMonsters(string id, ProjectileKind expected)
    {
        Assert.True(TestGameData.Real.TryGetMonster(id, out var monster));

        Assert.Equal(expected, MonsterVisuals.ProjectileFor(monster));
    }
}
