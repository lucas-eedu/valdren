using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Stats;

namespace Valdren.Tests;

/// <summary>
/// Validação do <see cref="GameDataLoader"/>: cada problema vira uma mensagem
/// com arquivo, id (ou posição) e campo, e todos aparecem numa única carga.
/// </summary>
public class GameDataLoaderTests
{
    /// <summary>O tipo do ataque básico e os 20 campos de atributos, válidos, para completar as classes dos testes.</summary>
    private const string S =
        "\"basicAttack\": \"fisico\", " +
        "\"maxHp\": 100, \"maxHpPerLevel\": 10, \"maxMp\": 50, \"maxMpPerLevel\": 5, " +
        "\"physicalAttack\": 10, \"physicalAttackPerLevel\": 2, \"magicAttack\": 5, \"magicAttackPerLevel\": 1, " +
        "\"physicalDefense\": 8, \"physicalDefensePerLevel\": 2, \"magicDefense\": 6, \"magicDefensePerLevel\": 1, " +
        "\"attackIntervalMs\": 1500, \"attackIntervalMsPerLevel\": 0, \"attackRangeTiles\": 1, \"attackRangeTilesPerLevel\": 0, " +
        "\"hpRegenTenths\": 20, \"hpRegenTenthsPerLevel\": 2, \"mpRegenTenths\": 10, \"mpRegenTenthsPerLevel\": 1";

    private static readonly string[] StatFields =
    [
        "maxHp", "maxHpPerLevel", "maxMp", "maxMpPerLevel",
        "physicalAttack", "physicalAttackPerLevel", "magicAttack", "magicAttackPerLevel",
        "physicalDefense", "physicalDefensePerLevel", "magicDefense", "magicDefensePerLevel",
        "attackIntervalMs", "attackIntervalMsPerLevel", "attackRangeTiles", "attackRangeTilesPerLevel",
        "hpRegenTenths", "hpRegenTenthsPerLevel", "mpRegenTenths", "mpRegenTenthsPerLevel",
    ];

    private const string ValidClasses = $$"""
        {
          "provisorio": true,
          "classes": [
            { "id": "dk", "name": "DK", "role": "Tanque", "weapon": "Espada", {{S}} },
            { "id": "mago", "name": "Mago", "role": "Magia", "weapon": "Cajado", {{S}} }
          ]
        }
        """;

    /// <summary>Os números de combate, movimento, percepção, reaparecimento e experiência, válidos, para completar os monstros dos testes.</summary>
    private const string M =
        "\"basicAttack\": \"fisico\", " +
        "\"maxHp\": 45, \"maxHpPerLevel\": 8, \"physicalAttack\": 11, \"physicalAttackPerLevel\": 3, " +
        "\"magicAttack\": 0, \"magicAttackPerLevel\": 0, \"physicalDefense\": 4, \"physicalDefensePerLevel\": 1, " +
        "\"magicDefense\": 3, \"magicDefensePerLevel\": 1, \"attackIntervalMs\": 1600, \"attackRangeTiles\": 1, " +
        "\"stepDurationMs\": 300, \"perceptionRadiusTiles\": 5, \"chaseRadiusTiles\": 12, \"respawnMs\": 45000, " +
        "\"experience\": 20, \"experiencePerLevel\": 5";

    private static readonly string[] MonsterNumberFields =
    [
        "maxHp", "maxHpPerLevel", "physicalAttack", "physicalAttackPerLevel",
        "magicAttack", "magicAttackPerLevel", "physicalDefense", "physicalDefensePerLevel",
        "magicDefense", "magicDefensePerLevel", "attackIntervalMs", "attackRangeTiles",
        "stepDurationMs", "perceptionRadiusTiles", "chaseRadiusTiles", "respawnMs",
        "experience", "experiencePerLevel",
    ];

    /// <summary>O saqueador de <see cref="ValidMonsters"/>, como o carregador o monta.</summary>
    private static readonly MonsterData ExpectedSaqueador = new(
        "saqueador",
        "Saqueador",
        2,
        7,
        MonsterBehavior.Aggressive,
        new CharacterStats(45, 1, 11, 0, 4, 3, 1600, 1, 0, 0),
        new CharacterStats(8, 0, 3, 0, 1, 1, 0, 0, 0, 0),
        AttackType.Physical,
        300,
        5,
        12,
        45000,
        20,
        5);

    private const string ValidMonsters = $$"""
        {
          "provisorio": true,
          "monsters": [
            { "id": "saqueador", "name": "Saqueador", "minLevel": 2, "maxLevel": 7, "behavior": "agressivo", {{M}} }
          ]
        }
        """;

    /// <summary>Um nível da curva dos testes: <c>nivel-N</c>, 100 × N para o próximo (0 no 30) e 10 % de perda.</summary>
    private static (string Id, int Level, int ToNext, int Loss) LevelRow(int level) =>
        ($"nivel-{level}", level, level == 30 ? 0 : 100 * level, 10);

    /// <summary>As 30 linhas válidas da curva dos testes.</summary>
    private static (string Id, int Level, int ToNext, int Loss)[] ValidLevelRows() =>
        Enumerable.Range(1, 30).Select(LevelRow).ToArray();

    /// <summary>Monta um <c>levels.json</c> com as linhas dadas.</summary>
    private static string LevelsJson(IEnumerable<(string Id, int Level, int ToNext, int Loss)> rows) =>
        "{ \"provisorio\": true, \"levels\": [ " +
        string.Join(
            ", ",
            rows.Select(r =>
                $"{{ \"id\": \"{r.Id}\", \"level\": {r.Level}, \"experienceToNext\": {r.ToNext}, \"deathLossPercent\": {r.Loss} }}")) +
        " ] }";

    /// <summary>A curva válida de 30 níveis dos testes.</summary>
    private static readonly string ValidLevels = LevelsJson(ValidLevelRows());

    private static string CasesDir(string name) => Path.Combine(AppContext.BaseDirectory, "GameData", name);

    /// <summary>Um <c>skills.json</c> válido, sem skills.</summary>
    private const string EmptySkills = """{ "provisorio": true, "skills": [] }""";

    /// <summary>Um <c>items.json</c> válido, sem itens.</summary>
    internal const string EmptyItems = """{ "provisorio": true, "items": [] }""";

    /// <summary>Um <c>dialogs.json</c> válido, sem nós.</summary>
    internal const string EmptyDialogs = """{ "provisorio": true, "dialogs": [] }""";

    /// <summary>Um <c>npcs.json</c> válido, sem NPCs.</summary>
    internal const string EmptyNpcs = """{ "provisorio": true, "npcs": [] }""";

    /// <summary>Um <c>quests.json</c> válido, sem missões.</summary>
    internal const string EmptyQuests = """{ "provisorio": true, "quests": [] }""";

    /// <summary>O <c>appearance.json</c> real (válido; não referencia outros arquivos).</summary>
    internal static readonly string ValidAppearance =
        File.ReadAllText(Path.Combine(TestGameData.DataDir, "appearance.json"));

    private static GameDataLoadResult Load(
        string classes = ValidClasses, string monsters = ValidMonsters, string? levels = null) =>
        GameDataLoader.Load(new Dictionary<string, string>
        {
            ["classes.json"] = classes,
            ["monsters.json"] = monsters,
            ["levels.json"] = levels ?? ValidLevels,
            ["skills.json"] = EmptySkills,
            ["items.json"] = EmptyItems,
            ["dialogs.json"] = EmptyDialogs,
            ["npcs.json"] = EmptyNpcs,
            ["quests.json"] = EmptyQuests,
            ["appearance.json"] = ValidAppearance,
        });

    private static string[] Messages(GameDataLoadResult result) =>
        result.Errors.Select(e => e.ToString()).ToArray();

    private static string SingleError(GameDataLoadResult result)
    {
        Assert.False(result.Success);
        Assert.Null(result.Data);
        return Assert.Single(Messages(result));
    }

    [Fact]
    public void Load_ValidContent_BuildsGameDataInFileOrder()
    {
        var result = Load();

        Assert.True(result.Success);
        Assert.Empty(result.Errors);
        Assert.Equal(["dk", "mago"], result.Data.Classes.Select(c => c.Id));
        Assert.Equal(ExpectedSaqueador, Assert.Single(result.Data.Monsters));
    }

    [Fact]
    public void Load_ProvisionalFalse_IsAccepted()
    {
        Assert.True(Load(classes: ValidClasses.Replace("\"provisorio\": true", "\"provisorio\": false")).Success);
    }

    [Fact]
    public void Load_MissingProvisional_IsRefused()
    {
        var result = Load(classes: """{ "classes": [] }""");

        Assert.Equal("classes.json: provisorio: campo obrigatório ausente", SingleError(result));
    }

    [Theory]
    [InlineData("\"sim\"", "texto")]
    [InlineData("1", "número")]
    [InlineData("null", "null")]
    public void Load_ProvisionalNotBoolean_IsRefused(string value, string kind)
    {
        var result = Load(classes: $$"""{ "provisorio": {{value}}, "classes": [] }""");

        Assert.Equal($"classes.json: provisorio: esperado booleano (true ou false), veio {kind}", SingleError(result));
    }

    [Fact]
    public void Load_MalformedJson_IsRefused()
    {
        var result = Load(classes: """{ "provisorio": true, "classes": [ """);

        Assert.StartsWith("classes.json: JSON malformado (linha 1, coluna ", SingleError(result));
    }

