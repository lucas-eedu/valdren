using Valdren.Shared.ActionBar;
using Valdren.Shared.Interface;

namespace Valdren.Tests;

/// <summary>
/// Posições do minimapa redondo e do painel da missão atual
/// (<see cref="MinimapLayout"/>, #234), na base 960×540 e numa janela maior,
/// contra o resto do HUD de <c>docs/tecnico/2026-12-03-resolucao-e-tela-cheia.md</c>
/// e as peças reais do <see cref="ActionBarLayout"/>.
/// </summary>
public class MinimapLayoutTests
{
    // Elementos do HUD em 960×540 que o minimapa não pode cobrir.
    private static readonly LayoutRect Chat = new(8, 268, 380, 160);
    private static readonly LayoutRect LevelAndExperience = new(8, 488, 220, 44);

    // Folga do fundo 9-slice da barra de ação (ActionBarHud.BackgroundPadding, do cliente).
    private const int BarBackgroundPadding = 4;

    private static readonly MinimapLayout Base = MinimapLayout.For(960, 540);

    private static IEnumerable<LayoutRect> ActionBarParts(ActionBarLayout layout)
    {
        var bar = layout.Bar;
        var background = new LayoutRect(
            bar.X - BarBackgroundPadding,
            bar.Y - BarBackgroundPadding,
            bar.Width + (2 * BarBackgroundPadding),
            bar.Height + (2 * BarBackgroundPadding));
        return Enumerable.Range(0, ActionBar.SlotCount).Select(layout.SlotRect)
            .Concat([background, layout.Bar, layout.LeftBlock, layout.RightBlock, layout.Center, layout.HpBar, layout.MpBar,
                layout.BuffRow, layout.Notice1, layout.Notice2]);
    }

    [Fact]
    public void Base_HasTheProvisionalPositions()
    {
        Assert.Equal(new LayoutRect(802, 304, 140, 20), Base.ZoneBar);
        Assert.Equal(new LayoutRect(802, 328, 140, 140), Base.Circle);
        Assert.Equal(872, Base.CenterX);
        Assert.Equal(398, Base.CenterY);
        Assert.Equal(new LayoutRect(792, 472, 160, 60), Base.QuestPanel);
        Assert.Equal(532, Base.QuestPanel.Bottom);
        Assert.Equal(952, Base.QuestPanel.Right);
    }

    [Fact]
    public void Buttons_SitOnTheFrame_OnTheLeftSide()
    {
        Assert.Equal(new LayoutRect(792, 388, 20, 20), Base.ButtonZoomOut);
        Assert.Equal(new LayoutRect(801, 353, 20, 20), Base.ButtonZoomIn);
        Assert.Equal(new LayoutRect(801, 423, 20, 20), Base.ButtonCenter);

        // Zoom + em cima, centralizar embaixo, os dois simétricos em relação ao centro.
        Assert.True(Base.ButtonZoomIn.Y < Base.ButtonZoomOut.Y && Base.ButtonZoomOut.Y < Base.ButtonCenter.Y);
        Assert.Equal(Base.CenterY - (Base.ButtonZoomIn.Y + 10), Base.ButtonCenter.Y + 10 - Base.CenterY);
    }

    [Fact]
    public void Buttons_DoNotOverlapEachOther()
    {
        LayoutRect[] buttons = [Base.ButtonZoomIn, Base.ButtonZoomOut, Base.ButtonCenter];
        for (var i = 0; i < buttons.Length; i++)
        {
            for (var j = i + 1; j < buttons.Length; j++)
            {
                Assert.False(buttons[i].Intersects(buttons[j]), $"botões {i} e {j}");
            }
        }
    }

    [Fact]
    public void Map_CoversTheBarTheCircleAndTheButtons()
    {
        Assert.Equal(new LayoutRect(792, 304, 150, 164), Base.Map);
        foreach (var part in new[] { Base.ZoneBar, Base.Circle, Base.ButtonZoomIn, Base.ButtonZoomOut, Base.ButtonCenter })
        {
            Assert.True(part.X >= Base.Map.X && part.Y >= Base.Map.Y && part.Right <= Base.Map.Right && part.Bottom <= Base.Map.Bottom, part.ToString());
        }

        Assert.False(Base.Map.Intersects(Base.QuestPanel));
    }

    [Fact]
    public void Base_EverythingInsideTheScreen_AndOffTheRestOfTheHud()
    {
        var actionBar = ActionBarLayout.For(960, 540);
        foreach (var part in Base.Parts)
        {
            Assert.True(part.IsInside(960, 540), part.ToString());
            Assert.False(part.Intersects(Chat), $"{part} cobre o chat");
            Assert.False(part.Intersects(LevelAndExperience), $"{part} cobre o nível e a experiência");
            foreach (var bar in ActionBarParts(actionBar))
            {
                Assert.False(part.Intersects(bar), $"{part} cobre a barra de ação ({bar})");
            }
        }
    }

    [Fact]
    public void Larger_SameSizes_PinnedToTheBottomRight()
    {
        var large = MinimapLayout.For(1280, 720);
        var dx = 1280 - 960;
        var dy = 720 - 540;

        foreach (var (small, big) in Base.Parts.Zip(large.Parts))
        {
            Assert.Equal(small with { X = small.X + dx, Y = small.Y + dy }, big);
            Assert.True(big.IsInside(1280, 720), big.ToString());
        }

        Assert.Equal(1280 - 8, large.QuestPanel.Right);
        Assert.Equal(720 - 8, large.QuestPanel.Bottom);
    }

    [Fact]
    public void Larger_DoesNotCrossTheActionBar()
    {
        var large = MinimapLayout.For(1280, 720);
        var actionBar = ActionBarLayout.For(1280, 720);

        foreach (var part in large.Parts)
        {
            foreach (var bar in ActionBarParts(actionBar))
            {
                Assert.False(part.Intersects(bar), $"{part} cobre a barra de ação ({bar})");
            }
        }
    }
}
