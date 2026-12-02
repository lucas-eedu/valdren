using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Os dados reais de <c>data/</c>, copiados para a saída dos testes e
/// carregados uma vez pelo <see cref="GameDataLoader"/>.
/// </summary>
public static class TestGameData
{
    private static readonly Lazy<GameData> Loaded = new(() =>
    {
        var result = GameDataLoader.LoadDirectory(DataDir);
        return result.Data
            ?? throw new InvalidOperationException(
                "Dados de data/ inválidos: " + string.Join(Environment.NewLine, result.Errors));
    });

    /// <summary>Pasta <c>data/</c> na saída dos testes.</summary>
    public static string DataDir => Path.Combine(AppContext.BaseDirectory, "data");

    /// <summary>Os dados reais do jogo.</summary>
    public static GameData Real => Loaded.Value;

    /// <summary>
    /// O texto de <c>classes.json</c> sem o campo <c>startingEquipment</c> em
    /// nenhuma classe, para testes que trocam <c>items.json</c> por itens de teste.
    /// </summary>
    public static string ClassesWithoutStartingEquipment(string classesJson)
    {
        var root = System.Text.Json.Nodes.JsonNode.Parse(classesJson)!.AsObject();
        foreach (var cls in root["classes"]!.AsArray())
        {
            cls!.AsObject().Remove("startingEquipment");
        }

        return root.ToJsonString();
    }

    /// <summary>Os arquivos <c>.json</c> de <c>data/</c> (nome → texto), para montar variações dos dados reais.</summary>
    public static Dictionary<string, string> RealFiles() =>
        Directory.GetFiles(DataDir, "*.json")
            .ToDictionary(f => Path.GetFileName(f), File.ReadAllText, StringComparer.Ordinal);

    /// <summary>
    /// Tira de <c>quests.json</c> as missões com algum objetivo de um dos
    /// tipos dados (o nome do tipo no JSON, como <c>coletar</c> ou
    /// <c>ir_ate</c>) e, de <c>dialogs.json</c>, as escolhas que citam essas
    /// missões. Serve a testes que trocam itens ou zonas pelos de teste e não
    /// podem carregar as missões reais que dependem dos itens ou dos locais reais.
    /// </summary>
    /// <param name="files">Os arquivos (nome → texto); <c>quests.json</c> e <c>dialogs.json</c> são trocados.</param>
    /// <param name="objectiveTypes">Os tipos de objetivo que tiram a missão.</param>
    public static void RemoveQuestsWithObjectives(Dictionary<string, string> files, params string[] objectiveTypes) =>
        RemoveQuests(files, quest => HasObjective(quest, objectiveTypes));

    /// <summary>Se a missão (o elemento de <c>quests.json</c>) tem algum objetivo de um dos tipos dados.</summary>
    public static bool HasObjective(System.Text.Json.Nodes.JsonNode quest, params string[] objectiveTypes)
    {
        ArgumentNullException.ThrowIfNull(quest);
        return quest["objectives"]!.AsArray().Any(o => objectiveTypes.Contains((string?)o!["type"]));
    }

    /// <summary>
    /// Tira de <c>quests.json</c> as missões em que <paramref name="remove"/> é
    /// verdadeiro, junto com as que exigem (em <c>requiredQuests</c>, de forma
    /// transitiva) uma missão tirada, e, de <c>dialogs.json</c>, as escolhas
    /// que citam essas missões.
    /// </summary>
    public static void RemoveQuests(Dictionary<string, string> files, Func<System.Text.Json.Nodes.JsonNode, bool> remove)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(remove);

        var quests = System.Text.Json.Nodes.JsonNode.Parse(files["quests.json"])!.AsObject();
        var list = quests["quests"]!.AsArray();
        var removed = new HashSet<string>(StringComparer.Ordinal);
        bool RequiresRemoved(System.Text.Json.Nodes.JsonNode quest) =>
            quest["requiredQuests"] is System.Text.Json.Nodes.JsonArray required
            && required.Any(r => (string?)r is { } id && removed.Contains(id));

        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var quest in list.ToArray())
            {
                if (remove(quest!) || RequiresRemoved(quest!))
                {
                    removed.Add((string)quest!["id"]!);
                    list.Remove(quest);
                    changed = true;
                }
            }
        }

        var dialogs = System.Text.Json.Nodes.JsonNode.Parse(files["dialogs.json"])!.AsObject();
        foreach (var node in dialogs["dialogs"]!.AsArray())
        {
            var choices = node!["choices"]!.AsArray();
            foreach (var choice in choices.ToArray())
            {
                if ((string?)choice!["questId"] is { } questId && removed.Contains(questId))
                {
                    choices.Remove(choice);
                }
            }
        }

        files["quests.json"] = quests.ToJsonString();
        files["dialogs.json"] = dialogs.ToJsonString();
    }
}
