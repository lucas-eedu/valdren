using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Carga de <c>data/quests.json</c> pelo <see cref="GameDataLoader"/>: os
/// demais arquivos são os reais com os de <c>GameData/missoes-de-teste/</c>
/// somados (<see cref="TestQuests"/>), e cada teste troca as missões. Cada
/// recusa sai no padrão <c>quests.json: id: campo: problema</c>.
/// </summary>
public class QuestDataLoaderTests
{
    private const string Giver = "contratante-de-teste";

    private static string QuestsJson(params string[] quests) =>
        $$"""{ "provisorio": true, "quests": [ {{string.Join(", ", quests)}} ] }""";

    /// <summary>Uma missão válida com os campos dados no lugar dos padrões (texto JSON já formado).</summary>
    private static string Quest(
        string id = "q",
        string category = "\"secundaria\"",
        string giver = $"\"{Giver}\"",
        string minLevel = "1",
        string? required = null,
        string objectives = """[ { "type": "falar", "npcId": "vigia-de-teste" } ]""",
        string extra = "") =>
        $$"""
        {
          "id": "{{id}}", "name": "Missão {{id}}", "category": {{category}},
          "offerText": "Oferta.", "progressText": "Andamento.", "completionText": "Conclusão.",
          "giverNpcId": {{giver}}, "receiverNpcId": "{{Giver}}", "minLevel": {{minLevel}},
          {{(required is null ? string.Empty : $"\"requiredQuests\": {required},")}}
          {{extra}}
          "objectives": {{objectives}}
        }
        """;

    private static string Objectives(params string[] objectives) => $"[ {string.Join(", ", objectives)} ]";

    /// <summary>Carga com as missões dadas no lugar de <c>quests.json</c> (sem as missões reais nem as de teste).</summary>
    private static GameDataLoadResult Load(params string[] quests)
    {
        var files = TestQuests.Files();

        // As escolhas de missão apontam para as missões trocadas: viram "fechar", sem questId
        // (o texto vem do JsonNode, compacto).
        files["dialogs.json"] = files["dialogs.json"]
            .Replace("\"action\":\"aceitar_missao\"", "\"action\":\"fechar\"")
            .Replace("\"action\":\"entregar_missao\"", "\"action\":\"fechar\"");
        files["dialogs.json"] = System.Text.RegularExpressions.Regex.Replace(
            files["dialogs.json"], ",\"questId\":\"[a-z-]+\"", string.Empty);
        files["quests.json"] = QuestsJson(quests);
        return GameDataLoader.Load(files);
    }

    private static string SingleError(GameDataLoadResult result)
    {
        Assert.False(result.Success);
        Assert.Null(result.Data);
        return Assert.Single(result.Errors.Select(e => e.ToString()));
    }

    private static string[] Errors(GameDataLoadResult result) => result.Errors.Select(e => e.ToString()).ToArray();

    [Fact]
    public void Spec_IsLoadedAfterNpcsAndBeforeAppearance()
    {
        Assert.Equal("quests", GameDataLoader.DefaultSpecs[^2].Collection);
        Assert.Equal("appearance", GameDataLoader.DefaultSpecs[^1].Collection);
        Assert.Equal("quests.json", GameDataLoader.QuestsSpec.FileName);
        Assert.Equal(["principal", "secundaria", "repetivel"], GameDataLoader.QuestCategoryNames);
        Assert.Equal(["falar", "derrotar", "coletar", "ir_ate", "chefe"], GameDataLoader.QuestObjectiveTypeNames);
    }

    [Fact]
    public void TestQuests_LoadWithEveryObjectiveType()
    {
        var data = TestQuests.Data;

        Assert.Equal(
            TestGameData.Real.Quests.Select(q => q.Id).Concat(
            [
                "teste-falar", "teste-derrotar", "teste-coletar", "teste-ir-ate", "teste-chefe", "teste-carta", "teste-aviso",
            ]),
            data.Quests.Select(q => q.Id));
        Assert.Equal(
            Enum.GetValues<QuestObjectiveType>(),
            data.Quests.SelectMany(q => q.Objectives).Select(o => o.Type).Distinct().Order());
        Assert.True(data.TryGetMonster("chefe-de-teste", out var boss));
        Assert.True(boss.Boss);
    }

