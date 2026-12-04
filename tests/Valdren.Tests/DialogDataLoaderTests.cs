using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Carga de <c>data/dialogs.json</c> e <c>data/npcs.json</c> pelo
/// <see cref="GameDataLoader"/>: os demais arquivos são os reais, e cada teste
/// troca os nós e os NPCs. Cada recusa sai no padrão
/// <c>arquivo: id: campo: mensagem</c>.
/// </summary>
public class DialogDataLoaderTests
{
    private const string Exit = """{ "text": "Sair", "action": "fechar" }""";

    private static string DialogsJson(params string[] nodes) =>
        $$"""{ "provisorio": true, "dialogs": [ {{string.Join(", ", nodes)}} ] }""";

    private static string NpcsJson(params string[] npcs) =>
        $$"""{ "provisorio": true, "npcs": [ {{string.Join(", ", npcs)}} ] }""";

    private static string Node(string id, params string[] choices) =>
        $$"""{ "id": "{{id}}", "text": "Fala de {{id}}.", "choices": [ {{string.Join(", ", choices)}} ] }""";

    private static GameDataLoadResult Load(string dialogs, string? npcs = null, string? quests = null)
    {
        var files = TestSkills.Files(File.ReadAllText(Path.Combine(TestGameData.DataDir, "skills.json")));
        files["dialogs.json"] = dialogs;
        files["npcs.json"] = npcs ?? NpcsJson();

        // As missões reais apontam para NPCs que estes testes trocam: sem missões, por padrão.
        files["quests.json"] = quests ?? GameDataLoaderTests.EmptyQuests;
        return GameDataLoader.Load(files);
    }

    /// <summary>Um <c>quests.json</c> com a missão <c>entrega</c>, dada e recebida pelo NPC <c>ferreira</c>.</summary>
    private const string OneQuest = """
        {
          "provisorio": true,
          "quests": [
            {
              "id": "entrega", "name": "Entrega", "category": "secundaria",
              "offerText": "Oferta.", "progressText": "Andamento.", "completionText": "Conclusão.",
              "giverNpcId": "ferreira", "receiverNpcId": "ferreira", "minLevel": 1,
              "objectives": [ { "type": "falar", "npcId": "ferreira" } ]
            }
          ]
        }
        """;

    private static readonly string Ferreira = NpcsJson("""{ "id": "ferreira", "name": "Ferreira", "dialog": "a" }""");

    /// <summary>Carga com um nó <c>a</c> só, a escolha dada e uma saída, o NPC <c>ferreira</c> e a missão <c>entrega</c>.</summary>
    private static GameDataLoadResult LoadQuestChoice(string choice) =>
        Load(DialogsJson(Node("a", choice, Exit)), Ferreira, OneQuest);

    /// <summary>Carga com um nó <c>a</c> só, com a escolha dada e uma saída livre depois.</summary>
    private static GameDataLoadResult LoadChoice(string choice) => Load(DialogsJson(Node("a", choice, Exit)));

    private static string SingleError(GameDataLoadResult result)
    {
        Assert.False(result.Success);
        Assert.Null(result.Data);
        return Assert.Single(result.Errors.Select(e => e.ToString()));
    }

    [Fact]
    public void Specs_AreLoadedLastInOrder()
    {
        Assert.Equal(
            ["classes", "monsters", "levels", "skills", "items", "dialogs", "npcs", "quests", "appearance"],
            GameDataLoader.DefaultSpecs.Select(s => s.Collection));
        Assert.Equal("dialogs.json", GameDataLoader.DialogsSpec.FileName);
        Assert.Equal("npcs.json", GameDataLoader.NpcsSpec.FileName);
    }