    [Fact]
    public void Load_MissingFile_IsRefused()
    {
        var result = GameDataLoader.Load(new Dictionary<string, string>
        {
            ["classes.json"] = ValidClasses,
            ["levels.json"] = ValidLevels,
            ["skills.json"] = EmptySkills,
            ["items.json"] = EmptyItems,
            ["dialogs.json"] = EmptyDialogs,
            ["npcs.json"] = EmptyNpcs,
            ["quests.json"] = EmptyQuests,
            ["appearance.json"] = ValidAppearance,
        });

        Assert.Equal("monsters.json: arquivo ausente", SingleError(result));
    }

    [Fact]
    public void Load_MissingLevelsFile_IsRefused()
    {
        var result = GameDataLoader.Load(new Dictionary<string, string>
        {
            ["classes.json"] = ValidClasses,
            ["monsters.json"] = ValidMonsters,
            ["skills.json"] = EmptySkills,
            ["items.json"] = EmptyItems,
            ["dialogs.json"] = EmptyDialogs,
            ["npcs.json"] = EmptyNpcs,
            ["quests.json"] = EmptyQuests,
            ["appearance.json"] = ValidAppearance,
        });

        Assert.Equal("levels.json: arquivo ausente", SingleError(result));
    }

    [Fact]
    public void Load_MissingSkillsFile_IsRefused()
    {
        var result = GameDataLoader.Load(new Dictionary<string, string>
        {
            ["classes.json"] = ValidClasses,
            ["monsters.json"] = ValidMonsters,
            ["levels.json"] = ValidLevels,
            ["items.json"] = EmptyItems,
            ["dialogs.json"] = EmptyDialogs,
            ["npcs.json"] = EmptyNpcs,
            ["quests.json"] = EmptyQuests,
            ["appearance.json"] = ValidAppearance,
        });

        Assert.Equal("skills.json: arquivo ausente", SingleError(result));
    }

    [Fact]
    public void Load_MissingItemsFile_IsRefused()
    {
        var result = GameDataLoader.Load(new Dictionary<string, string>
        {
            ["classes.json"] = ValidClasses,
            ["monsters.json"] = ValidMonsters,
            ["levels.json"] = ValidLevels,
            ["skills.json"] = EmptySkills,
            ["dialogs.json"] = EmptyDialogs,
            ["npcs.json"] = EmptyNpcs,
            ["quests.json"] = EmptyQuests,
            ["appearance.json"] = ValidAppearance,
        });

        Assert.Equal("items.json: arquivo ausente", SingleError(result));
    }

    [Fact]
    public void Load_MissingDialogsFile_IsRefused()
    {
        var result = GameDataLoader.Load(new Dictionary<string, string>
        {
            ["classes.json"] = ValidClasses,
            ["monsters.json"] = ValidMonsters,
            ["levels.json"] = ValidLevels,
            ["skills.json"] = EmptySkills,
            ["items.json"] = EmptyItems,
            ["npcs.json"] = EmptyNpcs,
            ["quests.json"] = EmptyQuests,
            ["appearance.json"] = ValidAppearance,
        });

        Assert.Equal("dialogs.json: arquivo ausente", SingleError(result));
    }

    [Fact]
    public void Load_MissingNpcsFile_IsRefused()
    {
        var result = GameDataLoader.Load(new Dictionary<string, string>
        {
            ["classes.json"] = ValidClasses,
            ["monsters.json"] = ValidMonsters,
            ["levels.json"] = ValidLevels,
            ["skills.json"] = EmptySkills,
            ["items.json"] = EmptyItems,
            ["dialogs.json"] = EmptyDialogs,
            ["quests.json"] = EmptyQuests,
            ["appearance.json"] = ValidAppearance,
        });

        Assert.Equal("npcs.json: arquivo ausente", SingleError(result));
    }

    [Fact]
    public void Load_MissingQuestsFile_IsRefused()
    {
        var result = GameDataLoader.Load(new Dictionary<string, string>
        {
            ["classes.json"] = ValidClasses,
            ["monsters.json"] = ValidMonsters,
            ["levels.json"] = ValidLevels,
            ["skills.json"] = EmptySkills,
            ["items.json"] = EmptyItems,
            ["dialogs.json"] = EmptyDialogs,
            ["npcs.json"] = EmptyNpcs,
            ["appearance.json"] = ValidAppearance,
        });

        Assert.Equal("quests.json: arquivo ausente", SingleError(result));
    }

    [Fact]
    public void Monster_Boss_IsOptionalAndReadFromTheFile()
    {
        var withBoss = ValidMonsters.Replace("\"behavior\": \"agressivo\"", "\"behavior\": \"agressivo\", \"boss\": true");

        var result = Load(monsters: withBoss);

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.True(Assert.Single(result.Data.Monsters).Boss);
        Assert.False(Assert.Single(Load().Data!.Monsters).Boss);
    }

    [Fact]
    public void MonstersSpec_SkillsAndGroupSizeAreOptional()
    {
        var skills = Assert.Single(GameDataLoader.MonstersSpec.Fields, f => f.Name == "skills");
        Assert.Equal((DataFieldKind.ReferenceList, false, "skills"), (skills.Kind, skills.Required, skills.ReferencedCollection));
        var min = Assert.Single(GameDataLoader.MonstersSpec.Fields, f => f.Name == "minGroupSize");
        Assert.Equal((DataFieldKind.Integer, false, 2), (min.Kind, min.Required, min.MinValue));
        var max = Assert.Single(GameDataLoader.MonstersSpec.Fields, f => f.Name == "maxGroupSize");
        Assert.Equal((DataFieldKind.Integer, false, "minGroupSize"), (max.Kind, max.Required, max.AtLeastField));
    }

    /// <summary>Um <c>skills.json</c> com uma skill de monstro e uma do DK.</summary>
    private const string MonsterAndClassSkills = """
        { "provisorio": true, "skills": [
          { "id": "mordida", "name": "Mordida", "description": "Morde.", "requiredLevel": 1, "manaCost": 0,
            "cooldownMs": 4000, "rangeTiles": 1, "targetType": "inimigo", "areaRadiusTiles": 0,
            "effects": [ { "type": "dano", "attackType": "fisico", "power": 3, "attackPercent": 100 } ] },
          { "id": "talho-firme", "name": "Talho", "description": "Corta.", "classId": "dk", "requiredLevel": 1, "manaCost": 5,
            "cooldownMs": 4000, "rangeTiles": 1, "targetType": "inimigo", "areaRadiusTiles": 0,
            "effects": [ { "type": "dano", "attackType": "fisico", "power": 3, "attackPercent": 100 } ] }
        ] }
        """;

    private static GameDataLoadResult LoadWithSkills(string monsters) =>
        GameDataLoader.Load(new Dictionary<string, string>
        {
            ["classes.json"] = ValidClasses,
            ["monsters.json"] = monsters,
            ["levels.json"] = ValidLevels,
            ["skills.json"] = MonsterAndClassSkills,
            ["items.json"] = EmptyItems,
            ["dialogs.json"] = EmptyDialogs,
            ["npcs.json"] = EmptyNpcs,
            ["quests.json"] = EmptyQuests,
            ["appearance.json"] = ValidAppearance,
        });

    private static string WithMonsterFields(string fields) =>
        ValidMonsters.Replace("\"behavior\": \"agressivo\"", "\"behavior\": \"agressivo\", " + fields);

    [Fact]
    public void Monster_SkillsAndGroupSize_AreReadFromTheFile()
    {
        var result = LoadWithSkills(WithMonsterFields("\"skills\": [\"mordida\"], \"minGroupSize\": 2, \"maxGroupSize\": 3"));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        var monster = Assert.Single(result.Data.Monsters);
        Assert.Equal(["mordida"], monster.SkillIds);
        Assert.Equal((2, 3), (monster.MinGroupSize, monster.MaxGroupSize));
        Assert.True(monster.HasGroupSize);

        var plain = Assert.Single(LoadWithSkills(ValidMonsters).Data!.Monsters);
        Assert.Null(plain.Skills);
        Assert.Empty(plain.SkillIds);
        Assert.Null(plain.MinGroupSize);
        Assert.Null(plain.MaxGroupSize);
        Assert.False(plain.HasGroupSize);
    }

    [Fact]
    public void Monster_SkillThatDoesNotExist_IsRefused()
    {
        Assert.Equal(
            "monsters.json: saqueador: skills[0]: id 'voo' não existe em skills.json",
            SingleError(LoadWithSkills(WithMonsterFields("\"skills\": [\"voo\"]"))));
    }

    [Fact]
    public void Monster_SkillOfAClass_IsRefused()
    {
        Assert.Equal(
            "monsters.json: saqueador: skills[1]: a skill 'talho-firme' é da classe dk; monstro só usa skill sem classId",
            SingleError(LoadWithSkills(WithMonsterFields("\"skills\": [\"mordida\", \"talho-firme\"]"))));
    }

    [Theory]
    [InlineData("\"skills\": []", "skills: lista vazia")]
    [InlineData("\"skills\": [\"mordida\", \"mordida\"]", "skills[1]: id 'mordida' repetido")]
    [InlineData("\"minGroupSize\": 1, \"maxGroupSize\": 3", "minGroupSize: 1 é menor que o mínimo 2")]
    [InlineData("\"minGroupSize\": 3, \"maxGroupSize\": 2", "maxGroupSize: 2 é menor que minGroupSize (3)")]
    [InlineData("\"minGroupSize\": 3", "minGroupSize: minGroupSize e maxGroupSize vêm juntos")]
    [InlineData("\"maxGroupSize\": 3", "maxGroupSize: minGroupSize e maxGroupSize vêm juntos")]
    public void Monster_InvalidSkillsOrGroupSize_IsRefused(string fields, string message)
    {
        Assert.Equal($"monsters.json: saqueador: {message}", SingleError(LoadWithSkills(WithMonsterFields(fields))));
    }