    [Fact]
    public void Valid_ReadsEveryField()
    {
        var result = Load(
            Quest("base"),
            Quest(
                "completa",
                category: "\"repetivel\"",
                minLevel: "30",
                required: """[ "base" ]""",
                objectives: Objectives(
                    """{ "type": "falar", "npcId": "vigia-de-teste" }""",
                    """{ "type": "derrotar", "monsterId": "rato-de-teste", "count": 4 }""",
                    """{ "type": "coletar", "itemId": "pedra-com-marca", "count": 3, "drops": [ { "monsterId": "rato-de-teste", "chancePercent": 100 }, { "monsterId": "chefe-de-teste", "chancePercent": 1 } ] }""",
                    """{ "type": "coletar", "itemId": "carta-do-comprador", "count": 1 }""",
                    """{ "type": "ir_ate", "localId": "marco-de-teste" }""",
                    """{ "type": "chefe", "monsterId": "chefe-de-teste" }""")));

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.True(result.Data.TryGetQuest("completa", out var quest));
        Assert.Equal(
            ("completa", "Missão completa", QuestCategory.Repeatable, "Oferta.", "Andamento.", "Conclusão.", Giver, Giver, 30),
            (quest.Id, quest.Name, quest.Category, quest.OfferText, quest.ProgressText, quest.CompletionText, quest.GiverNpcId, quest.ReceiverNpcId, quest.MinLevel));
        Assert.True(quest.IsRepeatable);
        Assert.Equal(["base"], quest.RequiredQuests);
        Assert.Equal(
            new[]
            {
                new QuestObjectiveData(QuestObjectiveType.Talk, NpcId: "vigia-de-teste"),
                new QuestObjectiveData(QuestObjectiveType.Defeat, MonsterId: "rato-de-teste", Count: 4),
                new QuestObjectiveData(QuestObjectiveType.Collect, ItemId: "pedra-com-marca", Count: 3),
                new QuestObjectiveData(QuestObjectiveType.Collect, ItemId: "carta-do-comprador", Count: 1),
                new QuestObjectiveData(QuestObjectiveType.GoTo, LocalId: "marco-de-teste"),
                new QuestObjectiveData(QuestObjectiveType.Boss, MonsterId: "chefe-de-teste"),
            },
            quest.Objectives.Select(o => o with { Drops = null }));
        Assert.Equal(
            [new QuestDropData("rato-de-teste", 100), new QuestDropData("chefe-de-teste", 1)],
            quest.Objectives[2].DropsOrEmpty);
        Assert.Empty(quest.Objectives[3].DropsOrEmpty);
        Assert.True(result.Data.TryGetQuest("base", out var simple));
        Assert.Empty(simple.RequiredQuests);
        Assert.False(simple.IsRepeatable);
    }

    [Fact]
    public void Category_Unknown_IsRefused()
    {
        Assert.Equal(
            "quests.json: q: category: valor 'diaria' não é principal, secundaria nem repetivel",
            SingleError(Load(Quest(category: "\"diaria\""))));
    }

    [Theory]
    [InlineData("0", "0 é menor que o mínimo 1")]
    [InlineData("31", "31 é maior que o máximo 30")]
    public void MinLevel_OutOfRange_IsRefused(string value, string message)
    {
        Assert.Equal($"quests.json: q: minLevel: {message}", SingleError(Load(Quest(minLevel: value))));
    }

    [Fact]
    public void MinLevel_Missing_IsRefused()
    {
        var json = Quest().Replace("\"minLevel\": 1,", string.Empty);

        Assert.Equal("quests.json: q: minLevel: campo obrigatório ausente", SingleError(Load(json)));
    }

    [Fact]
    public void GiverThatDoesNotExist_IsRefused()
    {
        Assert.Equal(
            "quests.json: q: giverNpcId: id 'sumido' não existe em npcs.json",
            SingleError(Load(Quest(giver: "\"sumido\""))));
    }

    [Theory]
    [InlineData("principal")]
    [InlineData("secundaria")]
    public void NoticeBoardGiver_NotRepeatable_IsRefused(string category)
    {
        Assert.Equal(
            "quests.json: q: giverNpcId: o quadro de avisos 'quadro-de-teste' só dá missões repetivel",
            SingleError(Load(Quest(category: $"\"{category}\"", giver: "\"quadro-de-teste\""))));
    }

