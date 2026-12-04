using System.Buffers.Binary;
using System.Text;
using Valdren.Shared.Appearance;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// O catálogo <see cref="LpcPieces"/> contra os arquivos de
/// <c>client/assets/provisorio/lpc/</c>: toda folha existe e tem as dimensões
/// declaradas (lidas do cabeçalho IHDR do PNG), toda peça de roupa tem as 6
/// animações, os itens de <c>data/items.json</c> usam peças do catálogo do
/// tipo do espaço e toda folha consta em <c>CREDITS.csv</c> com licença aceita.
/// </summary>
public class LpcPiecesTests
{
    /// <summary>
    /// Licenças aceitas pela regra de <c>docs/arte/licencas.md</c> (<c>OGA-BY 3.0+</c>
    /// é a OGA-BY 3.0 ou posterior, como o <c>CREDITS.csv</c> escreve em algumas peças).
    /// </summary>
    private static readonly string[] AcceptedLicenses = ["CC0", "OGA-BY 3.0", "OGA-BY 3.0+", "OGA-BY 4.0", "CC-BY 4.0"];

    /// <summary>
    /// Exceções explícitas à lista <see cref="AcceptedLicenses"/>, por peça. A
    /// cabeça de zumbi só existe em CC-BY-SA 3.0 (e GPL 3.0); o uso em
    /// CC-BY-SA 3.0 foi aceito pelo Lucas em 2026-12-04, na #271.
    /// </summary>
    private static readonly Dictionary<string, string> LicenseExceptions = new(StringComparer.Ordinal)
    {
        ["head/heads/zombie/adult"] = "CC-BY-SA 3.0",
    };

    private static IEnumerable<LpcSheet> AllSheets => LpcPieces.All.SelectMany(p => p.AllSheets);

