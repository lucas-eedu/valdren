using Valdren.Shared.ActionBar;
using Valdren.Shared.Interface;

namespace Valdren.Tests;

/// <summary>
/// Posições do HUD da barra de ação (<see cref="ActionBarLayout"/>, #233), na
/// base 960×540 e numa janela maior, contra o resto do HUD de
/// <c>docs/tecnico/2026-12-03-resolucao-e-tela-cheia.md</c>.
/// </summary>
public class ActionBarLayoutTests
{
    // Elementos do HUD em 960×540 que a barra não pode cobrir.
    private static readonly LayoutRect Chat = new(8, 268, 380, 160);
    private static readonly LayoutRect LevelAndExperience = new(8, 488, 220, 44);

    private static readonly ActionBarLayout Base = ActionBarLayout.For(960, 540);

    // Minimapa redondo e missão atual (#234), pelas posições reais.
    private static readonly MinimapLayout Minimap = MinimapLayout.For(960, 540);

    private static IEnumerable<LayoutRect> BarParts(ActionBarLayout layout) =>
        Enumerable.Range(0, ActionBar.SlotCount).Select(layout.SlotRect)
            .Concat([layout.Bar, layout.LeftBlock, layout.RightBlock, layout.Center, layout.HpBar, layout.MpBar, layout.BuffRow,
                layout.Notice1, layout.Notice2]);

    [Fact]
    public void Base_HasTheProvisionalPositions()
    {
        Assert.Equal(new LayoutRect(248, 466, 464, 66), Base.Bar);
        Assert.Equal(new LayoutRect(248, 466, 202, 66), Base.LeftBlock);
        Assert.Equal(new LayoutRect(510, 466, 202, 66), Base.RightBlock);
        Assert.Equal(new LayoutRect(458, 477, 44, 44), Base.Center);
        Assert.Equal(new LayoutRect(248, 448, 202, 14), Base.HpBar);
        Assert.Equal(new LayoutRect(510, 448, 202, 14), Base.MpBar);
        Assert.Equal(new LayoutRect(510, 414, 202, 30), Base.BuffRow);
        Assert.Equal(new LayoutRect(400, 384, 312, 22), Base.Notice1);
        Assert.Equal(new LayoutRect(400, 360, 312, 22), Base.Notice2);
        Assert.Equal(410, Base.DialogBottom);
        Assert.Equal(532, Base.Bar.Bottom);
        Assert.Equal(396, ActionBarLayout.DialogLeft);
        Assert.Equal(388, ActionBarLayout.DialogWidth);
        Assert.Equal(new LayoutRect(396, 210, 388, 200), Base.DialogRect(200));
    }

    [Theory]
    [InlineData(100)]
    [InlineData(200)]
    [InlineData(322)]
    public void Dialog_StaysOffTheChatAndTheMinimap(int height)
    {
        // Chat com a caixa de digitação aberta (32 a mais para cima, ChatWindow.InputSlack).
        var chatWithInput = new LayoutRect(8, 236, 380, 192);
        // Quadro do alvo, no centro de cima.
        var targetFrame = new LayoutRect(370, 8, 220, 72);
        var dialog = Base.DialogRect(height);

        Assert.True(dialog.IsInside(960, 540), dialog.ToString());
        Assert.False(dialog.Intersects(chatWithInput), $"{dialog} cobre o chat");
        foreach (var piece in new[] { Minimap.ZoneBar, Minimap.Circle, Minimap.ButtonZoomIn, Minimap.ButtonZoomOut, Minimap.ButtonCenter })
        {
            Assert.False(dialog.Intersects(piece), $"{dialog} cobre o minimapa");
        }

        Assert.False(dialog.Intersects(Minimap.QuestPanel), $"{dialog} cobre a missão atual");
        foreach (var part in new[] { Base.BuffRow, Base.Bar, Base.HpBar, Base.MpBar })
        {
            Assert.False(dialog.Intersects(part), $"{dialog} cobre {part}");
        }

        Assert.False(dialog.Intersects(targetFrame), $"{dialog} cobre o quadro do alvo");
    }