    [Fact]
    public void Monster_BossNotBoolean_IsRefused()
    {
        var withBoss = ValidMonsters.Replace("\"behavior\": \"agressivo\"", "\"behavior\": \"agressivo\", \"boss\": \"sim\"");

        Assert.Equal(
            "monsters.json: saqueador: boss: esperado booleano (true ou false), veio texto",
            SingleError(Load(monsters: withBoss)));
    }

    // Tabela de loot dos monstros (#239)

    /// <summary>Itens dos testes de <c>drops</c>: um que empilha até 5 e um que não empilha.</summary>
    private const string DropItems = """
        {
          "provisorio": true,
          "items": [
            { "id": "pedra", "name": "Pedra", "type": "missao", "stackable": true, "maxStack": 5 },
            { "id": "carta", "name": "Carta", "type": "missao", "stackable": false, "maxStack": 1 }
          ]
        }
        """;

    private static GameDataLoadResult LoadWithDrops(string drops, string items = DropItems) =>
        GameDataLoader.Load(new Dictionary<string, string>
        {
            ["classes.json"] = ValidClasses,
            ["monsters.json"] = WithMonsterFields($"\"drops\": {drops}"),
            ["levels.json"] = ValidLevels,
            ["skills.json"] = EmptySkills,
            ["items.json"] = items,
            ["dialogs.json"] = EmptyDialogs,
            ["npcs.json"] = EmptyNpcs,
            ["quests.json"] = EmptyQuests,
            ["appearance.json"] = ValidAppearance,
        });

    [Fact]
    public void MonstersSpec_DropsIsAnOptionalObjectList()
    {
        var drops = Assert.Single(GameDataLoader.MonstersSpec.Fields, f => f.Name == "drops");
        Assert.Equal((DataFieldKind.ObjectList, false), (drops.Kind, drops.Required));
    }

    [Fact]
    public void Monster_Drops_AreReadFromTheFile_InOrder()
    {
        var result = LoadWithDrops(
            """[ { "itemId": "pedra", "chancePercent": 5, "quantity": 5 }, { "itemId": "carta", "chancePercent": 100, "quantity": 1 } ]""");

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        var monster = Assert.Single(result.Data.Monsters);
        Assert.Equal([new MonsterDropData("pedra", 5, 5), new MonsterDropData("carta", 100, 1)], monster.DropList);

        var plain = Assert.Single(Load().Data!.Monsters);
        Assert.Null(plain.Drops);
        Assert.Empty(plain.DropList);
    }

    [Theory]
    [InlineData("[]", "drops: lista vazia")]
    [InlineData("\"pedra\"", "drops: esperado lista de objetos, veio texto")]
    [InlineData("""[ "pedra" ]""", "drops: esperado lista de objetos, veio texto em [0]")]
    [InlineData("""[ { "itemId": "ferro", "chancePercent": 5, "quantity": 1 } ]""", "drops[0].itemId: id 'ferro' não existe em items.json")]
    [InlineData("""[ { "itemId": 3, "chancePercent": 5, "quantity": 1 } ]""", "drops[0].itemId: esperado texto, veio número")]
    [InlineData("""[ { "itemId": "pedra", "chancePercent": 0, "quantity": 1 } ]""", "drops[0].chancePercent: 0 é menor que o mínimo 1")]
    [InlineData("""[ { "itemId": "pedra", "chancePercent": 101, "quantity": 1 } ]""", "drops[0].chancePercent: 101 é maior que o máximo 100")]
    [InlineData("""[ { "itemId": "pedra", "chancePercent": "5", "quantity": 1 } ]""", "drops[0].chancePercent: esperado número inteiro, veio texto")]
    [InlineData("""[ { "itemId": "pedra", "chancePercent": 5, "quantity": 0 } ]""", "drops[0].quantity: 0 é menor que o mínimo 1")]
    [InlineData("""[ { "itemId": "pedra", "chancePercent": 5, "quantity": 6 } ]""", "drops[0].quantity: 6 é maior que a pilha máxima 5 do item 'pedra'")]
    [InlineData("""[ { "itemId": "carta", "chancePercent": 5, "quantity": 2 } ]""", "drops[0].quantity: 2 é maior que a pilha máxima 1 do item 'carta'")]
    [InlineData("""[ { "itemId": "pedra", "chancePercent": 5 } ]""", "drops[0].quantity: campo obrigatório ausente")]
    [InlineData("""[ { "itemId": "pedra", "chancePercent": 5, "quantity": 1, "cor": "azul" } ]""", "drops[0].cor: campo desconhecido")]
    [InlineData("""[ { "itemId": "pedra", "chancePercent": 5, "quantity": 1 }, { "itemId": "pedra", "chancePercent": 9, "quantity": 1 } ]""", "drops[1].itemId: item 'pedra' repetido em drops")]
    public void Monster_InvalidDrops_AreRefused(string drops, string message)
    {
        Assert.Equal($"monsters.json: saqueador: {message}", SingleError(LoadWithDrops(drops)));
    }

    // Fases de chefe e skills de chefe (tarefa 8.7)

    /// <summary>Um <c>skills.json</c> com uma skill de monstro de cada alvo aceito: inimigo, proprio e area_no_chao.</summary>
    private const string BossSkills = """
        { "provisorio": true, "skills": [
          { "id": "mordida", "name": "Mordida", "description": "Morde.", "requiredLevel": 1, "manaCost": 0,
            "cooldownMs": 4000, "rangeTiles": 1, "targetType": "inimigo", "areaRadiusTiles": 0,
            "effects": [ { "type": "dano", "attackType": "fisico", "power": 3, "attackPercent": 100 } ] },
          { "id": "furia", "name": "Fúria", "description": "Golpeia mais rápido.", "requiredLevel": 1, "manaCost": 0,
            "cooldownMs": 0, "rangeTiles": 0, "targetType": "proprio", "areaRadiusTiles": 0,
            "effects": [ { "type": "buff", "stat": "attackIntervalMs", "mode": "porcentagem", "value": -30, "durationMs": 5000 } ] },
          { "id": "chuva", "name": "Chuva", "description": "Cai no chão.", "requiredLevel": 1, "manaCost": 0,
            "cooldownMs": 6000, "rangeTiles": 4, "targetType": "area_no_chao", "areaRadiusTiles": 1,
            "effects": [ { "type": "dano", "attackType": "magico", "power": 4, "attackPercent": 80 } ] }
        ] }
        """;

    /// <summary>O saqueador (com campos extras) e um chefe <c>chefe</c> nível 5 (com os campos dados).</summary>
    private static string BossMonsters(string bossFields, string raiderFields = "") =>
        $$"""
        {
          "provisorio": true,
          "monsters": [
            { "id": "saqueador", "name": "Saqueador", "minLevel": 2, "maxLevel": 7, "behavior": "agressivo", {{raiderFields}}{{M}} },
            { "id": "chefe", "name": "Chefe", "minLevel": 5, "maxLevel": 5, "behavior": "agressivo", "boss": true, {{bossFields}}{{M}} }
          ]
        }
        """;

    private static GameDataLoadResult LoadBoss(string monsters) =>
        GameDataLoader.Load(new Dictionary<string, string>
        {
            ["classes.json"] = ValidClasses,
            ["monsters.json"] = monsters,
            ["levels.json"] = ValidLevels,
            ["skills.json"] = BossSkills,
            ["items.json"] = EmptyItems,
            ["dialogs.json"] = EmptyDialogs,
            ["npcs.json"] = EmptyNpcs,
            ["quests.json"] = EmptyQuests,
            ["appearance.json"] = ValidAppearance,
        });

    [Fact]
    public void MonstersSpec_PhasesIsAnOptionalObjectList()
    {
        var phases = Assert.Single(GameDataLoader.MonstersSpec.Fields, f => f.Name == "phases");
        Assert.Equal((DataFieldKind.ObjectList, false), (phases.Kind, phases.Required));
    }

    [Fact]
    public void Boss_Phases_AreReadFromTheFile()
    {
        var result = LoadBoss(BossMonsters(
            """
            "skills": ["furia", "chuva"], "phases": [
              { "hpPercent": 60, "summonMonsterId": "saqueador", "summonCount": 2, "summonLevel": 5, "selfSkillId": "furia" },
              { "hpPercent": 30, "selfSkillId": "furia" },
              { "hpPercent": 10, "summonMonsterId": "saqueador", "summonCount": 4, "summonLevel": 7 }
            ],
            """));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.True(result.Data.TryGetMonster("chefe", out var boss));
        Assert.Equal(
            [
                new BossPhaseData(60, "saqueador", 2, 5, "furia"),
                new BossPhaseData(30, SelfSkillId: "furia"),
                new BossPhaseData(10, "saqueador", 4, 7),
            ],
            boss.PhaseList);
        Assert.True(boss.PhaseList[0].HasSummon);
        Assert.False(boss.PhaseList[1].HasSummon);
        Assert.True(result.Data.TryGetMonster("saqueador", out var raider));
        Assert.Null(raider.Phases);
        Assert.Empty(raider.PhaseList);
    }

    [Fact]
    public void Phases_InMonsterThatIsNotBoss_AreRefused()
    {
        Assert.Equal(
            "monsters.json: saqueador: phases: só monstro com boss true tem fases",
            SingleError(LoadBoss(BossMonsters(
                string.Empty,
                "\"phases\": [ { \"hpPercent\": 50, \"summonMonsterId\": \"saqueador\", \"summonCount\": 1, \"summonLevel\": 3 } ], "))));
    }

