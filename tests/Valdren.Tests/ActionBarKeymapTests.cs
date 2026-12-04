using Valdren.Shared.ActionBar;

namespace Valdren.Tests;

/// <summary>Mapa de teclas da barra de ação (<see cref="ActionBarKeymap"/>, #233).</summary>
public class ActionBarKeymapTests
{
    [Fact]
    public void Defaults_FollowTheLayout()
    {
        var keymap = new ActionBarKeymap();

        Assert.Equal(["1", "2", "3", "4", "5", "6"], keymap.Keys.Take(6));
        Assert.Equal(["F1", "F2", "F3", "F4", "F5", "F6"], keymap.Keys.Skip(6).Take(6));
        Assert.Equal(["7", "8", "9", "0", "Minus", "Equal"], keymap.Keys.Skip(12).Take(6));
        Assert.Equal(["F7", "F8", "F9", "F10", "F11", "F12"], keymap.Keys.Skip(18).Take(6));
        Assert.Equal(24, keymap.Keys.Count);
        Assert.Equal(24, keymap.Keys.Distinct().Count());
        Assert.All(keymap.Keys, k => Assert.Equal(ActionBarKeyCheck.Allowed, ActionBarKeymap.Check(k)));
    }

    [Theory]
    [InlineData("1", 0)]
    [InlineData("F1", 6)]
    [InlineData("Minus", 16)]
    [InlineData("F12", 23)]
    [InlineData("Q", -1)]
    [InlineData(null, -1)]
    public void SlotForKey_IsTheSlotOfTheKey(string? key, int slot)
    {
        Assert.Equal(slot, new ActionBarKeymap().SlotForKey(key));
    }

    [Theory]
    [InlineData("W")]
    [InlineData("A")]
    [InlineData("S")]
    [InlineData("D")]
    [InlineData("F")]
    [InlineData("I")]
    [InlineData("C")]
    [InlineData("L")]
    [InlineData("M")]
    [InlineData("K")]
    [InlineData("Tab")]
    [InlineData("Escape")]
    [InlineData("Enter")]
    [InlineData("KpEnter")]
    public void ReservedKeys_AreRefused_AndNothingChanges(string key)
    {
        var keymap = new ActionBarKeymap();

        Assert.Equal(ActionBarKeyCheck.Reserved, ActionBarKeymap.Check(key));
        Assert.Equal(ActionBarKeyCheck.Reserved, keymap.TryAssign(0, key, out var swapped));
        Assert.Equal(-1, swapped);
        Assert.Equal(ActionBarKeymap.DefaultKeys, keymap.Keys);
    }

    [Theory]
    [InlineData("Q", ActionBarKeyCheck.Allowed)]
    [InlineData("Z", ActionBarKeyCheck.Allowed)]
    [InlineData("0", ActionBarKeyCheck.Allowed)]
    [InlineData("F10", ActionBarKeyCheck.Allowed)]
    [InlineData("F13", ActionBarKeyCheck.NotAllowed)]
    [InlineData("F0", ActionBarKeyCheck.NotAllowed)]
    [InlineData("F01", ActionBarKeyCheck.NotAllowed)]
    [InlineData("Space", ActionBarKeyCheck.NotAllowed)]
    [InlineData("q", ActionBarKeyCheck.NotAllowed)]
    [InlineData("", ActionBarKeyCheck.NotAllowed)]
    [InlineData(null, ActionBarKeyCheck.NotAllowed)]
    public void Check_AllowsLettersDigitsMinusEqualAndF1ToF12(string? key, ActionBarKeyCheck expected)
    {
        Assert.Equal(expected, ActionBarKeymap.Check(key));
    }

    [Fact]
    public void TryAssign_FreeKey_ChangesOnlyThatSlot()
    {
        var keymap = new ActionBarKeymap();

        Assert.Equal(ActionBarKeyCheck.Allowed, keymap.TryAssign(3, "Q", out var swapped));

        Assert.Equal(-1, swapped);
        Assert.Equal("Q", keymap.KeyAt(3));
        Assert.Equal(3, keymap.SlotForKey("Q"));
        Assert.Equal(-1, keymap.SlotForKey("4"));
    }

    [Fact]
    public void TryAssign_KeyOfAnotherSlot_SwapsTheTwo()
    {
        var keymap = new ActionBarKeymap();

        Assert.Equal(ActionBarKeyCheck.Allowed, keymap.TryAssign(0, "F12", out var swapped));

        Assert.Equal(23, swapped);
        Assert.Equal("F12", keymap.KeyAt(0));
        Assert.Equal("1", keymap.KeyAt(23));
        Assert.Equal(24, keymap.Keys.Distinct().Count());
    }

    [Fact]
    public void TryAssign_SlotOutOfRange_ChangesNothing()
    {
        var keymap = new ActionBarKeymap();

        Assert.Equal(ActionBarKeyCheck.NotAllowed, keymap.TryAssign(24, "Q", out _));
        Assert.Equal(ActionBarKeymap.DefaultKeys, keymap.Keys);
    }

    [Fact]
    public void ResetToDefault_RestoresTheTable()
    {
        var keymap = new ActionBarKeymap();
        keymap.TryAssign(0, "Q", out _);
        keymap.TryAssign(1, "F12", out _);

        keymap.ResetToDefault();

        Assert.Equal(ActionBarKeymap.DefaultKeys, keymap.Keys);
    }

    [Fact]
    public void Serialize_RoundTrips()
    {
        var keymap = new ActionBarKeymap();
        keymap.TryAssign(0, "Q", out _);
        keymap.TryAssign(5, "F12", out _);

        var text = keymap.Serialize();
        var back = ActionBarKeymap.Parse(text);

        Assert.Equal(keymap.Keys, back.Keys);
        Assert.StartsWith("Q,2,3,4,5,F12,", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1,2,3")]
    [InlineData("1,2,3,4,5,6,F1,F2,F3,F4,F5,F6,7,8,9,0,Minus,Equal,F7,F8,F9,F10,F11,W")]
    [InlineData("1,1,3,4,5,6,F1,F2,F3,F4,F5,F6,7,8,9,0,Minus,Equal,F7,F8,F9,F10,F11,F12")]
    [InlineData("1,2,3,4,5,6,F1,F2,F3,F4,F5,F6,7,8,9,0,Minus,Equal,F7,F8,F9,F10,F11,Space")]
    [InlineData("1,2,3,4,5,6,F1,F2,F3,F4,F5,F6,7,8,9,0,Minus,Equal,F7,F8,F9,F10,F11,F12,Q")]
    public void Parse_InvalidText_FallsBackToTheDefaults(string? text)
    {
        Assert.Equal(ActionBarKeymap.DefaultKeys, ActionBarKeymap.Parse(text).Keys);
    }

    [Theory]
    [InlineData("Minus", "-")]
    [InlineData("Equal", "=")]
    [InlineData("F7", "F7")]
    [InlineData("1", "1")]
    [InlineData(null, "")]
    public void Label_IsTheShortText(string? key, string label)
    {
        Assert.Equal(label, ActionBarKeymap.Label(key));
    }
}