    [Theory]
    [InlineData(0, 248, 466)]
    [InlineData(5, 418, 466)]
    [InlineData(6, 248, 500)]
    [InlineData(11, 418, 500)]
    [InlineData(12, 510, 466)]
    [InlineData(17, 680, 466)]
    [InlineData(18, 510, 500)]
    [InlineData(23, 680, 500)]
    public void SlotRect_FollowsTheRowsOfEachBlock(int slot, int x, int y)
    {
        Assert.Equal(new LayoutRect(x, y, 32, 32), Base.SlotRect(slot));
    }

    [Fact]
    public void SlotRect_OutOfRange_IsEmpty()
    {
        Assert.Equal(default, Base.SlotRect(-1));
        Assert.Equal(default, Base.SlotRect(24));
    }

    [Fact]
    public void Slots_DoNotOverlapEachOtherNorTheCenter()
    {
        var slots = Enumerable.Range(0, ActionBar.SlotCount).Select(Base.SlotRect).ToArray();
        for (var i = 0; i < slots.Length; i++)
        {
            Assert.False(slots[i].Intersects(Base.Center), $"espaço {i} cobre o centro");
            for (var j = i + 1; j < slots.Length; j++)
            {
                Assert.False(slots[i].Intersects(slots[j]), $"espaços {i} e {j}");
            }
        }
    }

    [Fact]
    public void Base_EverythingInsideTheScreen_AndOffTheRestOfTheHud()
    {
        foreach (var part in BarParts(Base))
        {
            Assert.True(part.IsInside(960, 540), part.ToString());
            Assert.False(part.Intersects(Chat), $"{part} cobre o chat");
            Assert.False(part.Intersects(LevelAndExperience), $"{part} cobre o nível e a experiência");
            foreach (var piece in new[] { Minimap.ZoneBar, Minimap.Circle, Minimap.ButtonZoomIn, Minimap.ButtonZoomOut, Minimap.ButtonCenter })
            {
                Assert.False(part.Intersects(piece), $"{part} cobre o minimapa");
            }

            Assert.False(part.Intersects(Minimap.QuestPanel), $"{part} cobre a missão atual");
        }

        // A base do diálogo fica acima da fileira de buffs.
        Assert.True(Base.DialogBottom <= Base.BuffRow.Y);
    }

    [Fact]
    public void Buffs_UpToNineFitInTheRow()
    {
        Assert.True(Base.BuffIconRect(ActionBarLayout.MaxVisibleBuffs - 1).Right <= Base.BuffRow.Right);
    }

    [Fact]
    public void Larger_SameSizes_PinnedToTheBottomCenter()
    {
        var large = ActionBarLayout.For(1280, 720);
        var dx = (1280 - 960) / 2;
        var dy = 720 - 540;

        foreach (var (small, big) in BarParts(Base).Zip(BarParts(large)))
        {
            Assert.Equal(small with { X = small.X + dx, Y = small.Y + dy }, big);
            Assert.True(big.IsInside(1280, 720), big.ToString());
        }

        Assert.Equal(720 - 8, large.Bar.Bottom);
        Assert.Equal(640, large.Bar.X + (large.Bar.Width / 2));
        Assert.Equal(Base.DialogBottom + dy, large.DialogBottom);

        // O diálogo fica preso à esquerda, como o chat: mesmo x, base deslocada.
        var largeDialog = large.DialogRect(200);
        Assert.Equal(396, largeDialog.X);
        Assert.Equal(784, largeDialog.Right);
        Assert.Equal(Base.DialogBottom + dy, largeDialog.Bottom);
    }

    [Fact]
    public void LayoutRect_IntersectsIgnoresTouchingEdges()
    {
        var a = new LayoutRect(0, 0, 10, 10);

        Assert.False(a.Intersects(new LayoutRect(10, 0, 5, 5)));
        Assert.True(a.Intersects(new LayoutRect(9, 9, 5, 5)));
        Assert.Equal(10, a.Right);
        Assert.Equal(10, a.Bottom);
    }
}