    [Fact]
    public void NoticeBoardGiver_Repeatable_IsAccepted()
    {
        var result = Load(Quest(category: "\"repetivel\"", giver: "\"quadro-de-teste\""));

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.True(result.Data.TryGetQuest("q", out var quest));
        Assert.Equal("quadro-de-teste", quest.GiverNpcId);
        Assert.True(quest.IsRepeatable);
    }

    [Fact]
    public void Texts_Empty_IsRefused()
    {
        var json = Quest().Replace("\"Andamento.\"", "\"\"");

        Assert.Equal("quests.json: q: progressText: texto vazio", SingleError(Load(json)));
    }

    [Fact]
    public void Objectives_Empty_IsRefused()
    {
        Assert.Equal("quests.json: q: objectives: lista vazia", SingleError(Load(Quest(objectives: "[]"))));
    }

    [Fact]
    public void Objective_UnknownType_IsRefused()
    {
        Assert.Equal(
            "quests.json: q: objectives[0].type: valor 'escoltar' não é falar, derrotar, coletar, ir_ate nem chefe",
            SingleError(Load(Quest(objectives: """[ { "type": "escoltar", "npcId": "vigia-de-teste" } ]"""))));
    }

    [Fact]
    public void Objective_MissingType_IsRefused()
    {
        Assert.Equal(
            "quests.json: q: objectives[0].type: campo obrigatório ausente",
            SingleError(Load(Quest(objectives: """[ { "npcId": "vigia-de-teste" } ]"""))));
    }

    [Fact]
    public void Objective_FieldOfAnotherType_IsUnknown()
    {
        Assert.Equal(
            "quests.json: q: objectives[0].count: campo desconhecido",
            SingleError(Load(Quest(objectives: """[ { "type": "falar", "npcId": "vigia-de-teste", "count": 2 } ]"""))));
    }

    [Fact]
    public void Objective_MissingField_IsRefused()
    {
        Assert.Equal(
            "quests.json: q: objectives[0].count: campo obrigatório ausente",
            SingleError(Load(Quest(objectives: """[ { "type": "derrotar", "monsterId": "rato-de-teste" } ]"""))));
    }

    [Fact]
    public void Objective_RepeatedField_IsRefused()
    {
        Assert.Equal(
            "quests.json: q: objectives[0].npcId: campo repetido",
            SingleError(Load(Quest(objectives: """[ { "type": "falar", "npcId": "vigia-de-teste", "npcId": "vigia-de-teste" } ]"""))));
    }

    [Theory]
    [InlineData("""{ "type": "derrotar", "monsterId": "rato-de-teste", "count": 0 }""", "objectives[0].count: 0 é menor que o mínimo 1")]
    [InlineData("""{ "type": "coletar", "itemId": "pedra-com-marca", "count": 0 }""", "objectives[0].count: 0 é menor que o mínimo 1")]
    [InlineData("""{ "type": "falar", "npcId": "sumido" }""", "objectives[0].npcId: id 'sumido' não existe em npcs.json")]
    [InlineData("""{ "type": "derrotar", "monsterId": "sumido", "count": 1 }""", "objectives[0].monsterId: id 'sumido' não existe em monsters.json")]
    [InlineData("""{ "type": "coletar", "itemId": "sumido", "count": 1 }""", "objectives[0].itemId: id 'sumido' não existe em items.json")]
    [InlineData("""{ "type": "coletar", "itemId": "espada-de-desbravador", "count": 1 }""", "objectives[0].itemId: o item 'espada-de-desbravador' não é do tipo missao")]
    [InlineData("""{ "type": "chefe", "monsterId": "rato-de-teste" }""", "objectives[0].monsterId: o monstro 'rato-de-teste' não é chefe (boss)")]
    [InlineData("""{ "type": "chefe", "monsterId": "chefe-de-teste", "count": 1 }""", "objectives[0].count: campo desconhecido")]
    [InlineData("""{ "type": "ir_ate", "localId": "Marco" }""", "objectives[0].localId: id 'Marco' fora da convenção (minúsculas sem acento, algarismos e hífen simples entre as partes)")]
    [InlineData("""{ "type": "ir_ate", "localId": 3 }""", "objectives[0].localId: esperado texto, veio número")]
    public void Objective_InvalidValue_IsRefused(string objective, string message)
    {
        Assert.Equal($"quests.json: q: {message}", SingleError(Load(Quest(objectives: Objectives(objective)))));
    }

