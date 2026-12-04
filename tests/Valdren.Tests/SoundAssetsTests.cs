using Valdren.Shared.Audio;

namespace Valdren.Tests;

/// <summary>
/// Os arquivos de <c>data/sons.json</c> (#273) contra o repositório: todo
/// arquivo citado existe em <c>client/assets/audio/</c>, com o <c>.import</c>
/// ao lado e linha no <c>CREDITS.csv</c>; toda zona de <c>data/zones/</c> está
/// em <c>zonas</c>.
/// </summary>
public class SoundAssetsTests
{
    private static SoundData Data
    {
        get
        {
            var result = SoundDataParser.Parse(File.ReadAllText(Path.Combine(TestGameData.DataDir, "sons.json")));
            Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
            return result.Data!;
        }
    }

    private static IEnumerable<string> AllFiles(SoundData data) =>
        data.Effects.Values.SelectMany(files => files).Concat(data.Music.Values).Concat(data.Ambients.Values).Distinct();

    [Fact]
    public void Folder_IsTheAudioFolderOfTheClient()
    {
        Assert.Equal("res://assets/audio/", Data.Folder);
    }

    [Fact]
    public void EveryFile_ExistsWithImportAndCredit()
    {
        var credits = File.ReadAllLines(Path.Combine(RepoPaths.AudioDir, "CREDITS.csv"))
            .Skip(1)
            .Where(line => line.Length > 0)
            .Select(line => line.Split(',')[0].Trim('"'))
            .ToHashSet(StringComparer.Ordinal);

        var problems = new List<string>();
        foreach (var file in AllFiles(Data))
        {
            var path = Path.Combine(RepoPaths.AudioDir, file.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path))
            {
                problems.Add($"falta o arquivo {file}");
            }

            if (!File.Exists(path + ".import"))
            {
                problems.Add($"falta o .import de {file}");
            }

            if (!credits.Contains(file))
            {
                problems.Add($"falta a linha de {file} no CREDITS.csv");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void EveryZone_HasMusicAndAmbient()
    {
        var zonesDir = Path.Combine(RepoPaths.Root, "data", "zones");
        var zoneIds = Directory.GetFiles(zonesDir, "*.tmj").Select(Path.GetFileNameWithoutExtension).ToList();
        var data = Data;

        Assert.NotEmpty(zoneIds);
        foreach (var zoneId in zoneIds)
        {
            Assert.True(data.Zones.TryGetValue(zoneId!, out var zone), $"A zona '{zoneId}' não está em 'zonas'.");
            Assert.NotNull(zone!.Ambient);
        }
    }
}
