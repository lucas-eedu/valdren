using System.Text.Json.Nodes;
using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Carga de <c>data/appearance.json</c> pelo <see cref="GameDataLoader"/>: os
/// demais arquivos são os reais, e cada teste troca a aparência. Cada recusa
/// sai no padrão <c>arquivo: id: campo: mensagem</c>.
/// </summary>
public class AppearanceDataLoaderTests
{
    /// <summary>Um elemento de cada opção, todos válidos.</summary>
    private static readonly string[] Minimal =
    [
        Element("masculino", "genero", "Masculino", "male"),
        Element("pele-clara", "pele", "Clara", "light"),
        Element("penteado-liso", "penteado", "Liso curto", "plain"),
        Element("cabelo-preto", "cor-do-cabelo", "Preto", "black"),
    ];

    private static string Element(string id, string option, string name, string lpc) =>
        $$"""{ "id": "{{id}}", "option": "{{option}}", "name": "{{name}}", "lpc": "{{lpc}}" }""";

    private static string AppearanceJson(params string[] elements) =>
        $$"""{ "provisorio": true, "appearance": [ {{string.Join(", ", elements)}} ] }""";

    private static GameDataLoadResult Load(string appearance)
    {
        var files = TestGameData.RealFiles();
        files["appearance.json"] = appearance;
        return GameDataLoader.Load(files);
    }

    /// <summary>Carga com os quatro elementos mínimos e os dados a mais.</summary>
    private static GameDataLoadResult LoadWith(params string[] extra) => Load(AppearanceJson([.. Minimal, .. extra]));

    /// <summary>
    /// Como <see cref="LoadWith"/>, mas tira o campo <c>appearance</c> dos NPCs do
    /// <c>npcs.json</c> real, cujos ids de look não existem no conjunto mínimo.
    /// </summary>
    private static GameDataLoadResult LoadWithoutNpcAppearance(params string[] extra)
    {
        var files = TestGameData.RealFiles();
        var npcs = JsonNode.Parse(files["npcs.json"])!;
        foreach (var npc in npcs["npcs"]!.AsArray())
            npc!.AsObject().Remove("appearance");
        files["npcs.json"] = npcs.ToJsonString();
        files["appearance.json"] = AppearanceJson([.. Minimal, .. extra]);
        return GameDataLoader.Load(files);
    }

    private static string SingleError(GameDataLoadResult result)
    {
        Assert.False(result.Success);
        Assert.Null(result.Data);
        return Assert.Single(result.Errors.Select(e => e.ToString()));
    }

    [Fact]
    public void Spec_IsTheLastFile()
    {
        Assert.Equal("appearance.json", GameDataLoader.AppearanceSpec.FileName);
        Assert.Same(GameDataLoader.AppearanceSpec, GameDataLoader.DefaultSpecs[^1]);
        Assert.Equal(["genero", "pele", "penteado", "cor-do-cabelo"], GameDataLoader.AppearanceOptionNames);
    }

    [Fact]
    public void Valid_BuildsTheOptionsInFileOrder()
    {
        var result = LoadWithoutNpcAppearance(Element("feminino", "genero", "Feminino", "female"));

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal(
            new AppearanceOptionData[]
            {
                new("masculino", AppearanceOption.Gender, "Masculino", "male"),
                new("pele-clara", AppearanceOption.SkinTone, "Clara", "light"),
                new("penteado-liso", AppearanceOption.Hairstyle, "Liso curto", "plain"),
                new("cabelo-preto", AppearanceOption.HairColor, "Preto", "black"),
                new("feminino", AppearanceOption.Gender, "Feminino", "female"),
            },
            result.Data.Appearance);
    }