    [Fact]
    public void Valid_BuildsNodesAndNpcsInFileOrder()
    {
        var result = Load(
            DialogsJson(
                Node(
                    "inicio",
                    """{ "text": "Mais", "next": "fim" }""",
                    """{ "text": "Nível", "next": "inicio", "minLevel": 5 }""",
                    """{ "text": "Mago", "action": "fechar", "classId": "mago" }""",
                    Exit),
                Node("fim", """{ "text": "Voltar", "next": "inicio" }""", Exit)),
            NpcsJson("""{ "id": "ferreira", "name": "Ferreira", "dialog": "inicio" }"""));

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal(["inicio", "fim"], result.Data.Dialogs.Select(d => d.Id));
        Assert.True(result.Data.TryGetDialog("inicio", out var start));
        Assert.Equal("Fala de inicio.", start.Text);
        Assert.Equal(
            new[]
            {
                new DialogChoiceData("Mais", NextNodeId: "fim"),
                new DialogChoiceData("Nível", NextNodeId: "inicio", MinLevel: 5),
                new DialogChoiceData("Mago", ActionId: "fechar", ClassId: "mago"),
                new DialogChoiceData("Sair", ActionId: "fechar"),
            },
            start.Choices);
        Assert.Equal(new NpcData("ferreira", "Ferreira", "inicio"), Assert.Single(result.Data.Npcs));
        Assert.True(result.Data.TryGetNpc("ferreira", out _));
        Assert.False(result.Data.TryGetNpc("Ferreira", out _));
        Assert.False(result.Data.TryGetDialog(null, out _));
    }

    [Fact]
    public void Npc_DialogThatDoesNotExist_IsRefused()
    {
        var result = Load(
            DialogsJson(Node("a", Exit)),
            NpcsJson("""{ "id": "ferreira", "name": "Ferreira", "dialog": "sumido" }"""));

        Assert.Equal("npcs.json: ferreira: dialog: id 'sumido' não existe em dialogs.json", SingleError(result));
    }

    [Fact]
    public void Npc_MissingName_IsRefused()
    {
        var result = Load(DialogsJson(Node("a", Exit)), NpcsJson("""{ "id": "ferreira", "dialog": "a" }"""));

        Assert.Equal("npcs.json: ferreira: name: campo obrigatório ausente", SingleError(result));
    }

    [Fact]
    public void Npc_KindNames_FollowTheEnumOrder()
    {
        Assert.Equal(["pessoa", "quadro"], GameDataLoader.NpcKindNames);
        Assert.Equal(0, (int)NpcKind.Person);
        Assert.Equal(1, (int)NpcKind.NoticeBoard);
    }

    [Fact]
    public void Npc_WithoutKind_IsAPerson()
    {
        var result = Load(DialogsJson(Node("a", Exit)), Ferreira);

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal(NpcKind.Person, Assert.Single(result.Data.Npcs).Kind);
    }

    [Theory]
    [InlineData("pessoa", NpcKind.Person)]
    [InlineData("quadro", NpcKind.NoticeBoard)]
    public void Npc_Kind_IsRead(string kind, NpcKind expected)
    {
        var result = Load(
            DialogsJson(Node("a", Exit)),
            NpcsJson($$"""{ "id": "aviso", "name": "Aviso", "kind": "{{kind}}", "dialog": "a" }"""));

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal(new NpcData("aviso", "Aviso", "a", expected), Assert.Single(result.Data.Npcs));
    }

    [Fact]
    public void Npc_UnknownKind_IsRefused()
    {
        var result = Load(
            DialogsJson(Node("a", Exit)),
            NpcsJson("""{ "id": "aviso", "name": "Aviso", "kind": "placa", "dialog": "a" }"""));

        Assert.Equal("npcs.json: aviso: kind: valor 'placa' não é pessoa nem quadro", SingleError(result));
    }

    [Fact]
    public void Npc_KindNotText_IsRefused()
    {
        var result = Load(
            DialogsJson(Node("a", Exit)),
            NpcsJson("""{ "id": "aviso", "name": "Aviso", "kind": 1, "dialog": "a" }"""));

        Assert.Equal("npcs.json: aviso: kind: esperado texto, veio número", SingleError(result));
    }

