using System.Buffers.Binary;
using Valdren.Shared.Skills;

namespace Valdren.Tests;

/// <summary>
/// As chaves de <see cref="SkillIcons"/> contra as skills de
/// <c>data/skills.json</c> e os PNG de
/// <c>client/assets/provisorio/icones/skills/</c> (gerados por
/// <c>tools/gerar-icones-de-skills-provisorios.cs</c>).
/// </summary>
public class SkillIconsTests
{
    [Fact]
    public void KeyFor_IsTheSkillsFolderAndTheId()
    {
        Assert.Equal("skills/talho-firme", SkillIcons.KeyFor("talho-firme"));
        Assert.True(TestGameData.Real.TryGetSkill("seta-de-brasa", out var skill));
        Assert.Equal("skills/seta-de-brasa", SkillIcons.KeyFor(skill));
    }

    /// <summary>Skills de classe: as que vão para a barra e precisam de ícone (as de monstro, não).</summary>
    private static Valdren.Shared.Data.SkillData[] PlayerSkills =>
        TestGameData.Real.Skills.Where(s => !s.IsMonsterSkill).ToArray();

    [Fact]
    public void EveryRealPlayerSkill_HasA32x32Png()
    {
        Assert.Equal(12, PlayerSkills.Length);
        var problems = new List<string>();
        foreach (var skill in PlayerSkills)
        {
            var path = Path.Combine(RepoPaths.IconsDir, SkillIcons.KeyFor(skill) + ".png");
            if (!File.Exists(path))
            {
                problems.Add($"{skill.Id}.png: arquivo ausente");
                continue;
            }

            var (width, height) = PngSize(path);
            if (width != 32 || height != 32)
            {
                problems.Add($"{skill.Id}.png: tem {width}×{height}, esperado 32×32");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void SkillsFolder_HasNoIconOfAnUnknownSkill()
    {
        var folder = Path.Combine(RepoPaths.IconsDir, SkillIcons.Folder);
        var ids = Directory.GetFiles(folder, "*.png").Select(Path.GetFileNameWithoutExtension).Order().ToArray();

        Assert.Equal(PlayerSkills.Select(s => s.Id).Order(), ids);
    }

    /// <summary>Largura e altura do PNG, do cabeçalho IHDR (bytes 16 a 23, big-endian), como em <see cref="ItemIconsTests"/>.</summary>
    private static (int Width, int Height) PngSize(string path)
    {
        var header = new byte[24];
        using (var stream = File.OpenRead(path))
        {
            stream.ReadExactly(header);
        }

        Assert.True(
            header.AsSpan(12, 4).SequenceEqual("IHDR"u8),
            $"{path}: cabeçalho IHDR ausente");
        return (
            BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)),
            BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)));
    }
}