    [Theory]
    [InlineData("[]", "phases: lista vazia")]
    [InlineData("""[ { "summonMonsterId": "saqueador", "summonCount": 1, "summonLevel": 3 } ]""", "phases[0].hpPercent: campo obrigatório ausente")]
    [InlineData("""[ { "hpPercent": 0, "summonMonsterId": "saqueador", "summonCount": 1, "summonLevel": 3 } ]""", "phases[0].hpPercent: 0 é menor que o mínimo 1")]
    [InlineData("""[ { "hpPercent": 100, "summonMonsterId": "saqueador", "summonCount": 1, "summonLevel": 3 } ]""", "phases[0].hpPercent: 100 é maior que o máximo 99")]
    [InlineData("""[ { "hpPercent": 50, "selfSkillId": "furia" }, { "hpPercent": 60, "selfSkillId": "furia" } ]""", "phases[1].hpPercent: 60 não é menor que o da fase anterior (50)")]
    [InlineData("""[ { "hpPercent": 50, "selfSkillId": "furia" }, { "hpPercent": 50, "selfSkillId": "furia" } ]""", "phases[1].hpPercent: 50 não é menor que o da fase anterior (50)")]
    [InlineData("""[ { "hpPercent": 50, "summonMonsterId": "saqueador", "summonCount": 2 } ]""", "phases[0]: summonMonsterId, summonCount e summonLevel vêm juntos")]
    [InlineData("""[ { "hpPercent": 50, "summonLevel": 3 } ]""", "phases[0]: summonMonsterId, summonCount e summonLevel vêm juntos")]
    [InlineData("""[ { "hpPercent": 50, "summonMonsterId": "lobo", "summonCount": 2, "summonLevel": 3 } ]""", "phases[0].summonMonsterId: id 'lobo' não existe em monsters.json")]
    [InlineData("""[ { "hpPercent": 50, "summonMonsterId": "chefe", "summonCount": 2, "summonLevel": 5 } ]""", "phases[0].summonMonsterId: o monstro 'chefe' é chefe; chefe não chama chefe")]
    [InlineData("""[ { "hpPercent": 50, "summonMonsterId": "saqueador", "summonCount": 0, "summonLevel": 3 } ]""", "phases[0].summonCount: 0 é menor que o mínimo 1")]
    [InlineData("""[ { "hpPercent": 50, "summonMonsterId": "saqueador", "summonCount": 5, "summonLevel": 3 } ]""", "phases[0].summonCount: 5 é maior que o máximo 4")]
    [InlineData("""[ { "hpPercent": 50, "summonMonsterId": "saqueador", "summonCount": 2, "summonLevel": 8 } ]""", "phases[0].summonLevel: nível 8 fora da faixa do monstro 'saqueador' (2 a 7)")]
    [InlineData("""[ { "hpPercent": 50, "summonMonsterId": "saqueador", "summonCount": 2, "summonLevel": 1 } ]""", "phases[0].summonLevel: nível 1 fora da faixa do monstro 'saqueador' (2 a 7)")]
    [InlineData("""[ { "hpPercent": 50, "selfSkillId": "chuva" } ]""", "phases[0].selfSkillId: a skill 'chuva' não está na lista skills do chefe")]
    [InlineData("""[ { "hpPercent": 50, "selfSkillId": "mordida" } ]""", "phases[0].selfSkillId: a skill 'mordida' tem alvo inimigo; selfSkillId precisa de alvo proprio")]
    [InlineData("""[ { "hpPercent": 50 } ]""", "phases[0]: fase sem chamado nem selfSkillId")]
    [InlineData("""[ { "hpPercent": 50, "selfSkillId": "furia", "cor": "azul" } ]""", "phases[0].cor: campo desconhecido")]
    public void Boss_InvalidPhases_AreRefused(string phases, string message)
    {
        var skills = phases.Contains("\"mordida\"", StringComparison.Ordinal) ? "[\"mordida\", \"furia\"]" : "[\"furia\"]";

        Assert.Equal(
            $"monsters.json: chefe: {message}",
            SingleError(LoadBoss(BossMonsters($"\"skills\": {skills}, \"phases\": {phases}, "))));
    }

    [Theory]
    [InlineData("chuva", "area_no_chao")]
    [InlineData("furia", "proprio")]
    public void MonsterThatIsNotBoss_WithAreaOrSelfSkill_IsRefused(string skillId, string target)
    {
        Assert.Equal(
            $"monsters.json: saqueador: skills[1]: a skill '{skillId}' tem alvo {target}; só chefe usa skill de área ou de alvo proprio",
            SingleError(LoadBoss(BossMonsters(string.Empty, $"\"skills\": [\"mordida\", \"{skillId}\"], "))));
    }

    [Fact]
    public void Boss_WithAreaAndSelfSkills_IsAccepted()
    {
        var result = LoadBoss(BossMonsters("\"skills\": [\"mordida\", \"furia\", \"chuva\"], "));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.True(result.Data.TryGetMonster("chefe", out var boss));
        Assert.Equal(["mordida", "furia", "chuva"], boss.SkillIds);
    }

    [Fact]
    public void Load_ValidLevels_BuildTheCurveInFileOrder()
    {
        var result = Load();

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.Equal(30, result.Data.Levels.Count);
        Assert.Equal(new LevelData("nivel-1", 1, 100, 10), result.Data.Levels[0]);
        Assert.Equal(new LevelData("nivel-30", 30, 0, 10), result.Data.Levels[29]);
        Assert.Equal(2900, result.Data.ExperienceToNext(29));
        Assert.Equal(0, result.Data.ExperienceToNext(30));
        Assert.Equal(10, result.Data.DeathLossPercent(5));
        Assert.Equal(0, result.Data.ExperienceToNext(31));
    }

    [Fact]
    public void DefaultSpecs_IncludeLevelsAfterMonsters()
    {
        Assert.Equal(
            ["classes", "monsters", "levels", "skills", "items", "dialogs", "npcs", "quests", "appearance"],
            GameDataLoader.DefaultSpecs.Select(s => s.Collection));
    }

    private static string LevelsWith(Func<(string Id, int Level, int ToNext, int Loss)[], IEnumerable<(string Id, int Level, int ToNext, int Loss)>> change) =>
        LevelsJson(change(ValidLevelRows()));

    [Fact]
    public void Load_LevelMissing_IsRefused()
    {
        var result = Load(levels: LevelsWith(rows => rows.Where(r => r.Level != 7)));

        Assert.Equal("levels.json: levels: falta o nível 7", SingleError(result));
    }

    [Fact]
    public void Load_LevelRepeated_IsRefused()
    {
        // O nível 5 aparece duas vezes (com ids diferentes) e o 6 falta.
        var result = Load(levels: LevelsWith(rows => rows.Select(r => r.Level == 6 ? ("nivel-5-b", 5, 600, 10) : r)));

        Assert.Equal(
            [
                "levels.json: nivel-5-b: id: id 'nivel-5-b' diferente de 'nivel-5'",
                "levels.json: levels: nível 5 repetido",
                "levels.json: levels: falta o nível 6",
            ],
            Messages(result));
    }

    [Fact]
    public void Load_LevelsOutOfOrder_IsRefused()
    {
        var result = Load(levels: LevelsWith(rows => rows.OrderBy(r => r.Level == 3 ? 1 : r.Level == 2 ? 2 : r.Level == 1 ? 0 : r.Level)));

        Assert.Equal("levels.json: levels: os níveis precisam estar em ordem crescente", SingleError(result));
    }

    [Fact]
    public void Load_LevelIdDifferentFromLevel_IsRefused()
    {
        var result = Load(levels: LevelsWith(rows => rows.Select(r => r.Level == 4 ? ("nivel-quatro", 4, r.ToNext, r.Loss) : r)));

        Assert.Equal("levels.json: nivel-quatro: id: id 'nivel-quatro' diferente de 'nivel-4'", SingleError(result));
    }

    [Theory]
    [InlineData(1, "levels.json: nivel-30: experienceToNext: o nível 30 é o teto e precisa ter 0, veio 1")]
    [InlineData(500, "levels.json: nivel-30: experienceToNext: o nível 30 é o teto e precisa ter 0, veio 500")]
    public void Load_TopLevelWithExperienceToNext_IsRefused(int toNext, string message)
    {
        var result = Load(levels: LevelsWith(rows => rows.Select(r => r.Level == 30 ? (r.Id, r.Level, toNext, r.Loss) : r)));

        Assert.Equal(message, SingleError(result));
    }

    [Fact]
    public void Load_ZeroExperienceToNextBeforeTop_IsRefused()
    {
        var result = Load(levels: LevelsWith(rows => rows.Select(r => r.Level == 12 ? (r.Id, r.Level, 0, r.Loss) : r)));

        Assert.Equal("levels.json: nivel-12: experienceToNext: 0 é menor que o mínimo 1 antes do nível 30", SingleError(result));
    }

    [Fact]
    public void Load_DeathLossAbove100_IsRefused()
    {
        var result = Load(levels: LevelsWith(rows => rows.Select(r => r.Level == 3 ? (r.Id, r.Level, r.ToNext, 101) : r)));

        Assert.Equal("levels.json: nivel-3: deathLossPercent: 101 é maior que o máximo 100", SingleError(result));
    }

    [Fact]
    public void Load_DeathLossAt0And100_IsAccepted()
    {
        var result = Load(levels: LevelsWith(rows => rows.Select(r => (r.Id, r.Level, r.ToNext, r.Level == 1 ? 0 : 100))));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
    }

    [Fact]
    public void Load_LevelAboveTop_IsRefused()
    {
        var result = Load(levels: LevelsWith(rows => rows.Append(("nivel-31", 31, 0, 10))));

        Assert.Equal("levels.json: nivel-31: level: 31 é maior que o máximo 30", SingleError(result));
    }

