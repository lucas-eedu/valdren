using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Stats;

namespace Valdren.Tests;

/// <summary>
/// Conteúdo dos arquivos reais de <c>data/</c>: as classes da tabela
/// **decidida** de <c>docs/design/2026-11-30-base-do-jogo.md</c> e os monstros
/// dos Pastos do Moinho de <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c>.
/// </summary>
public class GameDataContentTests
{
    [Fact]
    public void RealDataFiles_LoadWithoutErrors()
    {
        var result = GameDataLoader.LoadDirectory(TestGameData.DataDir);

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void RealDataFiles_AreMarkedProvisional()
    {
        foreach (var file in new[] { "classes.json", "monsters.json" })
        {
            var text = File.ReadAllText(Path.Combine(TestGameData.DataDir, file));
            using var document = System.Text.Json.JsonDocument.Parse(text);
            Assert.True(document.RootElement.GetProperty("provisorio").GetBoolean(), file);
        }
    }

    /// <summary>
    /// As quatro classes com os atributos provisórios de
    /// <c>docs/design/2026-12-02-valores-provisorios-atributos.md</c>.
    /// </summary>
    public static ClassData[] ExpectedClasses { get; } =
    [
        new ClassData(
            "dk", "DK", "Tanque e dano corpo a corpo", "Espada e escudo",
            new CharacterStats(120, 30, 12, 2, 10, 6, 1500, 1, 20, 5),
            new CharacterStats(14, 3, 3, 1, 3, 2, 0, 0, 3, 1),
            AttackType.Physical),
        new ClassData(
            "arqueiro", "Arqueiro", "Dano físico à distância", "Arco (duas mãos)",
            new CharacterStats(90, 40, 14, 2, 6, 5, 1200, 6, 15, 6),
            new CharacterStats(10, 4, 4, 1, 2, 2, 0, 0, 2, 1),
            AttackType.Physical),
        new ClassData(
            "mago", "Mago", "Dano mágico em área", "Cajado (duas mãos)",
            new CharacterStats(70, 80, 4, 16, 4, 8, 1600, 5, 10, 15),
            new CharacterStats(8, 10, 1, 4, 1, 3, 0, 0, 2, 3),
            AttackType.Magic),
        new ClassData(
            "healer", "Healer", "Cura e buffs", "Cetro e escudo",
            new CharacterStats(85, 70, 6, 10, 6, 10, 1400, 4, 12, 14),
            new CharacterStats(9, 9, 2, 3, 2, 4, 0, 0, 2, 3),
            AttackType.Magic),
    ];

    [Theory]
    [InlineData("dk", AttackType.Physical)]
    [InlineData("arqueiro", AttackType.Physical)]
    [InlineData("mago", AttackType.Magic)]
    [InlineData("healer", AttackType.Magic)]
    public void Classes_HaveTheProvisionalBasicAttackType(string classId, AttackType expected)
    {
        Assert.True(TestGameData.Real.TryGetClass(classId, out var cls));
        Assert.Equal(expected, cls.BasicAttack);
    }

    [Fact]
    public void Classes_AreTheFourOfTheBaseInDesignOrderWithTheirStats()
    {
        Assert.Equal(ExpectedClasses, TestGameData.Real.Classes);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(30)]
    public void Classes_StatsFollowTheRoles(int level)
    {
        var stats = TestGameData.Real.Classes.ToDictionary(c => c.Id, c => StatCalculator.Compute(c, level));
        string Top(Func<CharacterStats, int> pick) =>
            Assert.Single(stats, s => pick(s.Value) == stats.Values.Max(pick)).Key;

        Assert.Equal("dk", Top(s => s.MaxHp));
        Assert.Equal("dk", Top(s => s.PhysicalDefense));
        Assert.Equal("arqueiro", Top(s => s.PhysicalAttack));
        Assert.Equal("arqueiro", Top(s => s.AttackRangeTiles));
        Assert.Equal("mago", Top(s => s.MagicAttack));
        Assert.Equal("mago", Top(s => s.MaxMp));
        Assert.Equal("healer", Top(s => s.MagicDefense));
        Assert.Equal("healer", stats.OrderByDescending(s => s.Value.MaxMp).ElementAt(1).Key);
    }

    /// <summary>
    /// Os três monstros dos Pastos do Moinho com os números provisórios de
    /// <c>docs/design/2026-12-02-valores-provisorios-monstros.md</c>.
    /// </summary>
    [Fact]
    public void Monsters_AreThoseOfPastosDoMoinho()
    {
        Assert.Equal(
            new[]
            {
                new MonsterData(
                    "coelho-de-chifre", "Coelho-de-chifre", 1, 2, MonsterBehavior.Passive,
                    new CharacterStats(30, 1, 2, 0, 2, 1, 2000, 1, 0, 0),
                    new CharacterStats(6, 0, 1, 0, 1, 1, 0, 0, 0, 0),
                    AttackType.Physical, 300, 0, 10, 20000, 6, 2),
                new MonsterData(
                    "javali-do-campo", "Javali do campo", 2, 4, MonsterBehavior.Defensive,
                    new CharacterStats(50, 1, 10, 0, 3, 2, 1800, 1, 0, 0),
                    new CharacterStats(10, 0, 3, 0, 1, 1, 0, 0, 0, 0),
                    AttackType.Physical, 350, 0, 10, 30000, 15, 4),
                new MonsterData(
                    "saqueador", "Saqueador", 2, 7, MonsterBehavior.Aggressive,
                    new CharacterStats(45, 1, 11, 0, 4, 3, 1600, 1, 0, 0),
                    new CharacterStats(8, 0, 3, 0, 1, 1, 0, 0, 0, 0),
                    AttackType.Physical, 300, 5, 12, 45000, 20, 5),
            },
            TestGameData.Real.Monsters);
    }

    [Theory]
    [InlineData("coelho-de-chifre", 1, 30, 2, 2, 1, 6)]
    [InlineData("javali-do-campo", 2, 60, 13, 4, 3, 19)]
    [InlineData("saqueador", 2, 53, 14, 5, 4, 25)]
    [InlineData("saqueador", 7, 93, 29, 10, 9, 50)]
    public void Monsters_StatsAndExperienceAtLevel(
        string id, int level, int maxHp, int physicalAttack, int physicalDefense, int magicDefense, long experience)
    {
        Assert.True(TestGameData.Real.TryGetMonster(id, out var monster));

        var stats = monster.StatsAt(level);

        Assert.Equal(
            (maxHp, 1, physicalAttack, physicalDefense, magicDefense, 0, 0),
            (stats.MaxHp, stats.MaxMp, stats.PhysicalAttack, stats.PhysicalDefense, stats.MagicDefense, stats.HpRegenTenths, stats.MpRegenTenths));
        Assert.Equal(experience, monster.ExperienceAt(level));
    }

    [Theory]
    [InlineData("dk")]
    [InlineData("arqueiro")]
    [InlineData("mago")]
    [InlineData("healer")]
    public void IsClass_AcceptsEveryClassId(string classId)
    {
        Assert.True(TestGameData.Real.IsClass(classId));
        Assert.True(TestGameData.Real.TryGetClass(classId, out var found));
        Assert.Equal(found.Name, TestGameData.Real.ClassDisplayName(classId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("DK")]
    [InlineData("Mago")]
    [InlineData("guerreiro")]
    public void IsClass_RefusesUnknownOrOtherCase(string? classId)
    {
        Assert.False(TestGameData.Real.IsClass(classId));
        Assert.False(TestGameData.Real.TryGetClass(classId, out _));
    }

    [Fact]
    public void ClassDisplayName_UnknownClass_IsTheIdItself()
    {
        Assert.Equal("guerreiro", TestGameData.Real.ClassDisplayName("guerreiro"));
    }

    [Fact]
    public void TryGetMonster_FindsByExactId()
    {
        Assert.True(TestGameData.Real.TryGetMonster("saqueador", out var found));
        Assert.Equal("Saqueador", found.Name);
        Assert.False(TestGameData.Real.TryGetMonster("Saqueador", out _));
        Assert.False(TestGameData.Real.TryGetMonster(null, out _));
    }

    [Fact]
    public void GameData_RepeatedId_IsRefused()
    {
        var dk = new ClassData("dk", "DK", "Papel", "Arma", CharacterStats.Zero, CharacterStats.Zero);

        Assert.Throws<ArgumentException>(() => new GameData([dk, dk], []));
    }
}