    [Theory]
    [InlineData("""[ { "monsterId": "rato-de-teste", "chancePercent": 0 } ]""", "objectives[0].drops[0].chancePercent: 0 é menor que o mínimo 1")]
    [InlineData("""[ { "monsterId": "rato-de-teste", "chancePercent": 101 } ]""", "objectives[0].drops[0].chancePercent: 101 é maior que o máximo 100")]
    [InlineData("""[ { "monsterId": "sumido", "chancePercent": 10 } ]""", "objectives[0].drops[0].monsterId: id 'sumido' não existe em monsters.json")]
    [InlineData("""[ { "monsterId": "rato-de-teste" } ]""", "objectives[0].drops[0].chancePercent: campo obrigatório ausente")]
    [InlineData("""[ { "monsterId": "rato-de-teste", "chancePercent": 10, "quantidade": 2 } ]""", "objectives[0].drops[0].quantidade: campo desconhecido")]
    [InlineData("""[ { "monsterId": "rato-de-teste", "chancePercent": 10 }, { "monsterId": "rato-de-teste", "chancePercent": 20 } ]""", "objectives[0].drops[1].monsterId: monstro 'rato-de-teste' repetido em drops")]
    [InlineData("[]", "objectives[0].drops: lista vazia")]
    public void Drops_Invalid_AreRefused(string drops, string message)
    {
        var objective = $$"""{ "type": "coletar", "itemId": "pedra-com-marca", "count": 2, "drops": {{drops}} }""";

        Assert.Equal($"quests.json: q: {message}", SingleError(Load(Quest(objectives: Objectives(objective)))));
    }

    [Fact]
    public void Drops_OnAnotherType_IsUnknown()
    {
        var objective = """{ "type": "derrotar", "monsterId": "rato-de-teste", "count": 1, "drops": [ { "monsterId": "rato-de-teste", "chancePercent": 10 } ] }""";

        Assert.Equal(
            "quests.json: q: objectives[0].drops: campo desconhecido",
            SingleError(Load(Quest(objectives: Objectives(objective)))));
    }

    [Fact]
    public void CollectItem_InTwoQuests_IsRefused()
    {
        var collect = Objectives("""{ "type": "coletar", "itemId": "pedra-com-marca", "count": 1 }""");

        Assert.Equal(
            "quests.json: b: objectives[0].itemId: o item 'pedra-com-marca' já é coletado na missão 'a'",
            SingleError(Load(Quest("a", objectives: collect), Quest("b", objectives: collect))));
    }

    private const string CollectStone = """[ { "type": "coletar", "itemId": "pedra-com-marca", "count": 1 } ]""";
    private const string GivesStone = """ "rewards": { "items": [ { "itemId": "pedra-com-marca", "quantity": 1 } ] }, """;

    /// <summary>
    /// Exceção do encadeamento (#131): B exige A diretamente, A não é
    /// <c>repetivel</c> e A dá o item a todos. Aceita em qualquer ordem no arquivo.
    /// </summary>
    [Fact]
    public void CollectItem_InChainedQuests_IsAccepted_InAnyOrder()
    {
        var a = Quest("a", objectives: CollectStone, extra: GivesStone);
        var b = Quest("b", required: """[ "a" ]""", objectives: CollectStone);

        var forward = Load(a, b);
        var backward = Load(b, a);

        Assert.True(forward.Success, string.Join(Environment.NewLine, forward.Errors));
        Assert.True(backward.Success, string.Join(Environment.NewLine, backward.Errors));
    }

    [Fact]
    public void CollectItem_InChainOfThree_IsAccepted()
    {
        var result = Load(
            Quest("c", required: """[ "b" ]""", objectives: CollectStone),
            Quest("a", objectives: CollectStone, extra: GivesStone),
            Quest("b", required: """[ "a" ]""", objectives: CollectStone, extra: GivesStone));

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
    }

