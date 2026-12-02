using System.Text.Json.Nodes;
using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Os dados reais de <c>data/</c> com as missões de teste de
/// <c>GameData/missoes-de-teste/</c> somadas: os monstros, os NPCs, os nós de
/// diálogo e as missões de teste entram depois dos reais em cada arquivo.
/// Carregados uma vez pelo <see cref="GameDataLoader"/> (como o
/// <see cref="TestSkills"/>). As missões de teste nunca aparecem no jogo.
/// </summary>
public static class TestQuests
{
    private static readonly Lazy<GameData> Loaded = new(() =>
    {
        var result = GameDataLoader.Load(Files());
        return result.Data
            ?? throw new InvalidOperationException(
                "Missões de teste inválidas: " + string.Join(Environment.NewLine, result.Errors));
    });

    /// <summary>Pasta das missões de teste na saída dos testes.</summary>
    public static string Dir => Path.Combine(AppContext.BaseDirectory, "GameData", "missoes-de-teste");

    /// <summary>Dados reais com as missões de teste.</summary>
    public static GameData Data => Loaded.Value;

    /// <summary>A missão de teste pelo id.</summary>
    public static QuestData Get(string id) =>
        Data.TryGetQuest(id, out var quest) ? quest : throw new ArgumentException($"Missão de teste '{id}' não existe.", nameof(id));

    /// <summary>
    /// Os arquivos reais com as coleções de teste somadas em
    /// <c>monsters.json</c>, <c>npcs.json</c>, <c>dialogs.json</c> e <c>quests.json</c>.
    /// </summary>
    public static Dictionary<string, string> Files()
    {
        var files = TestSkills.Files(File.ReadAllText(Path.Combine(TestGameData.DataDir, "skills.json")));
        foreach (var collection in new[] { "monsters", "npcs", "dialogs", "quests" })
        {
            var name = collection + ".json";
            var real = Path.Combine(TestGameData.DataDir, name);
            files[name] = Merge(collection, File.ReadAllText(real), File.ReadAllText(Path.Combine(Dir, name)));
        }

        return files;
    }

    /// <summary>Junta a coleção do arquivo de teste depois da do arquivo real.</summary>
    private static string Merge(string collection, string realJson, string testJson)
    {
        var real = JsonNode.Parse(realJson)!.AsObject();
        var list = real[collection]!.AsArray();
        foreach (var item in JsonNode.Parse(testJson)![collection]!.AsArray().ToArray())
        {
            list.Add(item!.DeepClone());
        }

        return real.ToJsonString();
    }
}
