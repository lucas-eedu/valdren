using Valdren.Shared.Interface;

namespace Valdren.Tests;

/// <summary>O atalho Alt+Enter que alterna tela cheia e janela (#220).</summary>
public class DisplayModeShortcutTests
{
    [Fact]
    public void IsToggle_AltEnterPressed_IsTrue()
    {
        Assert.True(DisplayModeShortcut.IsToggle(pressed: true, echo: false, altPressed: true, isEnterKey: true));
    }

    [Theory]
    [InlineData(true, false, false, true)]  // Enter sem Alt
    [InlineData(true, false, true, false)]  // Alt sem Enter
    [InlineData(true, true, true, true)]    // eco de tecla segurada
    [InlineData(false, false, true, true)]  // soltar a tecla
    [InlineData(false, false, false, false)]
    public void IsToggle_OtherCombinations_AreFalse(bool pressed, bool echo, bool altPressed, bool isEnterKey)
    {
        Assert.False(DisplayModeShortcut.IsToggle(pressed, echo, altPressed, isEnterKey));
    }

    [Fact]
    public void NextIsFullscreen_IsTheOpposite()
    {
        Assert.False(DisplayModeShortcut.NextIsFullscreen(true));
        Assert.True(DisplayModeShortcut.NextIsFullscreen(false));
    }
}