    [Fact]
    public void Load_LevelFieldProblems_SkipTheCurveChecks()
    {
        var result = Load(levels: LevelsWith(rows => rows.Select(r => r.Level == 2 ? (r.Id, r.Level, -1, r.Loss) : r)));

        Assert.Equal("levels.json: nivel-2: experienceToNext: -1 é menor que o mínimo 0", SingleError(result));
    }

    [Fact]
    public void Load_RootNotObject_IsRefused()
    {
        Assert.Equal("classes.json: a raiz precisa ser um objeto, veio lista", SingleError(Load(classes: "[]")));
    }

    [Fact]
    public void Load_MissingCollection_IsRefused()
    {
        var result = Load(monsters: """{ "provisorio": true }""");

        Assert.Equal("monsters.json: monsters: campo obrigatório ausente", SingleError(result));
    }

    [Fact]
    public void Load_CollectionNotArray_IsRefused()
    {
        var result = Load(monsters: """{ "provisorio": true, "monsters": {} }""");

        Assert.Equal("monsters.json: monsters: esperado lista, veio objeto", SingleError(result));
    }

    [Fact]
    public void Load_UnknownEnvelopeField_IsRefused()
    {
        var result = Load(classes: """{ "provisorio": true, "classes": [], "versao": 2 }""");

        Assert.Equal("classes.json: versao: campo desconhecido", SingleError(result));
    }

    [Fact]
    public void Load_ElementNotObject_IsRefusedWithPosition()
    {
        var result = Load(classes: """{ "provisorio": true, "classes": [ "dk" ] }""");

        Assert.Equal("classes.json: [0]: esperado objeto, veio texto", SingleError(result));
    }

    [Fact]
    public void Load_MissingRequiredField_IsRefused()
    {
        var result = Load(classes: $$"""
            { "provisorio": true, "classes": [ { "id": "dk", "name": "DK", "role": "Tanque", {{S}} } ] }
            """);

        Assert.Equal("classes.json: dk: weapon: campo obrigatório ausente", SingleError(result));
    }

    [Fact]
    public void Load_MissingId_IsRefusedWithPosition()
    {
        var result = Load(classes: $$"""
            { "provisorio": true, "classes": [ { "name": "DK", "role": "Tanque", "weapon": "Espada", {{S}} } ] }
            """);

        Assert.Equal("classes.json: [0]: id: campo obrigatório ausente", SingleError(result));
    }

    [Theory]
    [InlineData("\"2\"", "esperado número inteiro, veio texto")]
    [InlineData("2.5", "esperado número inteiro, veio 2.5")]
    [InlineData("99999999999", "esperado número inteiro, veio 99999999999")]
    public void Load_WrongNumberType_IsRefused(string value, string message)
    {
        var result = Load(monsters: $$"""
            { "provisorio": true, "monsters": [
              { "id": "saqueador", "name": "Saqueador", "minLevel": {{value}}, "maxLevel": 7, "behavior": "agressivo", {{M}} } ] }
            """);

        Assert.Equal($"monsters.json: saqueador: minLevel: {message}", SingleError(result));
    }

