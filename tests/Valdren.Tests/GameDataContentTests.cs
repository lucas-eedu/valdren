using Valdren.Shared.Data;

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

    [Fact]
    public void Classes_AreTheFourOfTheBaseInDesignOrder()
    {
        Assert.Equal(
            new[]
            {
                new ClassData("dk", "DK", "Tanque e dano corpo a corpo", "Espada e escudo"),
                new ClassData("arqueiro", "Arqueiro", "Dano físico à distância", "Arco (duas mãos)"),
                new ClassData("mago", "Mago", "Dano mágico em área", "Cajado (duas mãos)"),
                new ClassData("healer", "Healer", "Cura e buffs", "Cetro e escudo"),
            },
            TestGameData.Real.Classes);
    }

    [Fact]
    public void Monsters_AreThoseOfPastosDoMoinho()
    {
        Assert.Equal(
            new[]
            {
                new MonsterData("coelho-de-chifre", "Coelho-de-chifre", 1, 2, MonsterBehavior.Passive),
                new MonsterData("javali-do-campo", "Javali do campo", 2, 4, MonsterBehavior.Defensive),
                new MonsterData("saqueador", "Saqueador", 2, 7, MonsterBehavior.Aggressive),
            },
            TestGameData.Real.Monsters);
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
        var dk = new ClassData("dk", "DK", "Papel", "Arma");

        Assert.Throws<ArgumentException>(() => new GameData([dk, dk], []));
    }
}