    [Fact]
    public void CollectItem_ChainWithoutDirectRequirement_IsRefused()
    {
        Assert.Equal(
            "quests.json: b: objectives[0].itemId: o item 'pedra-com-marca' já é coletado na missão 'a'",
            SingleError(Load(Quest("a", objectives: CollectStone, extra: GivesStone), Quest("b", objectives: CollectStone))));
    }

    [Fact]
    public void CollectItem_ChainThroughIndirectRequirement_IsRefused()
    {
        Assert.Equal(
            "quests.json: c: objectives[0].itemId: o item 'pedra-com-marca' já é coletado na missão 'a'",
            SingleError(Load(
                Quest("a", objectives: CollectStone, extra: GivesStone),
                Quest("b", required: """[ "a" ]"""),
                Quest("c", required: """[ "b" ]""", objectives: CollectStone))));
    }

    [Fact]
    public void CollectItem_ChainFromRepeatable_IsRefused()
    {
        Assert.Equal(
            "quests.json: b: objectives[0].itemId: o item 'pedra-com-marca' já é coletado na missão 'a'",
            SingleError(Load(
                Quest("a", category: "\"repetivel\"", objectives: CollectStone, extra: GivesStone),
                Quest("b", required: """[ "a" ]""", objectives: CollectStone))));
    }

    [Fact]
    public void CollectItem_ChainWithoutReward_IsRefused()
    {
        Assert.Equal(
            "quests.json: b: objectives[0].itemId: o item 'pedra-com-marca' já é coletado na missão 'a'",
            SingleError(Load(
                Quest("a", objectives: CollectStone, extra: """ "rewards": { "experience": 10 }, """),
                Quest("b", required: """[ "a" ]""", objectives: CollectStone))));
    }

    [Fact]
    public void CollectItem_ChainWithClassReward_IsRefused()
    {
        Assert.Equal(
            "quests.json: b: objectives[0].itemId: o item 'pedra-com-marca' já é coletado na missão 'a'",
            SingleError(Load(
                Quest("a", objectives: CollectStone, extra: """ "rewards": { "items": [ { "itemId": "pedra-com-marca", "quantity": 1, "classId": "dk" } ] }, """),
                Quest("b", required: """[ "a" ]""", objectives: CollectStone))));
    }

    [Fact]
    public void RequiredQuest_ThatDoesNotExist_IsRefused()
    {
        Assert.Equal(
            "quests.json: q: requiredQuests[0]: id 'sumida' não existe em quests.json",
            SingleError(Load(Quest(required: """[ "sumida" ]"""))));
    }

    [Fact]
    public void RequiredQuest_Itself_IsRefused()
    {
        Assert.Equal(
            "quests.json: q: requiredQuests[0]: a missão não pode exigir a si mesma",
            SingleError(Load(Quest(required: """[ "q" ]"""))));
    }

    [Theory]
    [InlineData("[]", "requiredQuests: lista vazia")]
    [InlineData("""[ "a", "a" ]""", "requiredQuests[1]: id 'a' repetido")]
    public void RequiredQuests_InvalidList_IsRefused(string required, string message)
    {
        Assert.Equal($"quests.json: q: {message}", SingleError(Load(Quest("a"), Quest(required: required))));
    }

    [Fact]
    public void RequiredQuests_Cycle_IsRefusedOnEveryQuestOfTheCycle()
    {
        var result = Load(
            Quest("a", required: """[ "c" ]"""),
            Quest("b", required: """[ "a" ]"""),
            Quest("c", required: """[ "b" ]"""),
            Quest("d", required: """[ "a" ]"""));

        Assert.Equal(
            [
                "quests.json: a: requiredQuests: pré-requisitos em ciclo: a missão acaba exigindo a si mesma",
                "quests.json: b: requiredQuests: pré-requisitos em ciclo: a missão acaba exigindo a si mesma",
                "quests.json: c: requiredQuests: pré-requisitos em ciclo: a missão acaba exigindo a si mesma",
            ],
            Errors(result));
    }

    [Fact]
    public void UnknownField_IsRefused()
    {
        Assert.Equal(
            "quests.json: q: recompensa: campo desconhecido",
            SingleError(Load(Quest(extra: "\"recompensa\": 10,"))));
    }

    // Recompensas