    [Fact]
    public void Load_TextFieldWithNumber_IsRefused()
    {
        var result = Load(classes: $$"""
            { "provisorio": true, "classes": [ { "id": "dk", "name": 7, "role": "Tanque", "weapon": "Espada", {{S}} } ] }
            """);

        Assert.Equal("classes.json: dk: name: esperado texto, veio número", SingleError(result));
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"   \"")]
    public void Load_EmptyText_IsRefused(string value)
    {
        var result = Load(classes: $$"""
            { "provisorio": true, "classes": [ { "id": "dk", "name": "DK", "role": {{value}}, "weapon": "Espada", {{S}} } ] }
            """);

        Assert.Equal("classes.json: dk: role: texto vazio", SingleError(result));
    }

    [Fact]
    public void Load_ClassDescription_IsRead()
    {
        var result = Load(classes: $$"""
            { "provisorio": true, "classes": [
              { "id": "dk", "name": "DK", "role": "Tanque", "weapon": "Espada", "description": "Segura a linha.", {{S}} } ] }
            """);

        Assert.True(result.Success);
        Assert.Equal("Segura a linha.", Assert.Single(result.Data.Classes).Description);
    }

    [Fact]
    public void Load_ClassWithoutDescription_HasNullDescription()
    {
        var result = Load();

        Assert.True(result.Success);
        Assert.All(result.Data.Classes, c => Assert.Null(c.Description));
    }

    [Theory]
    [InlineData("\"\"", "texto vazio")]
    [InlineData("\"   \"", "texto vazio")]
    [InlineData("7", "esperado texto, veio número")]
    [InlineData("null", "esperado texto, veio null")]
    public void Load_ClassDescriptionEmptyOrNotText_IsRefused(string value, string problem)
    {
        var result = Load(classes: $$"""
            { "provisorio": true, "classes": [
              { "id": "dk", "name": "DK", "role": "Tanque", "weapon": "Espada", "description": {{value}}, {{S}} } ] }
            """);

        Assert.Equal($"classes.json: dk: description: {problem}", SingleError(result));
    }

    [Fact]
    public void ClassData_Equality_ConsidersDescription()
    {
        var stats = new CharacterStats(1, 1, 0, 0, 0, 0, 100, 1, 0, 0);
        var a = new ClassData("dk", "DK", "Tanque", "Espada", stats, stats, Description: "Texto");
        var same = new ClassData("dk", "DK", "Tanque", "Espada", stats, stats, Description: "Texto");
        var other = new ClassData("dk", "DK", "Tanque", "Espada", stats, stats, Description: "Outro");
        var none = new ClassData("dk", "DK", "Tanque", "Espada", stats, stats);

        Assert.Equal(a, same);
        Assert.Equal(a.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(a, other);
        Assert.NotEqual(a, none);
    }

    [Fact]
    public void Load_BehaviorOutsideAllowedValues_IsRefused()
    {
        var result = Load(monsters: $$"""
            { "provisorio": true, "monsters": [
              { "id": "saqueador", "name": "Saqueador", "minLevel": 2, "maxLevel": 7, "behavior": "bravo", {{M}} } ] }
            """);

        Assert.Equal(
            "monsters.json: saqueador: behavior: valor 'bravo' não é passivo, defensivo nem agressivo",
            SingleError(result));
    }

    [Fact]
    public void Load_UnknownElementField_IsRefused()
    {
        var result = Load(classes: $$"""
            { "provisorio": true, "classes": [
              { "id": "dk", "name": "DK", "role": "Tanque", "weapon": "Espada", "forca": 10, {{S}} } ] }
            """);

        Assert.Equal("classes.json: dk: forca: campo desconhecido", SingleError(result));
    }

    [Fact]
    public void Load_RepeatedFieldInElement_IsRefused()
    {
        var result = Load(classes: $$"""
            { "provisorio": true, "classes": [
              { "id": "dk", "name": "DK", "name": "Outro", "role": "Tanque", "weapon": "Espada", {{S}} } ] }
            """);

        Assert.Equal("classes.json: dk: name: campo repetido", SingleError(result));
    }

    [Fact]
    public void Load_RepeatedId_IsRefusedWithPositions()
    {
        var result = Load(classes: $$"""
            { "provisorio": true, "classes": [
              { "id": "dk", "name": "DK", "role": "Tanque", "weapon": "Espada", {{S}} },
              { "id": "dk", "name": "DK", "role": "Tanque", "weapon": "Espada", {{S}} } ] }
            """);

        Assert.Equal("classes.json: [1]: id: id 'dk' repetido (já usado em [0])", SingleError(result));
    }

    [Theory]
    [InlineData("DK")]
    [InlineData("-dk")]
    [InlineData("dk-")]
    [InlineData("d--k")]
    [InlineData("coração")]
    [InlineData("d k")]
    [InlineData("")]
    public void Load_IdOutsideConvention_IsRefusedWithPosition(string id)
    {
        var result = Load(classes: $$"""
            { "provisorio": true, "classes": [ { "id": "{{id}}", "name": "DK", "role": "Tanque", "weapon": "Espada", {{S}} } ] }
            """);

        Assert.StartsWith($"classes.json: [0]: id: id '{id}' fora da convenção", SingleError(result));
    }

    [Theory]
    [InlineData("dk", true)]
    [InlineData("coelho-de-chifre", true)]
    [InlineData("zona2", true)]
    [InlineData("DK", false)]
    [InlineData("-a", false)]
    [InlineData("a-", false)]
    [InlineData("a--b", false)]
    [InlineData("a_b", false)]
    [InlineData("dk\n", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValidId_FollowsConvention(string? id, bool expected)
    {
        Assert.Equal(expected, GameDataLoader.IsValidId(id));
    }

    [Theory]
    [InlineData(0, 2, "minLevel: 0 é menor que o mínimo 1")]
    [InlineData(4, 2, "maxLevel: 2 é menor que minLevel (4)")]
    public void Load_InvalidLevelRange_IsRefused(int min, int max, string message)
    {
        var result = Load(monsters: $$"""
            { "provisorio": true, "monsters": [
              { "id": "saqueador", "name": "Saqueador", "minLevel": {{min}}, "maxLevel": {{max}}, "behavior": "agressivo", {{M}} } ] }
            """);

        Assert.Equal($"monsters.json: saqueador: {message}", SingleError(result));
    }

    [Fact]
    public void Load_SameMinAndMaxLevel_IsAccepted()
    {
        var result = Load(monsters: $$"""
            { "provisorio": true, "monsters": [
              { "id": "saqueador", "name": "Saqueador", "minLevel": 3, "maxLevel": 3, "behavior": "agressivo", {{M}} } ] }
            """);

        Assert.True(result.Success);
    }

    /// <summary>Uma classe <c>dk</c> com os atributos de <see cref="S"/>, trocando ou tirando campos.</summary>
    private static string DkWithStats(string? omit = null, params (string Field, string Value)[] overrides)
    {
        var values = new[] { 100, 10, 50, 5, 10, 2, 5, 1, 8, 2, 6, 1, 1500, 0, 1, 0, 20, 2, 10, 1 }
            .Select((v, i) => (Field: StatFields[i], Value: v.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            .Prepend((Field: "basicAttack", Value: "\"fisico\""))
            .Where(f => f.Field != omit)
            .Select(f => overrides.FirstOrDefault(x => x.Field == f.Field) is { Field: not null } hit ? hit : f)
            .Select(f => $"\"{f.Field}\": {f.Value}");
        return $$"""
            { "provisorio": true, "classes": [
              { "id": "dk", "name": "DK", "role": "Tanque", "weapon": "Espada", {{string.Join(", ", values)}} } ] }
            """;
    }

    [Theory]
    [InlineData("\"fisico\"", AttackType.Physical)]
    [InlineData("\"magico\"", AttackType.Magic)]
    public void Load_BasicAttack_IsReadIntoClassData(string value, AttackType expected)
    {
        var result = Load(classes: DkWithStats(null, ("basicAttack", value)));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.Equal(expected, Assert.Single(result.Data.Classes).BasicAttack);
    }

    [Fact]
    public void ClassesSpec_HasBasicAttackAsRequiredChoice()
    {
        var field = Assert.Single(GameDataLoader.ClassesSpec.Fields, f => f.Name == "basicAttack");

        Assert.Equal(DataFieldKind.Choice, field.Kind);
        Assert.True(field.Required);
        Assert.Equal(["fisico", "magico"], field.AllowedValues!);
    }

    // Equipamento inicial (startingEquipment)

    /// <summary>Itens de teste para o <c>startingEquipment</c>.</summary>
    private const string StartingItems = """
        {
          "provisorio": true,
          "items": [
            { "id": "espada", "name": "Espada", "type": "equipamento", "stackable": false, "maxStack": 1, "slot": "mao_principal", "allowedClasses": ["dk"], "requiredLevel": 1, "twoHanded": false, "bonuses": { "physicalAttack": 2 } },
            { "id": "montante", "name": "Montante", "type": "equipamento", "stackable": false, "maxStack": 1, "slot": "mao_principal", "allowedClasses": ["dk"], "requiredLevel": 1, "twoHanded": true, "bonuses": {} },
            { "id": "escudo", "name": "Escudo", "type": "equipamento", "stackable": false, "maxStack": 1, "slot": "mao_secundaria", "allowedClasses": ["dk"], "requiredLevel": 1, "twoHanded": false, "bonuses": {} },
            { "id": "cajado", "name": "Cajado", "type": "equipamento", "stackable": false, "maxStack": 1, "slot": "mao_principal", "allowedClasses": ["mago"], "requiredLevel": 1, "twoHanded": true, "bonuses": {} },
            { "id": "gibao", "name": "Gibão", "type": "equipamento", "stackable": false, "maxStack": 1, "slot": "torso", "allowedClasses": ["dk", "mago"], "requiredLevel": 1, "twoHanded": false, "bonuses": {} },
            { "id": "couraca", "name": "Couraça", "type": "equipamento", "stackable": false, "maxStack": 1, "slot": "torso", "allowedClasses": ["dk"], "requiredLevel": 1, "twoHanded": false, "bonuses": {} },
            { "id": "elmo-alto", "name": "Elmo Alto", "type": "equipamento", "stackable": false, "maxStack": 1, "slot": "elmo", "allowedClasses": ["dk"], "requiredLevel": 3, "twoHanded": false, "bonuses": {} },
            { "id": "pedra", "name": "Pedra", "type": "missao", "stackable": true, "maxStack": 5 }
          ]
        }
        """;

    /// <summary>Carga com o DK levando o <c>startingEquipment</c> dado (JSON cru) e os itens de teste.</summary>
    private static GameDataLoadResult LoadStarting(string startingEquipment) =>
        GameDataLoader.Load(new Dictionary<string, string>
        {
            ["classes.json"] = $$"""
                {
                  "provisorio": true,
                  "classes": [
                    { "id": "dk", "name": "DK", "role": "Tanque", "weapon": "Espada", "startingEquipment": {{startingEquipment}}, {{S}} },
                    { "id": "mago", "name": "Mago", "role": "Magia", "weapon": "Cajado", {{S}} }
                  ]
                }
                """,
            ["monsters.json"] = ValidMonsters,
            ["levels.json"] = ValidLevels,
            ["skills.json"] = EmptySkills,
            ["items.json"] = StartingItems,
            ["dialogs.json"] = EmptyDialogs,
            ["npcs.json"] = EmptyNpcs,
            ["quests.json"] = EmptyQuests,
            ["appearance.json"] = ValidAppearance,
        });

    [Fact]
    public void ClassesSpec_HasStartingEquipmentAsOptionalItemList()
    {
        var field = Assert.Single(GameDataLoader.ClassesSpec.Fields, f => f.Name == "startingEquipment");

        Assert.Equal(DataFieldKind.ReferenceList, field.Kind);
        Assert.False(field.Required);
        Assert.Equal("items", field.ReferencedCollection);
    }

    [Fact]
    public void Load_StartingEquipment_IsReadInFileOrderAndOptional()
    {
        var result = LoadStarting("""["espada", "escudo", "gibao"]""");

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.True(result.Data.TryGetClass("dk", out var dk));
        Assert.Equal(["espada", "escudo", "gibao"], dk.StartingEquipment!);
        Assert.True(result.Data.TryGetClass("mago", out var mago));
        Assert.Null(mago.StartingEquipment);
    }

    [Theory]
    [InlineData("""["pedra"]""", "startingEquipment[0]: item 'pedra' não é equipamento")]
    [InlineData("""["cajado"]""", "startingEquipment[0]: a classe 'dk' não está nas classes permitidas do item 'cajado'")]
    [InlineData("""["elmo-alto"]""", "startingEquipment[0]: item 'elmo-alto' exige o nível 3; o equipamento inicial precisa ser do nível 1")]
    [InlineData("""["gibao", "couraca"]""", "startingEquipment[1]: item 'couraca' no espaço torso, já ocupado por 'gibao'")]
    [InlineData("""["escudo", "montante"]""", "startingEquipment[0]: item 'escudo' na mao_secundaria com a arma de duas mãos 'montante'")]
    [InlineData("""["sumido"]""", "startingEquipment[0]: id 'sumido' não existe em items.json")]
    [InlineData("""["espada", "espada"]""", "startingEquipment[1]: id 'espada' repetido")]
    [InlineData("[]", "startingEquipment: lista vazia")]
    public void Load_InvalidStartingEquipment_IsRefused(string startingEquipment, string message)
    {
        Assert.Equal($"classes.json: dk: {message}", SingleError(LoadStarting(startingEquipment)));
    }

    // Skill inicial (startingSkill)

    /// <summary>Skills de teste para o <c>startingSkill</c>.</summary>
    private const string StartingSkills = """
        {
          "provisorio": true,
          "skills": [
            { "id": "golpe", "name": "Golpe", "description": "d", "classId": "dk", "requiredLevel": 1, "manaCost": 3, "cooldownMs": 2000, "rangeTiles": 3, "targetType": "inimigo", "areaRadiusTiles": 0, "effects": [ { "type": "dano", "attackType": "fisico", "power": 8, "attackPercent": 120 } ] },
            { "id": "seta", "name": "Seta", "description": "d", "classId": "mago", "requiredLevel": 1, "manaCost": 4, "cooldownMs": 2000, "rangeTiles": 5, "targetType": "inimigo", "areaRadiusTiles": 0, "effects": [ { "type": "dano", "attackType": "magico", "power": 8, "attackPercent": 120 } ] },
            { "id": "golpe-alto", "name": "Golpe Alto", "description": "d", "classId": "dk", "requiredLevel": 5, "manaCost": 3, "cooldownMs": 2000, "rangeTiles": 3, "targetType": "inimigo", "areaRadiusTiles": 0, "effects": [ { "type": "dano", "attackType": "fisico", "power": 8, "attackPercent": 120 } ] },
            { "id": "muralha", "name": "Muralha", "description": "d", "classId": "dk", "requiredLevel": 1, "manaCost": 3, "cooldownMs": 2000, "rangeTiles": 0, "targetType": "proprio", "areaRadiusTiles": 0, "effects": [ { "type": "buff", "stat": "physicalDefense", "mode": "porcentagem", "value": 50, "durationMs": 10000 } ] },
            { "id": "rasteira", "name": "Rasteira", "description": "d", "classId": "dk", "requiredLevel": 1, "manaCost": 3, "cooldownMs": 2000, "rangeTiles": 3, "targetType": "inimigo", "areaRadiusTiles": 0, "effects": [ { "type": "debuff", "stat": "stepDurationMs", "mode": "porcentagem", "value": 50, "durationMs": 4000 } ] }
          ]
        }
        """;

    /// <summary>Carga com o DK levando o <c>startingSkill</c> dado (JSON cru) e as skills de teste.</summary>
    private static GameDataLoadResult LoadStartingSkill(string startingSkill) =>
        GameDataLoader.Load(new Dictionary<string, string>
        {
            ["classes.json"] = $$"""
                {
                  "provisorio": true,
                  "classes": [
                    { "id": "dk", "name": "DK", "role": "Tanque", "weapon": "Espada", "startingSkill": {{startingSkill}}, {{S}} },
                    { "id": "mago", "name": "Mago", "role": "Magia", "weapon": "Cajado", {{S}} }
                  ]
                }
                """,
            ["monsters.json"] = ValidMonsters,
            ["levels.json"] = ValidLevels,
            ["skills.json"] = StartingSkills,
            ["items.json"] = EmptyItems,
            ["dialogs.json"] = EmptyDialogs,
            ["npcs.json"] = EmptyNpcs,
            ["quests.json"] = EmptyQuests,
            ["appearance.json"] = ValidAppearance,
        });

    [Fact]
    public void ClassesSpec_HasStartingSkillAsOptionalSkillReference()
    {
        var field = Assert.Single(GameDataLoader.ClassesSpec.Fields, f => f.Name == "startingSkill");

        Assert.Equal(DataFieldKind.Reference, field.Kind);
        Assert.False(field.Required);
        Assert.Equal("skills", field.ReferencedCollection);
    }

    [Fact]
    public void Load_StartingSkill_IsReadAndOptional()
    {
        var result = LoadStartingSkill("\"golpe\"");

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.True(result.Data.TryGetClass("dk", out var dk));
        Assert.Equal("golpe", dk.StartingSkill);
        Assert.True(result.Data.TryGetClass("mago", out var mago));
        Assert.Null(mago.StartingSkill);
        Assert.Equal("golpe", result.Data.StartingSkillOf("dk")?.Id);
        Assert.Null(result.Data.StartingSkillOf("mago"));
        Assert.Null(result.Data.StartingSkillOf(null));
        Assert.True(result.Data.IsStartingSkill("golpe"));
        Assert.False(result.Data.IsStartingSkill("seta"));
    }

    [Theory]
    [InlineData("\"sumida\"", "startingSkill: id 'sumida' não existe em skills.json")]
    [InlineData("\"seta\"", "startingSkill: a skill 'seta' é da classe 'mago'; a skill inicial precisa ser da classe 'dk'")]
    [InlineData("\"golpe-alto\"", "startingSkill: a skill 'golpe-alto' exige o nível 5; a skill inicial precisa ser do nível 1")]
    [InlineData("\"muralha\"", "startingSkill: a skill 'muralha' tem alvo proprio; a skill inicial precisa de alvo inimigo")]
    [InlineData("\"rasteira\"", "startingSkill: a skill 'rasteira' não tem efeito dano; a skill inicial precisa causar dano")]
    public void Load_InvalidStartingSkill_IsRefused(string startingSkill, string message)
    {
        var errors = Messages(LoadStartingSkill(startingSkill));

        // A Muralha (alvo proprio) também não tem dano: os dois erros aparecem.
        Assert.Contains($"classes.json: dk: {message}", errors);
    }

    [Fact]
    public void Load_StartingSkillWithoutDamage_IsRefusedAlone()
    {
        Assert.Equal(
            "classes.json: dk: startingSkill: a skill 'rasteira' não tem efeito dano; a skill inicial precisa causar dano",
            SingleError(LoadStartingSkill("\"rasteira\"")));
    }

    [Fact]
    public void Load_MissingBasicAttack_IsRefused()
    {
        var result = Load(classes: DkWithStats(omit: "basicAttack"));

        Assert.Equal("classes.json: dk: basicAttack: campo obrigatório ausente", SingleError(result));
    }

    [Theory]
    [InlineData("\"físico\"", "valor 'físico' não é fisico nem magico")]
    [InlineData("\"Magico\"", "valor 'Magico' não é fisico nem magico")]
    [InlineData("\"misto\"", "valor 'misto' não é fisico nem magico")]
    [InlineData("1", "esperado texto, veio número")]
    public void Load_BasicAttackOutsideAllowedValues_IsRefused(string value, string message)
    {
        var result = Load(classes: DkWithStats(null, ("basicAttack", value)));

        Assert.Equal($"classes.json: dk: basicAttack: {message}", SingleError(result));
    }

    [Fact]
    public void Load_ClassStats_BuildLevel1AndPerLevel()
    {
        var result = Load(classes: DkWithStats());

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        var dk = Assert.Single(result.Data.Classes);
        Assert.Equal(new CharacterStats(100, 50, 10, 5, 8, 6, 1500, 1, 20, 10), dk.Level1);
        Assert.Equal(new CharacterStats(10, 5, 2, 1, 2, 1, 0, 0, 2, 1), dk.PerLevel);
    }

    [Fact]
    public void ClassesSpec_HasTheTwentyStatFieldsAsRequiredIntegers()
    {
        var integers = GameDataLoader.ClassesSpec.Fields.Where(f => f.Kind == DataFieldKind.Integer).ToArray();

        Assert.Equal(StatFields, integers.Select(f => f.Name));
        Assert.All(integers, f => Assert.True(f.Required));
    }

    [Theory]
    [InlineData("maxHp")]
    [InlineData("mpRegenTenthsPerLevel")]
    [InlineData("attackRangeTiles")]
    public void Load_MissingStatField_IsRefused(string field)
    {
        var result = Load(classes: DkWithStats(omit: field));

        Assert.Equal($"classes.json: dk: {field}: campo obrigatório ausente", SingleError(result));
    }

    [Theory]
    [InlineData("maxHp", "0", "0 é menor que o mínimo 1")]
    [InlineData("maxMp", "0", "0 é menor que o mínimo 1")]
    [InlineData("attackRangeTiles", "0", "0 é menor que o mínimo 1")]
    [InlineData("attackIntervalMs", "99", "99 é menor que o mínimo 100")]
    [InlineData("physicalAttack", "-1", "-1 é menor que o mínimo 0")]
    [InlineData("maxHpPerLevel", "-1", "-1 é menor que o mínimo 0")]
    [InlineData("attackIntervalMsPerLevel", "-5", "-5 é menor que o mínimo 0")]
    [InlineData("hpRegenTenths", "2.5", "esperado número inteiro, veio 2.5")]
    [InlineData("magicDefense", "\"6\"", "esperado número inteiro, veio texto")]
    [InlineData("mpRegenTenthsPerLevel", "null", "esperado número inteiro, veio null")]
    public void Load_InvalidStatValue_IsRefused(string field, string value, string message)
    {
        var result = Load(classes: DkWithStats(null, (field, value)));

        Assert.Equal($"classes.json: dk: {field}: {message}", SingleError(result));
    }

    [Fact]
    public void Load_StatValuesAtTheMinimum_AreAccepted()
    {
        var result = Load(classes: DkWithStats(
            null, ("maxHp", "1"), ("maxMp", "1"), ("attackRangeTiles", "1"), ("attackIntervalMs", "100"), ("physicalAttack", "0")));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
    }

    [Fact]
    public void Load_ManyStatProblems_ReportsAllInOneLoad()
    {
        var result = Load(classes: DkWithStats("maxMp", ("maxHp", "0"), ("hpRegenTenths", "1.5")));

        Assert.Equal(
            [
                "classes.json: dk: maxHp: 0 é menor que o mínimo 1",
                "classes.json: dk: maxMp: campo obrigatório ausente",
                "classes.json: dk: hpRegenTenths: esperado número inteiro, veio 1.5",
            ],
            Messages(result));
    }

    /// <summary>Um <c>saqueador</c> com os números de <see cref="M"/>, trocando ou tirando campos.</summary>
    private static string SaqueadorWith(string? omit = null, params (string Field, string Value)[] overrides)
    {
        var values = new[] { 45, 8, 11, 3, 0, 0, 4, 1, 3, 1, 1600, 1, 300, 5, 12, 45000, 20, 5 }
            .Select((v, i) => (Field: MonsterNumberFields[i], Value: v.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            .Prepend((Field: "basicAttack", Value: "\"fisico\""))
            .Where(f => f.Field != omit)
            .Select(f => overrides.FirstOrDefault(x => x.Field == f.Field) is { Field: not null } hit ? hit : f)
            .Select(f => $"\"{f.Field}\": {f.Value}");
        return $$"""
            { "provisorio": true, "monsters": [
              { "id": "saqueador", "name": "Saqueador", "minLevel": 2, "maxLevel": 7, "behavior": "agressivo", {{string.Join(", ", values)}} } ] }
            """;
    }

    [Fact]
    public void MonstersSpec_HasTheNumberFieldsAsRequiredIntegers()
    {
        var integers = GameDataLoader.MonstersSpec.Fields
            .Where(f => f.Kind == DataFieldKind.Integer
                && f.Name is not ("minLevel" or "maxLevel" or "minGroupSize" or "maxGroupSize"))
            .ToArray();

        Assert.Equal(MonsterNumberFields, integers.Select(f => f.Name));
        Assert.All(integers, f => Assert.True(f.Required));
        var basicAttack = Assert.Single(GameDataLoader.MonstersSpec.Fields, f => f.Name == "basicAttack");
        Assert.Equal(DataFieldKind.Choice, basicAttack.Kind);
        Assert.True(basicAttack.Required);
    }

    [Fact]
    public void Load_MonsterNumbers_BuildMonsterData()
    {
        var result = Load(monsters: SaqueadorWith(null, ("basicAttack", "\"magico\"")));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.Equal(ExpectedSaqueador with { BasicAttack = AttackType.Magic }, Assert.Single(result.Data.Monsters));
    }

    [Theory]
    [InlineData("basicAttack")]
    [InlineData("maxHp")]
    [InlineData("magicDefensePerLevel")]
    [InlineData("stepDurationMs")]
    [InlineData("perceptionRadiusTiles")]
    [InlineData("chaseRadiusTiles")]
    [InlineData("respawnMs")]
    [InlineData("experience")]
    [InlineData("experiencePerLevel")]
    public void Load_MissingMonsterField_IsRefused(string field)
    {
        var result = Load(monsters: SaqueadorWith(omit: field));

        Assert.Equal($"monsters.json: saqueador: {field}: campo obrigatório ausente", SingleError(result));
    }

    [Theory]
    [InlineData("maxHp", "0", "0 é menor que o mínimo 1")]
    [InlineData("maxHpPerLevel", "-1", "-1 é menor que o mínimo 0")]
    [InlineData("physicalAttack", "-1", "-1 é menor que o mínimo 0")]
    [InlineData("magicDefensePerLevel", "-1", "-1 é menor que o mínimo 0")]
    [InlineData("attackIntervalMs", "99", "99 é menor que o mínimo 100")]
    [InlineData("attackRangeTiles", "0", "0 é menor que o mínimo 1")]
    [InlineData("stepDurationMs", "49", "49 é menor que o mínimo 50")]
    [InlineData("perceptionRadiusTiles", "-1", "-1 é menor que o mínimo 0")]
    [InlineData("chaseRadiusTiles", "4", "4 é menor que perceptionRadiusTiles (5)")]
    [InlineData("respawnMs", "999", "999 é menor que o mínimo 1000")]
    [InlineData("experience", "-1", "-1 é menor que o mínimo 0")]
    [InlineData("experiencePerLevel", "1.5", "esperado número inteiro, veio 1.5")]
    [InlineData("basicAttack", "\"misto\"", "valor 'misto' não é fisico nem magico")]
    public void Load_InvalidMonsterValue_IsRefused(string field, string value, string message)
    {
        var result = Load(monsters: SaqueadorWith(null, (field, value)));

        Assert.Equal($"monsters.json: saqueador: {field}: {message}", SingleError(result));
    }

    [Fact]
    public void Load_ChaseRadiusZero_IsRefusedByMinimumOnly()
    {
        var result = Load(monsters: SaqueadorWith(null, ("perceptionRadiusTiles", "0"), ("chaseRadiusTiles", "0")));

        Assert.Equal("monsters.json: saqueador: chaseRadiusTiles: 0 é menor que o mínimo 1", SingleError(result));
    }

    [Fact]
    public void Load_MonsterValuesAtTheMinimum_AreAccepted()
    {
        var result = Load(monsters: SaqueadorWith(
            null,
            ("maxHp", "1"),
            ("attackIntervalMs", "100"),
            ("attackRangeTiles", "1"),
            ("stepDurationMs", "50"),
            ("perceptionRadiusTiles", "0"),
            ("chaseRadiusTiles", "1"),
            ("respawnMs", "1000"),
            ("experience", "0")));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
    }

    [Fact]
    public void Load_ManyProblems_ReportsAllInOneLoad()
    {
        // Dois erros em elementos diferentes (javali e saqueador) e dois no
        // mesmo elemento (coelho), mais erros no outro arquivo.
        var result = Load(
            classes: $$"""{ "classes": [ { "id": "dk", "name": "DK", "role": "Tanque", {{S}} } ] }""",
            monsters: $$"""
                { "provisorio": true, "monsters": [
                  { "id": "coelho-de-chifre", "name": 1, "minLevel": 1, "maxLevel": 2, {{M}} },
                  { "id": "javali-do-campo", "name": "Javali", "minLevel": 2, "maxLevel": 4, "behavior": "manso", {{M}} },
                  { "id": "saqueador", "name": "Saqueador", "minLevel": 2, "maxLevel": 7, "behavior": "agressivo", "cor": "x", {{M}} } ] }
                """);

        Assert.False(result.Success);
        Assert.Equal(
            [
                "classes.json: provisorio: campo obrigatório ausente",
                "classes.json: dk: weapon: campo obrigatório ausente",
                "monsters.json: coelho-de-chifre: name: esperado texto, veio número",
                "monsters.json: coelho-de-chifre: behavior: campo obrigatório ausente",
                "monsters.json: javali-do-campo: behavior: valor 'manso' não é passivo, defensivo nem agressivo",
                "monsters.json: saqueador: cor: campo desconhecido",
            ],
            Messages(result));
    }

    [Fact]
    public void LoadDirectory_FileWithManyProblems_ReportsAllErrors()
    {
        var result = GameDataLoader.LoadDirectory(CasesDir("varios-erros"));

        Assert.False(result.Success);
        Assert.Equal(
            [
                "classes.json: provisorio: campo obrigatório ausente",
                "classes.json: [1]: id: id 'Arqueiro' fora da convenção (minúsculas sem acento, algarismos e hífen simples entre as partes)",
                "classes.json: mago: cor: campo desconhecido",
                "classes.json: mago: name: esperado texto, veio número",
                "classes.json: mago: role: campo obrigatório ausente",
                "classes.json: [3]: id: id 'dk' repetido (já usado em [0])",
                "monsters.json: saqueador: behavior: valor 'bravo' não é passivo, defensivo nem agressivo",
                "monsters.json: javali-do-campo: name: texto vazio",
                "monsters.json: javali-do-campo: maxLevel: 2 é menor que minLevel (4)",
                "monsters.json: coelho-de-chifre: minLevel: 0 é menor que o mínimo 1",
                "monsters.json: coelho-de-chifre: maxLevel: esperado número inteiro, veio 1.5",
            ],
            Messages(result));
    }

    [Fact]
    public void LoadDirectory_MalformedFile_IsRefusedAndOtherFileStillValidated()
    {
        var result = GameDataLoader.LoadDirectory(CasesDir("malformado"));

        Assert.StartsWith("classes.json: JSON malformado (linha ", SingleError(result));
    }

    [Fact]
    public void LoadDirectory_MissingFile_IsRefused()
    {
        Assert.Equal("monsters.json: arquivo ausente", SingleError(GameDataLoader.LoadDirectory(CasesDir("sem-monstros"))));
    }

    [Fact]
    public void LoadDirectory_MissingDirectory_ReportsEveryFileAsMissing()
    {
        var result = GameDataLoader.LoadDirectory(CasesDir("nao-existe"));

        Assert.Equal(
            [
                "classes.json: arquivo ausente",
                "monsters.json: arquivo ausente",
                "levels.json: arquivo ausente",
                "skills.json: arquivo ausente",
                "items.json: arquivo ausente",
                "dialogs.json: arquivo ausente",
                "npcs.json: arquivo ausente",
                "quests.json: arquivo ausente",
                "appearance.json: arquivo ausente",
            ],
            Messages(result));
    }

    // Referência entre coleções: classes e monstros ainda não se referenciam,
    // então o teste usa uma especificação própria com um campo que aponta para classes.
    private static readonly DataFileSpec TrainersSpec = new(
        "trainers",
        [
            new DataFieldSpec("classId", DataFieldKind.Reference, ReferencedCollection: "classes"),
            new DataFieldSpec("note", DataFieldKind.Text, Required: false),
        ]);

    private static GameDataLoadResult LoadWithTrainers(string trainers) =>
        GameDataLoader.Load(
            new Dictionary<string, string>
            {
                ["classes.json"] = ValidClasses,
                ["monsters.json"] = ValidMonsters,
                ["levels.json"] = ValidLevels,
                ["skills.json"] = EmptySkills,
                ["items.json"] = EmptyItems,
                ["dialogs.json"] = EmptyDialogs,
                ["npcs.json"] = EmptyNpcs,
                ["quests.json"] = EmptyQuests,
                ["appearance.json"] = ValidAppearance,
                ["trainers.json"] = trainers,
            },
            [.. GameDataLoader.DefaultSpecs, TrainersSpec]);

    [Fact]
    public void Load_ReferenceToExistingId_IsAccepted()
    {
        var result = LoadWithTrainers("""
            { "provisorio": true, "trainers": [ { "id": "mestre-de-armas", "classId": "dk" } ] }
            """);

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.Equal(2, result.Data.Classes.Count);
    }

    [Fact]
    public void Load_ReferenceToMissingId_IsRefused()
    {
        var result = LoadWithTrainers("""
            { "provisorio": true, "trainers": [
              { "id": "mestre-de-armas", "classId": "dk" },
              { "id": "mestre-do-arco", "classId": "arqueiro", "note": "fica na vila" } ] }
            """);

        Assert.Equal("trainers.json: mestre-do-arco: classId: id 'arqueiro' não existe em classes.json", SingleError(result));
    }

    [Fact]
    public void Load_ReferenceWithOtherCase_IsRefused()
    {
        var result = LoadWithTrainers("""
            { "provisorio": true, "trainers": [ { "id": "mestre-de-armas", "classId": "DK" } ] }
            """);

        Assert.Equal("trainers.json: mestre-de-armas: classId: id 'DK' não existe em classes.json", SingleError(result));
    }

    [Fact]
    public void Load_OptionalFieldWithWrongType_IsRefused()
    {
        var result = LoadWithTrainers("""
            { "provisorio": true, "trainers": [ { "id": "mestre-de-armas", "classId": "dk", "note": 3 } ] }
            """);

        Assert.Equal("trainers.json: mestre-de-armas: note: esperado texto, veio número", SingleError(result));
    }

    [Fact]
    public void Load_SpecReferencingUnknownCollection_Throws()
    {
        var spec = new DataFileSpec(
            "trainers", [new DataFieldSpec("classId", DataFieldKind.Reference, ReferencedCollection: "racas")]);

        Assert.Throws<ArgumentException>(() =>
            GameDataLoader.Load(new Dictionary<string, string>(), [.. GameDataLoader.DefaultSpecs, spec]));
    }

    [Fact]
    public void DataError_WithoutItemAndField_JoinsOnlyFileAndMessage()
    {
        Assert.Equal("classes.json: arquivo ausente", new DataError("classes.json", null, null, "arquivo ausente").ToString());
    }
}
