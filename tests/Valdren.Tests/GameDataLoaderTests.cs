using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Validação do <see cref="GameDataLoader"/>: cada problema vira uma mensagem
/// com arquivo, id (ou posição) e campo, e todos aparecem numa única carga.
/// </summary>
public class GameDataLoaderTests
{
    private const string ValidClasses = """
        {
          "provisorio": true,
          "classes": [
            { "id": "dk", "name": "DK", "role": "Tanque", "weapon": "Espada" },
            { "id": "mago", "name": "Mago", "role": "Magia", "weapon": "Cajado" }
          ]
        }
        """;

    private const string ValidMonsters = """
        {
          "provisorio": true,
          "monsters": [
            { "id": "saqueador", "name": "Saqueador", "minLevel": 2, "maxLevel": 7, "behavior": "agressivo" }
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
        Assert.Equal(
            new MonsterData("saqueador", "Saqueador", 2, 7, MonsterBehavior.Aggressive),
            Assert.Single(result.Data.Monsters));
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
        var result = Load(classes: """
            { "provisorio": true, "classes": [ { "id": "dk", "name": "DK", "role": "Tanque" } ] }
            """);

        Assert.Equal("classes.json: dk: weapon: campo obrigatório ausente", SingleError(result));
    }

    [Fact]
    public void Load_MissingId_IsRefusedWithPosition()
    {
        var result = Load(classes: """
            { "provisorio": true, "classes": [ { "name": "DK", "role": "Tanque", "weapon": "Espada" } ] }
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
              { "id": "saqueador", "name": "Saqueador", "minLevel": {{value}}, "maxLevel": 7, "behavior": "agressivo" } ] }
            """);

        Assert.Equal($"monsters.json: saqueador: minLevel: {message}", SingleError(result));
    }

    [Fact]
    public void Load_TextFieldWithNumber_IsRefused()
    {
        var result = Load(classes: """
            { "provisorio": true, "classes": [ { "id": "dk", "name": 7, "role": "Tanque", "weapon": "Espada" } ] }
            """);

        Assert.Equal("classes.json: dk: name: esperado texto, veio número", SingleError(result));
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"   \"")]
    public void Load_EmptyText_IsRefused(string value)
    {
        var result = Load(classes: $$"""
            { "provisorio": true, "classes": [ { "id": "dk", "name": "DK", "role": {{value}}, "weapon": "Espada" } ] }
            """);

        Assert.Equal("classes.json: dk: role: texto vazio", SingleError(result));
    }

    [Fact]
    public void Load_BehaviorOutsideAllowedValues_IsRefused()
    {
        var result = Load(monsters: """
            { "provisorio": true, "monsters": [
              { "id": "saqueador", "name": "Saqueador", "minLevel": 2, "maxLevel": 7, "behavior": "bravo" } ] }
            """);

        Assert.Equal(
            "monsters.json: saqueador: behavior: valor 'bravo' não é passivo, defensivo nem agressivo",
            SingleError(result));
    }

    [Fact]
    public void Load_UnknownElementField_IsRefused()
    {
        var result = Load(classes: """
            { "provisorio": true, "classes": [
              { "id": "dk", "name": "DK", "role": "Tanque", "weapon": "Espada", "forca": 10 } ] }
            """);

        Assert.Equal("classes.json: dk: forca: campo desconhecido", SingleError(result));
    }

    [Fact]
    public void Load_RepeatedFieldInElement_IsRefused()
    {
        var result = Load(classes: """
            { "provisorio": true, "classes": [
              { "id": "dk", "name": "DK", "name": "Outro", "role": "Tanque", "weapon": "Espada" } ] }
            """);

        Assert.Equal("classes.json: dk: name: campo repetido", SingleError(result));
    }

    [Fact]
    public void Load_RepeatedId_IsRefusedWithPositions()
    {
        var result = Load(classes: """
            { "provisorio": true, "classes": [
              { "id": "dk", "name": "DK", "role": "Tanque", "weapon": "Espada" },
              { "id": "dk", "name": "DK", "role": "Tanque", "weapon": "Espada" } ] }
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
            { "provisorio": true, "classes": [ { "id": "{{id}}", "name": "DK", "role": "Tanque", "weapon": "Espada" } ] }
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
              { "id": "saqueador", "name": "Saqueador", "minLevel": {{min}}, "maxLevel": {{max}}, "behavior": "agressivo" } ] }
            """);

        Assert.Equal($"monsters.json: saqueador: {message}", SingleError(result));
    }

    [Fact]
    public void Load_SameMinAndMaxLevel_IsAccepted()
    {
        var result = Load(monsters: """
            { "provisorio": true, "monsters": [
              { "id": "saqueador", "name": "Saqueador", "minLevel": 3, "maxLevel": 3, "behavior": "agressivo" } ] }
            """);

        Assert.True(result.Success);
    }

    [Fact]
    public void Load_ManyProblems_ReportsAllInOneLoad()
    {
        // Dois erros em elementos diferentes (javali e saqueador) e dois no
        // mesmo elemento (coelho), mais erros no outro arquivo.
        var result = Load(
            classes: """{ "classes": [ { "id": "dk", "name": "DK", "role": "Tanque" } ] }""",
            monsters: """
                { "provisorio": true, "monsters": [
                  { "id": "coelho-de-chifre", "name": 1, "minLevel": 1, "maxLevel": 2 },
                  { "id": "javali-do-campo", "name": "Javali", "minLevel": 2, "maxLevel": 4, "behavior": "manso" },
                  { "id": "saqueador", "name": "Saqueador", "minLevel": 2, "maxLevel": 7, "behavior": "agressivo", "cor": "x" } ] }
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
