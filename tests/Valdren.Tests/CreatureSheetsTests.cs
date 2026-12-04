using System.Buffers.Binary;
using System.Text;
using Valdren.Shared.Appearance;

namespace Valdren.Tests;

/// <summary>
/// O catálogo <see cref="CreatureSheets"/> contra os arquivos de
/// <c>client/assets/provisorio/criaturas/</c>: toda faixa cabe na imagem
/// (dimensões lidas do cabeçalho IHDR do PNG), toda criatura tem parado,
/// andar e ataque nas 4 direções, os pés ficam dentro do quadro e todo
/// arquivo usado consta em <c>CREDITS.csv</c> com licença aceita.
/// </summary>
public class CreatureSheetsTests
{
    /// <summary>
    /// Licença aceita por pasta. OGA-BY 3.0 em todas; o javali só existe em
    /// CC-BY-SA 3.0 (e GPL 3.0), e o uso em CC-BY-SA 3.0 foi aceito pelo
    /// Lucas em 2026-12-04, na #271.
    /// </summary>
    private static string AcceptedLicense(string path) =>
        path.StartsWith("javali/", StringComparison.Ordinal) ? "CC-BY-SA 3.0" : "OGA-BY 3.0";

    private static readonly SpriteFacing[] Facings = Enum.GetValues<SpriteFacing>();

    [Fact]
    public void Catalog_HasTheFourCreaturesAndTheSixWolfColors()
    {
        Assert.Equal(
            ["coelho", "javali", "lobo-1", "lobo-2", "lobo-3", "lobo-4", "lobo-5", "lobo-6", "golem"],
            CreatureSheets.All.Select(s => s.Id));
        Assert.True(CreatureSheets.TryGet("golem", out var golem));
        Assert.Same(CreatureSheets.All[^1], golem);
        Assert.False(CreatureSheets.TryGet(null, out _));
        Assert.False(CreatureSheets.TryGet("Golem", out _));
        Assert.False(CreatureSheets.TryGet("lobo-7", out _));
    }

    [Fact]
    public void EveryStrip_FitsInTheImage()
    {
        var problems = new List<string>();
        foreach (var sheet in CreatureSheets.All)
        {
            foreach (var ((animation, facing), strip) in sheet.Strips)
            {
                var path = Path.Combine(RepoPaths.CreaturesDir, strip.Path.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(path))
                {
                    problems.Add($"{sheet.Id} {animation} {facing}: {strip.Path} ausente");
                    continue;
                }

                var (width, height) = PngSize(path);
                if (strip.Frames < 1 || strip.FrameWidth < 1 || strip.FrameHeight < 1 || strip.X < 0 || strip.Y < 0)
                {
                    problems.Add($"{sheet.Id} {animation} {facing}: faixa vazia ou negativa");
                }
                else if (strip.X + (strip.Frames * strip.FrameWidth) > width || strip.Y + strip.FrameHeight > height)
                {
                    problems.Add(
                        $"{sheet.Id} {animation} {facing}: faixa em ({strip.X}, {strip.Y}) com {strip.Frames}×" +
                        $"{strip.FrameWidth}×{strip.FrameHeight} passa de {width}×{height} ({strip.Path})");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void EveryCreature_HasIdleWalkAndAttackInTheFourFacings()
    {
        foreach (var sheet in CreatureSheets.All)
        {
            foreach (var animation in new[] { CreatureAnimation.Idle, CreatureAnimation.Walk, CreatureAnimation.Attack })
            {
                foreach (var facing in Facings)
                {
                    Assert.True(sheet.StripFor(animation, facing) is not null, $"{sheet.Id}: {animation} {facing}");
                }
            }
        }
    }

    [Fact]
    public void Die_IsInTheFourFacingsOrMissing_AndOnlyTheRabbitHasNone()
    {
        foreach (var sheet in CreatureSheets.All)
        {
            var count = Facings.Count(f => sheet.StripFor(CreatureAnimation.Die, f) is not null);
            Assert.True(count is 0 or 4, $"{sheet.Id}: morte em {count} direções");
            Assert.Equal(sheet.Id != CreatureSheets.Rabbit, sheet.Has(CreatureAnimation.Die));
        }
    }

    [Fact]
    public void EveryFoot_IsInsideTheFrame()
    {
        Assert.All(CreatureSheets.All, sheet => Assert.All(sheet.Strips, entry =>
        {
            var strip = entry.Value;
            Assert.InRange(strip.FootX, 0, strip.FrameWidth - 1);
            Assert.InRange(strip.FootY, 0, strip.FrameHeight - 1);
        }));
    }

    [Fact]
    public void TopAboveFeet_IsPositiveAndInsideTheTallestFrame()
    {
        Assert.All(CreatureSheets.All, sheet =>
        {
            Assert.True(sheet.TopAboveFeet > 0, sheet.Id);
            Assert.True(sheet.TopAboveFeet <= sheet.Strips.Values.Max(s => s.FootY), sheet.Id);
        });
    }

    [Fact]
    public void EveryUsedFile_IsCreditedWithTheAcceptedLicense()
    {
        var credits = ReadCredits();
        var problems = new List<string>();
        foreach (var path in CreatureSheets.All.SelectMany(s => s.Paths).Distinct(StringComparer.Ordinal))
        {
            if (!credits.TryGetValue(path, out var licenses))
            {
                problems.Add($"{path}: sem linha em CREDITS.csv");
            }
            else if (!licenses.Contains(AcceptedLicense(path)))
            {
                problems.Add($"{path}: sem {AcceptedLicense(path)} em CREDITS.csv");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    /// <summary>Largura e altura do PNG, do cabeçalho IHDR (bytes 16 a 23, big-endian).</summary>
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

    /// <summary>
    /// As linhas do <c>CREDITS.csv</c> das criaturas: arquivo e licenças. As
    /// colunas são <c>filename,notes,authors,licenses,urls</c>, todas entre aspas.
    /// </summary>
    private static Dictionary<string, string[]> ReadCredits()
    {
        var result = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var lines = File.ReadAllLines(Path.Combine(RepoPaths.CreaturesDir, "CREDITS.csv"), Encoding.UTF8);
        foreach (var line in lines.Skip(1))
        {
            var fields = SplitCsv(line);
            if (fields.Count >= 4)
            {
                result[fields[0]] = fields[3].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            }
        }

        return result;
    }

    /// <summary>Divide uma linha de CSV com campos entre aspas (vírgula dentro das aspas faz parte do campo).</summary>
    private static List<string> SplitCsv(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var quoted = false;
        foreach (var c in line)
        {
            if (c == '"')
            {
                quoted = !quoted;
            }
            else if (c == ',' && !quoted)
            {
                fields.Add(current.ToString().Trim());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        fields.Add(current.ToString().Trim());
        return fields;
    }
}