    [Fact]
    public void Choice_NextThatDoesNotExist_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices[0].next: id 'sumido' não existe em dialogs.json",
            SingleError(LoadChoice("""{ "text": "Ir", "next": "sumido" }""")));
    }

    [Fact]
    public void Choice_UnknownAction_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices[0].action: valor 'vender' não é fechar, ensinar-skill, aceitar_missao, entregar_missao nem curar",
            SingleError(LoadChoice("""{ "text": "Vender", "action": "vender" }""")));
    }

    [Theory]
    [InlineData("aceitar_missao")]
    [InlineData("entregar_missao")]
    public void Choice_QuestAction_ReadsTheQuestId(string action)
    {
        var result = LoadQuestChoice($$"""{ "text": "Missão", "action": "{{action}}", "questId": "entrega" }""");

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.True(result.Data.TryGetDialog("a", out var node));
        var choice = node.Choices[0];
        Assert.Equal(new DialogChoiceData("Missão", ActionId: action, QuestId: "entrega"), choice);
        Assert.True(choice.HasCondition);
    }

    [Theory]
    [InlineData("aceitar_missao")]
    [InlineData("entregar_missao")]
    public void Choice_QuestActionWithoutQuestId_IsRefused(string action)
    {
        Assert.Equal(
            $"dialogs.json: a: choices[0].questId: a ação {action} precisa de questId",
            SingleError(LoadQuestChoice($$"""{ "text": "Missão", "action": "{{action}}" }""")));
    }

    [Theory]
    [InlineData("""{ "text": "Sair", "action": "fechar", "questId": "entrega" }""")]
    [InlineData("""{ "text": "Ir", "next": "a", "questId": "entrega" }""")]
    public void Choice_QuestIdWithoutQuestAction_IsRefused(string choice)
    {
        Assert.Equal(
            "dialogs.json: a: choices[0].questId: questId só vale com as ações aceitar_missao e entregar_missao",
            SingleError(LoadQuestChoice(choice)));
    }

    [Fact]
    public void Choice_QuestIdThatDoesNotExist_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices[0].questId: id 'sumida' não existe em quests.json",
            SingleError(LoadQuestChoice("""{ "text": "Missão", "action": "aceitar_missao", "questId": "sumida" }""")));
    }

    [Fact]
    public void Choice_QuestIdNotText_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices[0].questId: esperado texto, veio número",
            SingleError(LoadQuestChoice("""{ "text": "Missão", "action": "aceitar_missao", "questId": 3 }""")));
    }

    [Fact]
    public void Node_OnlyQuestChoices_HasNoUnconditionalChoice()
    {
        var result = Load(
            DialogsJson(Node(
                "a",
                """{ "text": "Aceitar", "action": "aceitar_missao", "questId": "entrega" }""",
                """{ "text": "Entregar", "action": "entregar_missao", "questId": "entrega" }""")),
            Ferreira,
            OneQuest);

        Assert.Equal(
            "dialogs.json: a: choices: o nó precisa de pelo menos uma escolha sem condição",
            SingleError(result));
    }

    [Fact]
    public void Choice_TeachSkill_ReadsTheSkillId()
    {
        var result = LoadChoice(
            """{ "text": "Aprender", "action": "ensinar-skill", "skillId": "talho-firme", "classId": "dk" }""");

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.True(result.Data.TryGetDialog("a", out var node));
        Assert.Equal(
            new DialogChoiceData("Aprender", ActionId: DialogActionIds.TeachSkill, ClassId: "dk", SkillId: "talho-firme"),
            node.Choices[0]);
    }

    [Fact]
    public void Choice_TeachSkillWithoutSkillId_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices[0].skillId: a ação ensinar-skill precisa de skillId",
            SingleError(LoadChoice("""{ "text": "Aprender", "action": "ensinar-skill" }""")));
    }

    [Fact]
    public void Choice_SkillIdWithAnotherAction_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices[0].skillId: skillId só vale com a ação ensinar-skill",
            SingleError(LoadChoice("""{ "text": "Sair", "action": "fechar", "skillId": "talho-firme" }""")));
    }

    [Fact]
    public void Choice_SkillIdWithNext_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices[0].skillId: skillId só vale com a ação ensinar-skill",
            SingleError(LoadChoice("""{ "text": "Ir", "next": "a", "skillId": "talho-firme" }""")));
    }

    [Fact]
    public void Choice_SkillIdThatDoesNotExist_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices[0].skillId: id 'golpe-sumido' não existe em skills.json",
            SingleError(LoadChoice("""{ "text": "Aprender", "action": "ensinar-skill", "skillId": "golpe-sumido" }""")));
    }

    [Fact]
    public void Choice_SkillIdNotText_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices[0].skillId: esperado texto, veio número",
            SingleError(LoadChoice("""{ "text": "Aprender", "action": "ensinar-skill", "skillId": 3 }""")));
    }

    [Fact]
    public void Choice_WithNextAndAction_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices[0]: a escolha precisa de next ou action, não dos dois",
            SingleError(LoadChoice("""{ "text": "Ir", "next": "a", "action": "fechar" }""")));
    }

    [Fact]
    public void Choice_WithoutNextOrAction_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices[0]: a escolha precisa de next ou action",
            SingleError(LoadChoice("""{ "text": "Nada" }""")));
    }

    [Theory]
    [InlineData("0", "0 é menor que o mínimo 1")]
    [InlineData("31", "31 é maior que o máximo 30")]
    [InlineData("\"5\"", "esperado número inteiro, veio texto")]
    public void Choice_MinLevelOutOfRange_IsRefused(string value, string message)
    {
        Assert.Equal(
            $"dialogs.json: a: choices[0].minLevel: {message}",
            SingleError(LoadChoice($$"""{ "text": "Nível", "next": "a", "minLevel": {{value}} }""")));
    }

    [Fact]
    public void Choice_ClassIdThatDoesNotExist_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices[0].classId: id 'paladino' não existe em classes.json",
            SingleError(LoadChoice("""{ "text": "Classe", "next": "a", "classId": "paladino" }""")));
    }

    [Theory]
    [InlineData("\"\"", "texto vazio")]
    [InlineData("\"   \"", "texto vazio")]
    [InlineData("3", "esperado texto, veio número")]
    public void Choice_InvalidText_IsRefused(string value, string message)
    {
        Assert.Equal(
            $"dialogs.json: a: choices[0].text: {message}",
            SingleError(LoadChoice($$"""{ "text": {{value}}, "next": "a" }""")));
    }

    [Fact]
    public void Choice_MissingText_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices[0].text: campo obrigatório ausente",
            SingleError(LoadChoice("""{ "next": "a" }""")));
    }

    [Fact]
    public void Choice_UnknownField_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices[0].cor: campo desconhecido",
            SingleError(LoadChoice("""{ "text": "Ir", "next": "a", "cor": "azul" }""")));
    }

    [Fact]
    public void Node_WithoutUnconditionalChoice_IsRefused()
    {
        var result = Load(DialogsJson(Node(
            "a",
            """{ "text": "Nível", "action": "fechar", "minLevel": 2 }""",
            """{ "text": "Mago", "action": "fechar", "classId": "mago" }""")));

        Assert.Equal(
            "dialogs.json: a: choices: o nó precisa de pelo menos uma escolha sem condição",
            SingleError(result));
    }

    [Fact]
    public void Node_EmptyChoices_IsRefused()
    {
        Assert.Equal("dialogs.json: a: choices: lista vazia", SingleError(Load(DialogsJson(Node("a")))));
    }

    [Fact]
    public void Node_ChoicesNotObjects_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: choices: esperado lista de objetos, veio texto em [0]",
            SingleError(Load(DialogsJson(Node("a", "\"sair\"")))));
    }

    [Fact]
    public void Node_MissingText_IsRefused()
    {
        Assert.Equal(
            "dialogs.json: a: text: campo obrigatório ausente",
            SingleError(Load(DialogsJson($$"""{ "id": "a", "choices": [ {{Exit}} ] }"""))));
    }

    [Fact]
    public void Cycles_BetweenNodes_AreAllowed()
    {
        var result = Load(DialogsJson(
            Node("a", """{ "text": "Ir", "next": "b" }""", Exit),
            Node("b", """{ "text": "Voltar", "next": "a" }""", Exit)));

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
    }
}
