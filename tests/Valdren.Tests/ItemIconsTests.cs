using System.Buffers.Binary;
using Valdren.Shared.Items;

namespace Valdren.Tests;

/// <summary>
/// As chaves de <see cref="ItemIcons"/> contra os itens de
/// <c>data/items.json</c> e os PNG de <c>client/assets/provisorio/icones/</c>
/// (gerados por <c>tools/gerar-icones-provisorios.cs</c>).
/// </summary>
public class ItemIconsTests
{
    [Fact]
    public void AllKeys_AreTheEightSlotsQuestConsumableAndCurrency()
    {
        Assert.Equal(
            ["mao_principal", "mao_secundaria", "elmo", "torso", "perna", "luva", "bota", "capa", "missao", "consumivel", "moeda"],
            ItemIcons.AllKeys);
        Assert.Equal(11, ItemIcons.AllKeys.Count);
    }

    [Fact]
    public void KeyFor_Gold_IsMoeda()
    {
        Assert.True(TestGameData.Real.TryGetItem("ouro", out var gold));

        Assert.Equal(ItemIcons.CurrencyKey, ItemIcons.KeyFor(gold));
        Assert.Equal("moeda", ItemIcons.CurrencyKey);
        Assert.True(File.Exists(Path.Combine(RepoPaths.IconsDir, "moeda.png")));
    }

    [Fact]
    public void KeyFor_Consumable_IsConsumivel()
    {
        Assert.True(TestGameData.Real.TryGetItem("tonico-de-cicatriz", out var tonic));

        Assert.Equal(ItemIcons.ConsumableKey, ItemIcons.KeyFor(tonic));
        Assert.True(File.Exists(Path.Combine(RepoPaths.IconsDir, "consumivel.png")));
    }

    [Fact]
    public void EveryRealItem_HasAKeyInAllKeys()
    {
        Assert.NotEmpty(TestGameData.Real.Items);
        Assert.All(TestGameData.Real.Items, item => Assert.Contains(ItemIcons.KeyFor(item), ItemIcons.AllKeys));
    }

    [Fact]
    public void KeyFor_UsesTheSlotOrQuest()
    {
        Assert.True(TestGameData.Real.TryGetItem("escudo-de-tabuas", out var shield));
        Assert.True(TestGameData.Real.TryGetItem("pedra-com-marca", out var stone));

        Assert.Equal("mao_secundaria", ItemIcons.KeyFor(shield));
        Assert.Equal("missao", ItemIcons.KeyFor(stone));
    }

    [Fact]
    public void EveryKey_HasA32x32Png()
    {
        var problems = new List<string>();
        foreach (var key in ItemIcons.AllKeys)
        {
            var path = Path.Combine(RepoPaths.IconsDir, key + ".png");
            if (!File.Exists(path))
            {
                problems.Add($"{key}.png: arquivo ausente");
                continue;
            }

            var (width, height) = PngSize(path);
            if (width != 32 || height != 32)
            {
                problems.Add($"{key}.png: tem {width}×{height}, esperado 32×32");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    /// <summary>Largura e altura do PNG, do cabeçalho IHDR (bytes 16 a 23, big-endian), como em <see cref="LpcPiecesTests"/>.</summary>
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
