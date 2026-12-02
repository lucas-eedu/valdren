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

    private static string CasesDir(string name) => Path.Combine(AppContext.BaseDirectory, "GameData", name);

    private static GameDataLoadResult Load(string classes = ValidClasses, string monsters = ValidMonsters) =>
        GameDataLoader.Load(new Dictionary<string, string>
        {
            ["classes.json"] = classes,
            ["monsters.json"] = monsters,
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
        var result = GameDataLoader.Load(new Dictionary<string, string> { ["classes.json"] = ValidClasses });

        Assert.Equal("monsters.json: arquivo ausente", SingleError(result));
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
            .Where(f => f.Kind == DataFieldKind.Integer && f.Name is not ("minLevel" or "maxLevel"))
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

        Assert.Equal(["classes.json: arquivo ausente", "monsters.json: arquivo ausente"], Messages(result));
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