    [Fact]
    public void Rewards_AreReadWithExperienceAndItems()
    {
        var result = Load(
            Quest("sem"),
            Quest("so-xp", extra: """ "rewards": { "experience": 120 }, """),
            Quest("vazia", extra: """ "rewards": { }, """),
            Quest(
                "completa",
                extra: """ "rewards": { "experience": 0, "items": [ { "itemId": "espada-de-desbravador", "quantity": 1 }, { "itemId": "escudo-de-tabuas", "quantity": 2 } ] }, """));

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.True(result.Data.TryGetQuest("sem", out var none));
        Assert.Null(none.Rewards);
        Assert.Equal(0, none.RewardsOrNone.Experience);
        Assert.Empty(none.RewardsOrNone.Items);

        Assert.True(result.Data.TryGetQuest("so-xp", out var onlyXp));
        Assert.Equal(120, onlyXp.RewardsOrNone.Experience);
        Assert.Empty(onlyXp.RewardsOrNone.Items);

        Assert.True(result.Data.TryGetQuest("vazia", out var empty));
        Assert.Equal(0, empty.RewardsOrNone.Experience);
        Assert.Empty(empty.RewardsOrNone.Items);

        Assert.True(result.Data.TryGetQuest("completa", out var full));
        Assert.Equal(0, full.RewardsOrNone.Experience);
        Assert.Equal(
            [new QuestRewardItemData("espada-de-desbravador", 1), new QuestRewardItemData("escudo-de-tabuas", 2)],
            full.RewardsOrNone.Items);
    }

    [Fact]
    public void TestQuests_HaveRewards()
    {
        Assert.Equal(600, TestQuests.Get("teste-falar").RewardsOrNone.Experience);
        Assert.Equal(
            [new QuestRewardItemData("espada-de-desbravador", 1)],
            TestQuests.Get("teste-derrotar").RewardsOrNone.Items);
        Assert.Equal(
            [new QuestRewardItemData("escudo-de-tabuas", 1)],
            TestQuests.Get("teste-coletar").RewardsOrNone.Items);
        Assert.Null(TestQuests.Get("teste-carta").Rewards);
    }

    [Theory]
    [InlineData("""{ "experience": -1 }""", "rewards.experience: -1 é menor que o mínimo 0")]
    [InlineData("""{ "experience": "muita" }""", "rewards.experience: esperado número inteiro, veio texto")]
    [InlineData("""{ "items": [] }""", "rewards.items: lista vazia")]
    [InlineData("""{ "items": 3 }""", "rewards.items: esperado lista de objetos, veio número")]
    [InlineData("""{ "items": [ { "itemId": "sumido", "quantity": 1 } ] }""", "rewards.items[0].itemId: id 'sumido' não existe em items.json")]
    [InlineData("""{ "items": [ { "itemId": "espada-de-desbravador", "quantity": 0 } ] }""", "rewards.items[0].quantity: 0 é menor que o mínimo 1")]
    [InlineData("""{ "items": [ { "itemId": "espada-de-desbravador" } ] }""", "rewards.items[0].quantity: campo obrigatório ausente")]
    [InlineData("""{ "items": [ { "quantity": 1 } ] }""", "rewards.items[0].itemId: campo obrigatório ausente")]
    [InlineData("""{ "items": [ { "itemId": "espada-de-desbravador", "quantity": 1 }, { "itemId": "espada-de-desbravador", "quantity": 2 } ] }""", "rewards.items[1].itemId: id 'espada-de-desbravador' repetido")]
    [InlineData("""{ "items": [ { "itemId": "espada-de-desbravador", "quantity": 1, "chance": 5 } ] }""", "rewards.items[0].chance: campo desconhecido")]
    [InlineData("""{ "experience": 10, "gold": 5 }""", "rewards.gold: campo desconhecido")]
    [InlineData("""{ "experience": 10, "experience": 20 }""", "rewards.experience: campo repetido")]
    [InlineData("""{ "items": [ { "itemId": "espada-de-desbravador", "quantity": 1, "quantity": 2 } ] }""", "rewards.items[0].quantity: campo repetido")]
    [InlineData("10", "rewards: esperado objeto, veio número")]
    public void Rewards_Invalid_AreRefused(string rewards, string message)
    {
        Assert.Equal($"quests.json: q: {message}", SingleError(Load(Quest(extra: $"\"rewards\": {rewards},"))));
    }

