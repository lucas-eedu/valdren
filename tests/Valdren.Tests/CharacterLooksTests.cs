using Valdren.Shared.Appearance;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>Conferência da aparência da criação e troca pelo padrão de id que sumiu de <c>data/</c>.</summary>
public class CharacterLooksTests
{
    private static GameData Data => TestGameData.Real;

    [Fact]
    public void IsValid_EveryCombinationOfTheRealOptions_IsAccepted()
    {
        var genders = Data.Appearance.Where(a => a.Option == AppearanceOption.Gender).Select(a => a.Id).ToArray();
        var skins = Data.Appearance.Where(a => a.Option == AppearanceOption.SkinTone).Select(a => a.Id).ToArray();
        var styles = Data.Appearance.Where(a => a.Option == AppearanceOption.Hairstyle).Select(a => a.Id).ToArray();
        var colors = Data.Appearance.Where(a => a.Option == AppearanceOption.HairColor).Select(a => a.Id).ToArray();

        foreach (var gender in genders)
        {
            foreach (var skin in skins)
            {
                foreach (var style in styles)
                {
                    foreach (var color in colors)
                    {
                        Assert.True(CharacterLooks.IsValid(new CharacterLook(gender, skin, style, color), Data));
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(null, "pele-clara", "penteado-liso", "cabelo-castanho")]
    [InlineData("masculino", null, "penteado-liso", "cabelo-castanho")]
    [InlineData("masculino", "pele-clara", null, "cabelo-castanho")]
    [InlineData("masculino", "pele-clara", "penteado-liso", null)]
    [InlineData("", "pele-clara", "penteado-liso", "cabelo-castanho")]
    [InlineData("neutro", "pele-clara", "penteado-liso", "cabelo-castanho")]
    [InlineData("Masculino", "pele-clara", "penteado-liso", "cabelo-castanho")]
    [InlineData(" masculino", "pele-clara", "penteado-liso", "cabelo-castanho")]
    [InlineData("pele-clara", "masculino", "penteado-liso", "cabelo-castanho")]
    [InlineData("masculino", "pele-clara", "cabelo-castanho", "penteado-liso")]
    [InlineData("male", "light", "plain", "chestnut")]
    public void IsValid_MissingUnknownWrongOptionOrOtherCase_IsRefused(
        string? gender, string? skin, string? style, string? color)
    {
        Assert.False(CharacterLooks.IsValid(new CharacterLook(gender!, skin!, style!, color!), Data));
    }

    [Fact]
    public void IsValid_NullLook_IsRefused()
    {
        Assert.False(CharacterLooks.IsValid(null, Data));
    }

    [Fact]
    public void IsValid_DataWithoutAppearance_RefusesEvenTheDefault()
    {
        Assert.False(CharacterLooks.IsValid(CharacterLookDefaults.Look, new GameData([], [])));
    }

    [Fact]
    public void Sanitize_ValidLook_ComesBackUnchanged()
    {
        var look = TestAppearance.Other;

        Assert.Same(look, CharacterLooks.Sanitize(look, Data, out var replaced));
        Assert.Empty(replaced);
    }

    [Fact]
    public void Sanitize_EachInvalidId_BecomesTheDefaultOfItsOption()
    {
        var saved = new CharacterLook("sumido", "pele-oliva", "cabelo-preto", null!);

        var look = CharacterLooks.Sanitize(saved, Data, out var replaced);

        Assert.Equal(new CharacterLook("masculino", "pele-oliva", "penteado-liso", "cabelo-castanho"), look);
        Assert.Equal(
            new LookReplacement[]
            {
                new(AppearanceOption.Gender, "sumido", "masculino"),
                new(AppearanceOption.Hairstyle, "cabelo-preto", "penteado-liso"),
                new(AppearanceOption.HairColor, null, "cabelo-castanho"),
            },
            replaced);
    }

    [Fact]
    public void Sanitize_NullLook_IsTheWholeDefault()
    {
        var look = CharacterLooks.Sanitize(null, Data, out var replaced);

        Assert.Equal(CharacterLookDefaults.Look, look);
        Assert.Equal(4, replaced.Count);
        Assert.All(replaced, r => Assert.Null(r.SavedId));
    }

    [Fact]
    public void IdOf_ReadsEachOption()
    {
        var look = TestAppearance.Other;

        Assert.Equal(
            ["feminino", "pele-escura", "penteado-cacheado", "cabelo-ruivo"],
            CharacterLooks.Options.Select(o => CharacterLooks.IdOf(look, o)));
    }

    [Fact]
    public void Defaults_ForEachOptionMatchTheLook()
    {
        Assert.Equal(
            [CharacterLookDefaults.Look.GenderId, CharacterLookDefaults.Look.SkinToneId, CharacterLookDefaults.Look.HairstyleId, CharacterLookDefaults.Look.HairColorId],
            CharacterLooks.Options.Select(CharacterLookDefaults.For));
    }

    [Fact]
    public void Paths_UseTheLpcValueOfEachId()
    {
        Assert.Equal("aparencia/corpo/female/brown", AppearancePaths.Body(TestAppearance.Other, Data));
        Assert.Equal("aparencia/cabeca/female/brown", AppearancePaths.Head(TestAppearance.Other, Data));
        Assert.Equal("aparencia/cabelo/curly_short/redhead", AppearancePaths.Hair(TestAppearance.Other, Data));
        Assert.Equal("aparencia/corpo/male/light", AppearancePaths.Body(CharacterLookDefaults.Look, Data));
        Assert.Equal("aparencia/cabelo/plain/chestnut", AppearancePaths.Hair(CharacterLookDefaults.Look, Data));
    }

    [Fact]
    public void Paths_UnknownIdOrWrongOption_IsNull()
    {
        Assert.Null(AppearancePaths.Body(TestAppearance.Other with { GenderId = "sumido" }, Data));
        Assert.Null(AppearancePaths.Head(TestAppearance.Other with { SkinToneId = "masculino" }, Data));
        Assert.Null(AppearancePaths.Hair(TestAppearance.Other with { HairColorId = "Cabelo-Ruivo" }, Data));
    }
}
