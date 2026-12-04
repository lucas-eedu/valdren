using Valdren.Shared.ActionBar;
using Valdren.Shared.Data;
using Valdren.Shared.Items;

namespace Valdren.Tests;

/// <summary>Textos da barra de ação e das recusas de item (<see cref="ActionBarTexts"/>, #233).</summary>
public class ActionBarTextsTests
{
    private static ItemData Item(string id) =>
        TestGameData.Real.TryGetItem(id, out var item) ? item : throw new ArgumentException(id, nameof(id));

    [Fact]
    public void ItemUseRejected_HasATextForEveryReason()
    {
        foreach (var reason in Enum.GetValues<ItemUseRejectReason>())
        {
            Assert.False(string.IsNullOrWhiteSpace(ActionBarTexts.ItemUseRejected(reason, null)), reason.ToString());
            Assert.False(string.IsNullOrWhiteSpace(ActionBarTexts.ItemUseRejected(reason, Item("tonico-de-cicatriz"))));
        }
    }

    [Fact]
    public void ItemUseRejected_Texts()
    {
        Assert.Equal("Este item não pode ser usado.", ActionBarTexts.ItemUseRejected(ItemUseRejectReason.NotUsable, null));
        Assert.Equal("Este item não pode ser usado.", ActionBarTexts.ItemUseRejected(ItemUseRejectReason.Unknown, null));
        Assert.Equal("Você não tem este item.", ActionBarTexts.ItemUseRejected(ItemUseRejectReason.NotInInventory, null));
        Assert.Equal("Item em recarga.", ActionBarTexts.ItemUseRejected(ItemUseRejectReason.OnCooldown, null));
        Assert.Equal(
            "Sua vida já está cheia.",
            ActionBarTexts.ItemUseRejected(ItemUseRejectReason.AlreadyFull, Item("tonico-de-cicatriz")));
        Assert.Equal(
            "Sua mana já está cheia.",
            ActionBarTexts.ItemUseRejected(ItemUseRejectReason.AlreadyFull, Item("infusao-de-vigilia")));
        Assert.Equal("Vida e mana já estão cheias.", ActionBarTexts.ItemUseRejected(ItemUseRejectReason.AlreadyFull, null));
    }

    [Theory]
    [InlineData(0, "0s")]
    [InlineData(1, "1s")]
    [InlineData(12000, "12s")]
    [InlineData(59001, "1m")]
    [InlineData(59000, "59s")]
    [InlineData(60001, "2m")]
    [InlineData(120000, "2m")]
    public void BuffTime_SecondsThenMinutes(long remaining, string text)
    {
        Assert.Equal(text, ActionBarTexts.BuffTime(remaining));
    }

    [Fact]
    public void OtherTexts_AreTheProvisionalOnes()
    {
        Assert.Equal("Livro de skills", ActionBarTexts.SkillBookTitle);
        Assert.Equal("Teclas", ActionBarTexts.KeysButton);
        Assert.Equal("Restaurar padrão", ActionBarTexts.RestoreDefaults);
        Assert.Equal("Aperte a nova tecla. Esc cancela.", ActionBarTexts.PressNewKey);
        Assert.Equal("Esta tecla já tem outra função.", ActionBarTexts.ReservedKey);
        Assert.Equal("Aprenda com o mestre da classe.", ActionBarTexts.LearnFromMaster);
        Assert.Equal("Uso automático: ligado", ActionBarTexts.AutoUse(true));
        Assert.Equal("Uso automático: desligado", ActionBarTexts.AutoUse(false));
        Assert.Equal("+3", ActionBarTexts.MoreBuffs(3));
        Assert.Equal("40 / 120", ActionBarTexts.Resource(40, 120));
        Assert.Equal("Espaço 1: -", ActionBarTexts.SlotKeyLine(0, ActionBarKeymap.Label("Minus")));
    }
}