    [Fact]
    public void GameData_LooksUpByIdWithExactComparisonAndOption()
    {
        var data = LoadWithoutNpcAppearance().Data!;

        Assert.True(data.TryGetAppearance("pele-clara", out var skin));
        Assert.Equal("light", skin.Lpc);
        Assert.False(data.TryGetAppearance("Pele-Clara", out _));
        Assert.False(data.TryGetAppearance(null, out _));

        Assert.True(data.IsAppearance("masculino", AppearanceOption.Gender));
        Assert.False(data.IsAppearance("masculino", AppearanceOption.SkinTone));
        Assert.False(data.IsAppearance("Masculino", AppearanceOption.Gender));
        Assert.False(data.IsAppearance("", AppearanceOption.Gender));
        Assert.False(data.IsAppearance(null, AppearanceOption.Gender));
    }

    [Fact]
    public void MissingFile_IsAnError()
    {
        var files = TestGameData.RealFiles();
        files.Remove("appearance.json");

        Assert.Equal("appearance.json: arquivo ausente", SingleError(GameDataLoader.Load(files)));
    }

    [Fact]
    public void OptionOutsideTheFourValues_IsRefused()
    {
        Assert.Equal(
            "appearance.json: olhos-azuis: option: valor 'olhos' não é genero, pele, penteado nem cor-do-cabelo",
            SingleError(LoadWith(Element("olhos-azuis", "olhos", "Azuis", "blue"))));
    }

    [Fact]
    public void EmptyName_IsRefused()
    {
        Assert.Equal(
            "appearance.json: feminino: name: texto vazio",
            SingleError(LoadWith(Element("feminino", "genero", " ", "female"))));
    }

    [Fact]
    public void MissingLpc_IsRefused()
    {
        Assert.Equal(
            "appearance.json: feminino: lpc: campo obrigatório ausente",
            SingleError(LoadWith("""{ "id": "feminino", "option": "genero", "name": "Feminino" }""")));
    }

    [Theory]
    [InlineData("Female")]
    [InlineData("long-straight")]
    [InlineData("long__straight")]
    [InlineData("_female")]
    [InlineData("female_")]
    [InlineData("../female")]
    [InlineData("corpo/female")]
    [InlineData("female.png")]
    [InlineData("fêmea")]
    public void LpcOutsideTheFormat_IsRefused(string lpc)
    {
        Assert.Equal(
            $"appearance.json: feminino: lpc: valor '{lpc}' fora do formato (minúsculas sem acento, algarismos e _ simples entre as partes)",
            SingleError(LoadWith(Element("feminino", "genero", "Feminino", lpc))));
    }

    [Fact]
    public void LpcRepeatedInTheSameOption_IsRefused()
    {
        Assert.Equal(
            "appearance.json: homem: lpc: valor 'male' repetido na opção genero (já usado em 'masculino')",
            SingleError(LoadWith(Element("homem", "genero", "Homem", "male"))));
    }

    [Fact]
    public void SameLpcInAnotherOption_IsAccepted()
    {
        var result = LoadWithoutNpcAppearance(Element("cabelo-claro", "cor-do-cabelo", "Claro", "light"));

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
    }

    [Fact]
    public void OptionWithoutElements_IsRefused()
    {
        Assert.Equal(
            "appearance.json: option: nenhum elemento com a opção cor-do-cabelo",
            SingleError(Load(AppearanceJson(Minimal[0], Minimal[1], Minimal[2]))));
    }

    [Fact]
    public void IdOutsideTheConvention_IsRefused()
    {
        Assert.Equal(
            "appearance.json: [4]: id: id 'Feminino' fora da convenção (minúsculas sem acento, algarismos e hífen simples entre as partes)",
            SingleError(LoadWith(Element("Feminino", "genero", "Feminino", "female"))));
    }

    [Fact]
    public void RepeatedId_IsRefused()
    {
        Assert.Equal(
            "appearance.json: [4]: id: id 'masculino' repetido (já usado em [0])",
            SingleError(LoadWith(Element("masculino", "genero", "Feminino", "female"))));
    }

    [Fact]
    public void UnknownField_IsRefused()
    {
        Assert.Equal(
            "appearance.json: feminino: cor: campo desconhecido",
            SingleError(LoadWith("""{ "id": "feminino", "option": "genero", "name": "Feminino", "lpc": "female", "cor": "#ffffff" }""")));
    }
}