    /// <summary>
    /// <c>classId</c> opcional em cada item da recompensa (tarefa 8.4a): lido
    /// quando existe; item sem ele continua valendo (para toda classe).
    /// </summary>
    [Fact]
    public void Rewards_ClassId_IsReadAndOptional()
    {
        var result = Load(Quest(
            extra: """
            "rewards": { "items": [
              { "itemId": "cota-da-palicada", "quantity": 1, "classId": "dk" },
              { "itemId": "gibao-do-rastreador", "quantity": 1, "classId": "arqueiro" },
              { "itemId": "gibao-de-tharn", "quantity": 1 }
            ] },
            """));

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.True(result.Data.TryGetQuest("q", out var quest));
        Assert.Equal(
            [
                new QuestRewardItemData("cota-da-palicada", 1, "dk"),
                new QuestRewardItemData("gibao-do-rastreador", 1, "arqueiro"),
                new QuestRewardItemData("gibao-de-tharn", 1),
            ],
            quest.RewardsOrNone.Items);
        Assert.Null(quest.RewardsOrNone.Items[2].ClassId);
    }

    /// <summary>
    /// Item do tipo <c>missao</c> pode ser recompensa (#131), com e sem
    /// <c>classId</c> (a classe só é conferida contra as permitidas num
    /// equipamento).
    /// </summary>
    [Fact]
    public void Rewards_QuestItem_IsAccepted()
    {
        var result = Load(Quest(
            extra: """
            "rewards": { "items": [
              { "itemId": "pedra-com-marca", "quantity": 2 },
              { "itemId": "carta-do-comprador", "quantity": 1, "classId": "mago" }
            ] },
            """));

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.True(result.Data.TryGetQuest("q", out var quest));
        Assert.Equal(
            [new QuestRewardItemData("pedra-com-marca", 2), new QuestRewardItemData("carta-do-comprador", 1, "mago")],
            quest.RewardsOrNone.Items);
    }

    [Theory]
    [InlineData("""{ "items": [ { "itemId": "pedra-com-marca", "quantity": 0 } ] }""", "rewards.items[0].quantity: 0 é menor que o mínimo 1")]
    [InlineData("""{ "items": [ { "itemId": "pedra-com-marca", "quantity": 1, "classId": "paladino" } ] }""", "rewards.items[0].classId: id 'paladino' não existe em classes.json")]
    [InlineData("""{ "items": [ { "itemId": "pedra-com-marca", "quantity": 1 }, { "itemId": "pedra-com-marca", "quantity": 1 } ] }""", "rewards.items[1].itemId: id 'pedra-com-marca' repetido")]
    public void Rewards_QuestItem_OtherRules_StillRefuse(string rewards, string message)
    {
        Assert.Equal($"quests.json: q: {message}", SingleError(Load(Quest(extra: $"\"rewards\": {rewards},"))));
    }

    [Theory]
    [InlineData("""{ "items": [ { "itemId": "cota-da-palicada", "quantity": 1, "classId": "paladino" } ] }""", "rewards.items[0].classId: id 'paladino' não existe em classes.json")]
    [InlineData("""{ "items": [ { "itemId": "cota-da-palicada", "quantity": 1, "classId": 3 } ] }""", "rewards.items[0].classId: esperado texto, veio número")]
    [InlineData("""{ "items": [ { "itemId": "cota-da-palicada", "quantity": 1, "classId": "mago" } ] }""", "rewards.items[0].classId: a classe 'mago' não está nas classes permitidas do item 'cota-da-palicada'")]
    [InlineData("""{ "items": [ { "itemId": "cota-da-palicada", "quantity": 1, "classId": "dk" }, { "itemId": "cota-da-palicada", "quantity": 1, "classId": "dk" } ] }""", "rewards.items[1].itemId: id 'cota-da-palicada' repetido")]
    public void Rewards_ClassId_Invalid_IsRefused(string rewards, string message)
    {
        Assert.Equal($"quests.json: q: {message}", SingleError(Load(Quest(extra: $"\"rewards\": {rewards},"))));
    }

    [Fact]
    public void ManualGameData_HasNoQuestsByDefault()
    {
        var data = new GameData([], []);

        Assert.Empty(data.Quests);
        Assert.False(data.TryGetQuest("teste-falar", out _));
        Assert.False(data.TryGetQuest(null, out _));
    }
}
