using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Os dados reais de <c>data/</c> (classes, monstros, níveis) com as skills
/// de teste de <c>GameData/skills-de-teste/skills.json</c> no lugar de
/// <c>data/skills.json</c>, carregados uma vez pelo <see cref="GameDataLoader"/>.
/// As skills de teste nunca aparecem no jogo.
/// </summary>
public static class TestSkills
{
    private static readonly Lazy<GameData> Loaded = new(() =>
    {
        var result = GameDataLoader.Load(Files(File.ReadAllText(SkillsPath)));
        return result.Data
            ?? throw new InvalidOperationException(
                "Skills de teste inválidas: " + string.Join(Environment.NewLine, result.Errors));
    });

    /// <summary>Caminho do arquivo das skills de teste na saída dos testes.</summary>
    public static string SkillsPath => Path.Combine(AppContext.BaseDirectory, "GameData", "skills-de-teste", "skills.json");

    /// <summary>Dados reais com as skills de teste.</summary>
    public static GameData Data => Loaded.Value;

    /// <summary>A skill de teste pelo id.</summary>
    public static SkillData Get(string id) =>
        Data.TryGetSkill(id, out var skill) ? skill : throw new ArgumentException($"Skill de teste '{id}' não existe.", nameof(id));

    /// <summary>
    /// Os arquivos reais de <c>classes.json</c>, <c>monsters.json</c>,
    /// <c>levels.json</c>, <c>items.json</c>, <c>dialogs.json</c> e
    /// <c>npcs.json</c>, com o <c>skills.json</c> dado.
    /// </summary>
    public static Dictionary<string, string> Files(string skillsJson) => new(StringComparer.Ordinal)
    {
        ["classes.json"] = File.ReadAllText(Path.Combine(TestGameData.DataDir, "classes.json")),
        ["monsters.json"] = File.ReadAllText(Path.Combine(TestGameData.DataDir, "monsters.json")),
        ["levels.json"] = File.ReadAllText(Path.Combine(TestGameData.DataDir, "levels.json")),
        ["skills.json"] = skillsJson,
        ["items.json"] = File.ReadAllText(Path.Combine(TestGameData.DataDir, "items.json")),
        ["dialogs.json"] = File.ReadAllText(Path.Combine(TestGameData.DataDir, "dialogs.json")),
        ["npcs.json"] = File.ReadAllText(Path.Combine(TestGameData.DataDir, "npcs.json")),
    };
}