    [Fact]
    public void EverySheet_ExistsWithTheDeclaredSize()
    {
        var problems = new List<string>();
        foreach (var sheet in AllSheets)
        {
            var path = Path.Combine(RepoPaths.LpcDir, sheet.Path.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path))
            {
                problems.Add($"{sheet.Path}: arquivo ausente");
                continue;
            }

            var (width, height) = PngSize(path);
            if (width != sheet.Width || height != sheet.Height)
            {
                problems.Add(
                    $"{sheet.Path}: tem {width}×{height}, o catálogo declara {sheet.Width}×{sheet.Height} " +
                    $"(quadro {sheet.FrameSize}, {sheet.Frames} quadros, {sheet.Rows} linhas)");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Sheets_UseTheLpcFrameSizesAndRows()
    {
        Assert.All(AllSheets, s =>
        {
            Assert.Contains(s.FrameSize, new[] { 64, 128, 192 });
            Assert.Contains(s.Rows, new[] { 1, 4 });
            Assert.True(s.Frames >= 1, s.Path);
        });
    }

    [Fact]
    public void ClothingPieces_HaveTheSixAnimationsInEveryLayer()
    {
        var clothing = LpcPieces.All.Where(p => p.IsClothing).ToArray();
        Assert.NotEmpty(clothing);
        Assert.All(clothing, piece => Assert.All(piece.Layers, layer =>
            Assert.True(
                CharacterAnimations.All.All(layer.Sheets.ContainsKey),
                $"{piece.Id}: falta {string.Join(", ", CharacterAnimations.All.Where(a => !layer.Sheets.ContainsKey(a)))}")));
    }

    [Fact]
    public void BasePieces_AreBodyHeadAndHair()
    {
        Assert.Equal(
            [LpcPieceKind.Body, LpcPieceKind.Head, LpcPieceKind.Hair],
            LpcPieces.Base.Select(p => p.Kind));
        Assert.Equal(
            [LpcPieces.DefaultBody, LpcPieces.DefaultHead, LpcPieces.DefaultHair],
            LpcPieces.Base.Select(p => p.Id));
    }

    [Fact]
    public void EverySlot_HasAPieceInTheCatalog()
    {
        foreach (var slot in Enum.GetValues<EquipmentSlot>())
        {
            Assert.Contains(LpcPieces.All, p => p.Kind == LpcPieces.KindFor(slot));
        }
    }

    [Fact]
    public void PieceIds_AreUniqueAndFoundByTryGet()
    {
        Assert.Equal(LpcPieces.All.Count, LpcPieces.All.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.All(LpcPieces.All, p =>
        {
            Assert.True(LpcPieces.TryGet(p.Id, out var found));
            Assert.Same(p, found);
        });
        Assert.False(LpcPieces.TryGet(null, out _));
        Assert.False(LpcPieces.TryGet("Aparencia/corpo/male/light", out _));
    }

    [Fact]
    public void BasePieces_AreTheDefaultLook()
    {
        Assert.Equal("aparencia/corpo/male/light", LpcPieces.DefaultBody);
        Assert.Equal("aparencia/cabeca/male/light", LpcPieces.DefaultHead);
        Assert.Equal("aparencia/cabelo/plain/chestnut", LpcPieces.DefaultHair);

        var data = TestGameData.Real;
        var look = CharacterLookDefaults.Look;
        Assert.Equal(LpcPieces.DefaultBody, AppearancePaths.Body(look, data));
        Assert.Equal(LpcPieces.DefaultHead, AppearancePaths.Head(look, data));
        Assert.Equal(LpcPieces.DefaultHair, AppearancePaths.Hair(look, data));
    }

    [Fact]
    public void OldBasePieces_LeftTheCatalog()
    {
        Assert.False(LpcPieces.TryGet("body/bodies/male", out _));
        Assert.False(LpcPieces.TryGet("head/heads/human/male", out _));
        Assert.False(LpcPieces.TryGet("hair/plain/adult", out _));
    }

    [Fact]
    public void EveryLookCombination_HasPiecesOfTheRightKind()
    {
        var data = TestGameData.Real;
        string[] Ids(AppearanceOption option) =>
            [.. data.Appearance.Where(a => a.Option == option).Select(a => a.Id)];

        var count = 0;
        foreach (var gender in Ids(AppearanceOption.Gender))
        {
            foreach (var skin in Ids(AppearanceOption.SkinTone))
            {
                foreach (var style in Ids(AppearanceOption.Hairstyle))
                {
                    foreach (var color in Ids(AppearanceOption.HairColor))
                    {
                        var look = new CharacterLook(gender, skin, style, color);
                        AssertPiece(AppearancePaths.Body(look, data), LpcPieceKind.Body);
                        AssertPiece(AppearancePaths.Head(look, data), LpcPieceKind.Head);
                        AssertPiece(AppearancePaths.Hair(look, data), LpcPieceKind.Hair);
                        count++;
                    }
                }
            }
        }

        Assert.Equal(2 * 4 * 6 * 6, count);
        // 8 da aparência mais o esqueleto e o zumbi dos monstros (#271).
        Assert.Equal(10, LpcPieces.All.Count(p => p.Kind == LpcPieceKind.Body));
        Assert.Equal(10, LpcPieces.All.Count(p => p.Kind == LpcPieceKind.Head));
        Assert.Equal(36, LpcPieces.All.Count(p => p.Kind == LpcPieceKind.Hair));

        static void AssertPiece(string? folder, LpcPieceKind kind)
        {
            Assert.NotNull(folder);
            Assert.True(LpcPieces.TryGet(folder, out var piece), folder);
            Assert.Equal(kind, piece.Kind);
        }
    }

    [Fact]
    public void FemaleVariants_ExistWithTheSameKindAndLayers()
    {
        Assert.Equal(10, LpcPieces.FemaleVariantIds.Count);
        foreach (var (male, female) in LpcPieces.FemaleVariantIds)
        {
            Assert.True(LpcPieces.TryGet(male, out var malePiece), male);
            Assert.True(LpcPieces.TryGet(female, out var femalePiece), female);
            Assert.Equal(malePiece.Kind, femalePiece.Kind);
            Assert.Equal(malePiece.Layers.Select(l => l.Slot), femalePiece.Layers.Select(l => l.Slot));
            Assert.Equal(malePiece.HidesHair, femalePiece.HidesHair);
            Assert.All(femalePiece.Layers, layer => Assert.True(CharacterAnimations.All.All(layer.Sheets.ContainsKey), female));
            Assert.Same(femalePiece, LpcPieces.VariantFor(malePiece, "female"));
            Assert.Same(malePiece, LpcPieces.VariantFor(malePiece, "male"));
            Assert.Same(malePiece, LpcPieces.VariantFor(malePiece, null));
        }
    }

    [Theory]
    [InlineData("hat/helmet/kettle/adult")]
    [InlineData("cape/solid")]
    [InlineData("shield/crusader")]
    [InlineData("weapon/sword/arming")]
    [InlineData("body/bodies/skeleton")]
    [InlineData("body/bodies/zombie")]
    [InlineData("head/heads/skeleton/adult")]
    [InlineData("head/heads/zombie/adult")]
    [InlineData("hat/cloth/bandana/adult")]
    [InlineData("hat/cloth/hood/adult")]
    [InlineData("torso/clothes/longsleeve/longsleeve/male")]
    [InlineData("weapon/sword/dagger")]
    [InlineData("weapon/blunt/mace")]
    [InlineData("weapon/ranged/crossbow")]
    public void PiecesWithoutVariant_AreTheSameInTheFemaleBody(string id)
    {
        Assert.True(LpcPieces.TryGet(id, out var piece));
        Assert.Same(piece, LpcPieces.VariantFor(piece, "female"));
    }

    [Fact]
    public void HidesHair_OnlyInTheThreeHelmets()
    {
        Assert.Equal(
            ["hat/helmet/greathelm/female", "hat/helmet/greathelm/male", "hat/helmet/kettle/adult"],
            LpcPieces.All.Where(p => p.HidesHair).Select(p => p.Id).Order(StringComparer.Ordinal));
        Assert.All(LpcPieces.All.Where(p => p.HidesHair), p => Assert.Equal(LpcPieceKind.Helmet, p.Kind));
    }

    [Fact]
    public void OnlyWeapons_HaveAWeaponKind()
    {
        Assert.All(LpcPieces.All, p => Assert.Equal(p.Kind == LpcPieceKind.Weapon, p.Weapon is not null));
    }

    [Fact]
    public void Layers_UseTheSlotsOfTheirKind()
    {
        Assert.All(LpcPieces.All, piece => Assert.All(piece.Layers, layer =>
            Assert.Contains(layer.Slot, SlotsOf(piece.Kind))));
    }

    [Fact]
    public void RealEquipment_HasAVisualPieceOfTheSlotKind()
    {
        var equipment = TestGameData.Real.Items.Where(i => i.Equipment is not null).ToArray();
        Assert.Equal(87, equipment.Length);
        Assert.All(equipment, item =>
        {
            var visual = Assert.IsType<ItemVisual>(item.Equipment!.Visual);
            Assert.True(LpcPieces.TryGet(visual.Piece, out var piece), $"{item.Id}: {visual.Piece}");
            Assert.Equal(LpcPieces.KindFor(item.Equipment.Slot), piece.Kind);
        });
        Assert.All(TestGameData.Real.Items.Where(i => i.Equipment is null), i => Assert.Contains(i.Type, new[] { ItemType.Quest, ItemType.Consumable, ItemType.Currency }));
    }

    /// <summary>
    /// O <c>CREDITS.csv</c> copia as linhas do projeto original, que não
    /// seguem o mesmo layout dos arquivos (por exemplo
    /// <c>weapon/sword/arming/universal/bg/walk.png</c> para o arquivo
    /// <c>weapon/sword/arming/universal/walk/bg.png</c>). Uma folha consta
    /// quando há uma linha na mesma pasta (os 4 primeiros níveis do caminho)
    /// com o nome da animação, e com pelo menos uma licença aceita.
    /// </summary>
    [Fact]
    public void EverySheet_IsCreditedWithAnAcceptedLicense()
    {
        var credits = ReadCredits();
        var problems = new List<string>();
        foreach (var piece in LpcPieces.All)
        {
            foreach (var layer in piece.Layers)
            {
                foreach (var (animation, sheet) in layer.Sheets)
                {
                    var folder = string.Join('/', sheet.Path.Split('/').Take(4));
                    var name = CharacterAnimations.SheetName(animation);
                    var lines = credits
                        .Where(c => c.File.StartsWith(folder, StringComparison.Ordinal)
                            && c.File.Contains(name, StringComparison.Ordinal))
                        .ToArray();
                    if (lines.Length == 0)
                    {
                        problems.Add($"{sheet.Path}: sem linha em CREDITS.csv");
                    }
                    else if (!lines.All(c => c.Licenses.Any(l =>
                        AcceptedLicenses.Contains(l)
                        || (LicenseExceptions.TryGetValue(piece.Id, out var exception) && l == exception))))
                    {
                        problems.Add($"{sheet.Path}: sem licença aceita em CREDITS.csv");
                    }
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    private static LayerSlot[] SlotsOf(LpcPieceKind kind) => kind switch
    {
        LpcPieceKind.Body => [LayerSlot.Body],
        LpcPieceKind.Head => [LayerSlot.Head],
        LpcPieceKind.Hair => [LayerSlot.Hair],
        LpcPieceKind.Legs => [LayerSlot.Legs],
        LpcPieceKind.Feet => [LayerSlot.Feet],
        LpcPieceKind.Torso => [LayerSlot.Torso],
        LpcPieceKind.Gloves => [LayerSlot.Gloves],
        LpcPieceKind.Helmet => [LayerSlot.Helmet],
        LpcPieceKind.Cape => [LayerSlot.CapeBack, LayerSlot.CapeFront],
        LpcPieceKind.Shield => [LayerSlot.ShieldBack, LayerSlot.ShieldFront],
        LpcPieceKind.Weapon => [LayerSlot.WeaponBack, LayerSlot.WeaponFront],
        _ => [],
    };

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

    private sealed record CreditLine(string File, string[] Licenses);

    private static List<CreditLine> ReadCredits()
    {
        var lines = File.ReadAllLines(Path.Combine(RepoPaths.LpcDir, "CREDITS.csv"), Encoding.UTF8);
        var result = new List<CreditLine>();
        foreach (var line in lines.Skip(1))
        {
            var fields = SplitCsv(line);
            if (fields.Count >= 4)
            {
                result.Add(new CreditLine(
                    fields[0],
                    fields[3].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)));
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
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    quoted = !quoted;
                }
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
