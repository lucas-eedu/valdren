using Valdren.Shared.Appearance;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// Toda combinação de <c>data/appearance.json</c> tem a arte LPC no
/// repositório: as pastas de <see cref="AppearancePaths"/> existem em
/// <c>client/assets/provisorio/lpc/</c> com as 8 animações.
/// </summary>
public class AppearanceArtTests
{
    private static GameData Data => TestGameData.Real;

    private static string[] IdsOf(AppearanceOption option) =>
        Data.Appearance.Where(a => a.Option == option).Select(a => a.Id).ToArray();

    private static void AssertFolderHasEveryAnimation(string? folder)
    {
        Assert.NotNull(folder);
        var dir = Path.Combine(RepoPaths.LpcDir, folder.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(Directory.Exists(dir), $"pasta {folder} não existe");
        foreach (var animation in AppearancePaths.Animations)
        {
            Assert.True(File.Exists(Path.Combine(dir, animation + ".png")), $"{folder}/{animation}.png não existe");
        }
    }

    [Fact]
    public void EveryGenderAndSkin_HasBodyAndHeadWithTheEightAnimations()
    {
        foreach (var gender in IdsOf(AppearanceOption.Gender))
        {
            foreach (var skin in IdsOf(AppearanceOption.SkinTone))
            {
                var look = CharacterLookDefaults.Look with { GenderId = gender, SkinToneId = skin };
                AssertFolderHasEveryAnimation(AppearancePaths.Body(look, Data));
                AssertFolderHasEveryAnimation(AppearancePaths.Head(look, Data));
            }
        }
    }

    [Fact]
    public void EveryHairstyleAndColor_HasTheHairWithTheEightAnimations()
    {
        foreach (var style in IdsOf(AppearanceOption.Hairstyle))
        {
            foreach (var color in IdsOf(AppearanceOption.HairColor))
            {
                var look = CharacterLookDefaults.Look with { HairstyleId = style, HairColorId = color };
                AssertFolderHasEveryAnimation(AppearancePaths.Hair(look, Data));
            }
        }
    }

    [Fact]
    public void Animations_AreTheEightOfTheLpcLayers()
    {
        Assert.Equal(
            ["combat_idle", "hurt", "idle", "shoot", "slash", "spellcast", "thrust", "walk"],
            AppearancePaths.Animations);
    }
}
