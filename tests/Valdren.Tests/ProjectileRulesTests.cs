using Valdren.Shared.Appearance;
using Valdren.Shared.Combat;
using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Tipo e viagem do golpe desenhado no cliente (#229), com os valores
/// provisórios de <c>docs/design/2026-12-04-valores-provisorios-combate-a-distancia.md</c>.
/// </summary>
public class ProjectileRulesTests
{
    private static string[] Empty() => [.. Enumerable.Repeat(string.Empty, 8)];

    private static LpcPiece? StartingWeapon(string classId)
    {
        Assert.True(TestGameData.Real.TryGetClass(classId, out var cls));
        var ids = Empty();
        ids[0] = cls.StartingEquipment![0];
        return CharacterLayers.Compose(ids, TestGameData.Real).Weapon;
    }

    [Theory]
    [InlineData(WeaponKind.Sword, ProjectileKind.Slash)]
    [InlineData(WeaponKind.Spear, ProjectileKind.Pierce)]
    [InlineData(WeaponKind.Bow, ProjectileKind.Pierce)]
    [InlineData(WeaponKind.Mace, ProjectileKind.Impact)]
    [InlineData(WeaponKind.Staff, ProjectileKind.Magic)]
    [InlineData(null, ProjectileKind.Impact)]
    public void BasicAttack_DependsOnTheWeapon(WeaponKind? weapon, ProjectileKind expected)
    {
        Assert.Equal(expected, ProjectileRules.ForBasicAttack(weapon));
    }

    [Fact]
    public void BasicAttack_PieceThatIsNotAWeapon_CountsAsNoWeapon()
    {
        Assert.True(LpcPieces.TryGet("shield/crusader", out var shield));

        Assert.Equal(ProjectileKind.Impact, ProjectileRules.ForBasicAttack(shield));
        Assert.Equal(ProjectileKind.Impact, ProjectileRules.ForBasicAttack((LpcPiece?)null));
    }

    [Theory]
    [InlineData("dk", ProjectileKind.Slash)]
    [InlineData("arqueiro", ProjectileKind.Pierce)]
    [InlineData("mago", ProjectileKind.Magic)]
    [InlineData("healer", ProjectileKind.Magic)]
    public void StartingWeapon_OfEachClass_GivesTheExpectedKind(string classId, ProjectileKind expected)
    {
        var weapon = StartingWeapon(classId);

        Assert.NotNull(weapon);
        Assert.Equal(LpcPieceKind.Weapon, weapon.Kind);
        Assert.Equal(expected, ProjectileRules.ForBasicAttack(weapon));
    }

    [Theory]
    [InlineData("talho-firme", ProjectileKind.Slash)]
    [InlineData("pancada-de-escudo", ProjectileKind.Slash)]
    [InlineData("flecha-certeira", ProjectileKind.Pierce)]
    [InlineData("disparo-rasteiro", ProjectileKind.Pierce)]
    [InlineData("flecha-rompe-guarda", ProjectileKind.Pierce)]
    [InlineData("seta-de-brasa", ProjectileKind.Magic)]
    [InlineData("circulo-de-brasas", ProjectileKind.Magic)]
    [InlineData("geada-rasteira", ProjectileKind.Magic)]
    [InlineData("lampejo-do-cetro", ProjectileKind.Magic)]
    public void Skill_OfEachClass_WithTheClassStartingWeapon(string skillId, ProjectileKind expected)
    {
        Assert.True(TestGameData.Real.TryGetSkill(skillId, out var skill));
        var weapon = StartingWeapon(skill.ClassId!)?.Weapon;

        Assert.Equal(expected, ProjectileRules.ForSkill(skill, weapon));
    }

    [Fact]
    public void Skill_EveryOffensiveClassSkill_IsCovered()
    {
        var covered = new[]
        {
            "talho-firme", "pancada-de-escudo", "flecha-certeira", "disparo-rasteiro", "flecha-rompe-guarda",
            "seta-de-brasa", "circulo-de-brasas", "geada-rasteira", "lampejo-do-cetro",
        };

        Assert.Equal(
            covered.Order(StringComparer.Ordinal),
            TestGameData.Real.Skills.Where(s => !s.IsMonsterSkill && s.IsOffensive).Select(s => s.Id).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(WeaponKind.Sword, ProjectileKind.Slash)]
    [InlineData(WeaponKind.Bow, ProjectileKind.Pierce)]
    [InlineData(WeaponKind.Spear, ProjectileKind.Pierce)]
    [InlineData(WeaponKind.Mace, ProjectileKind.Impact)]
    [InlineData(WeaponKind.Staff, ProjectileKind.Impact)]
    [InlineData(null, ProjectileKind.Impact)]
    public void Skill_PhysicalDamage_FollowsTheWeapon_StaffAndNoWeaponAreImpact(WeaponKind? weapon, ProjectileKind expected)
    {
        var skill = SkillWith(new SkillEffectData(SkillEffectType.Damage, AttackType.Physical, Power: 5));

        Assert.Equal(expected, ProjectileRules.ForSkill(skill, weapon));
    }

    [Theory]
    [InlineData(WeaponKind.Sword)]
    [InlineData(WeaponKind.Bow)]
    [InlineData(null)]
    public void Skill_MagicDamageOrOnlyDebuff_IsMagic(WeaponKind? weapon)
    {
        var magic = SkillWith(
            new SkillEffectData(SkillEffectType.Debuff, Stat: ModifiedStat.MagicDefense, Value: -1, DurationMs: 1000),
            new SkillEffectData(SkillEffectType.Damage, AttackType.Magic, Power: 5),
            new SkillEffectData(SkillEffectType.Damage, AttackType.Physical, Power: 5));
        var debuff = SkillWith(
            new SkillEffectData(SkillEffectType.Debuff, Stat: ModifiedStat.MagicDefense, Value: -1, DurationMs: 1000));

        Assert.Equal(ProjectileKind.Magic, ProjectileRules.ForSkill(magic, weapon));
        Assert.Equal(ProjectileKind.Magic, ProjectileRules.ForSkill(debuff, weapon));
    }

    [Fact]
    public void Skill_MonsterSkills_WithoutWeapon()
    {
        Assert.True(TestGameData.Real.TryGetSkill("lanca-de-cinza", out var spear));
        Assert.True(TestGameData.Real.TryGetSkill("marca-da-fraqueza", out var mark));

        Assert.Equal(ProjectileKind.Magic, ProjectileRules.ForSkill(spear, null));
        Assert.Equal(ProjectileKind.Magic, ProjectileRules.ForSkill(mark, null));
    }

    [Theory]
    [InlineData(0f, 60)]
    [InlineData(-5f, 60)]
    [InlineData(float.NaN, 60)]
    [InlineData(10f, 60)]
    [InlineData(36f, 60)]
    [InlineData(37f, 62)]
    [InlineData(96f, 160)]
    [InlineData(192f, 320)]
    [InlineData(210f, 350)]
    [InlineData(600f, 350)]
    [InlineData(float.PositiveInfinity, 350)]
    public void TravelMs_FollowsTheSpeedWithinTheLimits(float distance, int expected)
    {
        Assert.Equal(expected, ProjectileRules.TravelMs(distance));
    }

    [Fact]
    public void TravelMs_ArrivesBeforeTheFastestBasicAttack()
    {
        var fastest = TestGameData.Real.Classes.Min(c => c.Level1.AttackIntervalMs);

        Assert.True(ProjectileRules.MaxTravelMs < fastest);
    }

    [Fact]
    public void Colors_AreDistinctPerKind()
    {
        var colors = Enum.GetValues<ProjectileKind>().Select(ProjectileRules.ColorOf).ToArray();

        Assert.Equal(colors.Length, colors.Distinct().Count());
        Assert.Equal(0xE8EEF8u, ProjectileRules.ColorOf(ProjectileKind.Slash));
        Assert.Equal(0xF0D890u, ProjectileRules.ColorOf(ProjectileKind.Pierce));
        Assert.Equal(0xE09050u, ProjectileRules.ColorOf(ProjectileKind.Impact));
        Assert.Equal(0x8FB8FFu, ProjectileRules.ColorOf(ProjectileKind.Magic));
    }

    private static SkillData SkillWith(params SkillEffectData[] effects) =>
        new("teste", "Teste", "Teste", "dk", 1, 0, 0, 3, SkillTargetType.Enemy, 0, effects);
}
