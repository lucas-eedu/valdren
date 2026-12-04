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
    /// <c>levels.json</c>, <c>items.json</c>, <c>dialogs.json</c>,
    /// <c>npcs.json</c>, <c>quests.json</c> e <c>appearance.json</c>, com o <c>skills.json</c> dado. Os nós com a ação
    /// <c>ensinar-skill</c> (os dos mestres) e os NPCs que começam neles saem,
    /// porque o <c>skillId</c> deles aponta para as skills reais. Pelo mesmo
    /// motivo, o campo <c>startingSkill</c> sai das classes, o campo
    /// <c>skills</c> sai dos monstros reais, e o
    /// <c>selfSkillId</c> sai das fases dos chefes (as fases ficam com o chamado).
    /// </summary>
    public static Dictionary<string, string> Files(string skillsJson)
    {
        var (dialogs, npcs) = WithoutMasters(
            File.ReadAllText(Path.Combine(TestGameData.DataDir, "dialogs.json")),
            File.ReadAllText(Path.Combine(TestGameData.DataDir, "npcs.json")));
        return new(StringComparer.Ordinal)
        {
            ["classes.json"] = WithoutStartingSkill(File.ReadAllText(Path.Combine(TestGameData.DataDir, "classes.json"))),
            ["monsters.json"] = WithoutMonsterSkills(File.ReadAllText(Path.Combine(TestGameData.DataDir, "monsters.json"))),
            ["levels.json"] = File.ReadAllText(Path.Combine(TestGameData.DataDir, "levels.json")),
            ["skills.json"] = skillsJson,
            ["items.json"] = File.ReadAllText(Path.Combine(TestGameData.DataDir, "items.json")),
            ["dialogs.json"] = dialogs,
            ["npcs.json"] = npcs,
            ["quests.json"] = File.ReadAllText(Path.Combine(TestGameData.DataDir, "quests.json")),
            ["appearance.json"] = File.ReadAllText(Path.Combine(TestGameData.DataDir, "appearance.json")),
        };
    }

    /// <summary>
    /// Tira o campo <c>startingSkill</c> das classes (aponta para as skills reais).
    /// </summary>
    private static string WithoutStartingSkill(string classesJson)
    {
        var root = System.Text.Json.Nodes.JsonNode.Parse(classesJson)!.AsObject();
        foreach (var cls in root["classes"]!.AsArray())
        {
            cls!.AsObject().Remove("startingSkill");
        }

        return root.ToJsonString();
    }

    /// <summary>
    /// Tira o campo <c>skills</c> dos monstros e o <c>selfSkillId</c> das
    /// fases dos chefes (os dois apontam para as skills reais).
    /// </summary>
    private static string WithoutMonsterSkills(string monstersJson)
    {
        var root = System.Text.Json.Nodes.JsonNode.Parse(monstersJson)!.AsObject();
        foreach (var monster in root["monsters"]!.AsArray())
        {
            monster!.AsObject().Remove("skills");
            if (monster["phases"] is System.Text.Json.Nodes.JsonArray phases)
            {
                foreach (var phase in phases)
                {
                    phase!.AsObject().Remove("selfSkillId");
                }
            }
        }

        return root.ToJsonString();
    }

    /// <summary>Tira os nós com <c>ensinar-skill</c> e os NPCs que começam neles.</summary>
    private static (string Dialogs, string Npcs) WithoutMasters(string dialogsJson, string npcsJson)
    {
        var dialogs = System.Text.Json.Nodes.JsonNode.Parse(dialogsJson)!.AsObject();
        var nodes = dialogs["dialogs"]!.AsArray();
        var removed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in nodes.ToArray())
        {
            if (node!["choices"]!.AsArray().Any(c => (string?)c!["action"] == DialogActionIds.TeachSkill))
            {
                removed.Add((string)node["id"]!);
                nodes.Remove(node);
            }
        }

        var npcs = System.Text.Json.Nodes.JsonNode.Parse(npcsJson)!.AsObject();
        var npcList = npcs["npcs"]!.AsArray();
        foreach (var npc in npcList.ToArray())
        {
            if (removed.Contains((string)npc!["dialog"]!))
            {
                npcList.Remove(npc);
            }
        }

        return (dialogs.ToJsonString(), npcs.ToJsonString());
    }
}
