using Valdren.Shared.Data;
using Valdren.Shared.Items;

namespace Valdren.Tests;

/// <summary>A dica dos itens reais de <c>data/items.json</c>, comparada inteira.</summary>
public class ItemTooltipTests
{
    private static GameData Data => TestGameData.Real;

    private static string Tooltip(string itemId, string classId, int level, int quantity = 1)
    {
        Assert.True(Data.TryGetItem(itemId, out var item), itemId);
        return ItemTooltip.Build(item, quantity, classId, level, Data);
    }

    [Fact]
    public void OneHandedWeapon_ShowsSlotLevelClassAndBonus()
    {
        Assert.Equal(
            "Espada de Desbravador\nEquipamento — Mão principal\nNível exigido: 1\nClasses: DK\nAtaque físico +3",
            Tooltip("espada-de-desbravador", "dk", 1));
    }

    [Fact]
    public void TwoHandedWeapon_SaysTwoHands()
    {
        Assert.Equal(
            "Arco de Freixo\nEquipamento — Mão principal, duas mãos\nNível exigido: 1\nClasses: Arqueiro\nAtaque físico +3",
            Tooltip("arco-de-freixo", "arqueiro", 1));
    }

    [Fact]
    public void TwoBonuses_OnePerLineInTheOrderOfItemBonuses()
    {
        Assert.Equal(
            "Gibão de Tharn\nEquipamento — Torso\nNível exigido: 1\nClasses: DK, Arqueiro, Mago, Healer\nVida máxima +10\nDefesa física +2",
            Tooltip("gibao-de-tharn", "mago", 3));
        Assert.Equal(
            "Cetro do Templo\nEquipamento — Mão principal\nNível exigido: 1\nClasses: Healer\nMana máxima +5\nAtaque mágico +2",
            Tooltip("cetro-do-templo", "healer", 1));
    }

    [Fact]
    public void QuestItem_NotStackable_HasNoQuantityAndNoWarning()
    {
        Assert.Equal("Carta do Comprador\nItem de missão", Tooltip("carta-do-comprador", "dk", 1));
    }

    [Fact]
    public void QuestItem_Stackable_ShowsQuantity()
    {
        Assert.Equal(
            "Pedra com Marca do Reino\nItem de missão\nQuantidade: 5 / 20",
            Tooltip("pedra-com-marca", "mago", 1, quantity: 5));
    }

    [Fact]
    public void Consumable_ShowsWhatItRestoresAndTheCooldown()
    {
        Assert.Equal(
            "Tônico de cicatriz\nConsumível\nRestaura 60 de vida\nRecarga: 10 s\nQuantidade: 3 / 50",
            Tooltip("tonico-de-cicatriz", "dk", 1, quantity: 3));
        Assert.Equal(
            "Infusão de vigília\nConsumível\nRestaura 40 de mana\nRecarga: 10 s\nQuantidade: 1 / 50",
            Tooltip("infusao-de-vigilia", "mago", 1));
    }

    [Fact]
    public void Gold_IsMoeda_WithTheQuantity()
    {
        Assert.Equal(
            "Ouro\nMoeda\nQuantidade: 1234 / 1000000000",
            Tooltip("ouro", "dk", 1, quantity: 1234));
    }

    [Fact]
    public void Consumable_RestoringBoth_HasBothLines_AndTheCooldownRoundsUp()
    {
        var item = new ItemData("x", "Poção X", ItemType.Consumable, true, 10, null, new ConsumableData(5, 7, 1500));

        Assert.Equal(
            "Poção X\nConsumível\nRestaura 5 de vida\nRestaura 7 de mana\nRecarga: 2 s\nQuantidade: 2 / 10",
            ItemTooltip.Build(item, 2, "dk", 1, Data));
    }

    [Fact]
    public void WrongClass_AddsTheClassWarning()
    {
        Assert.Equal(
            "Espada de Desbravador\nEquipamento — Mão principal\nNível exigido: 1\nClasses: DK\nAtaque físico +3\n" +
            "Sua classe não pode usar este item.",
            Tooltip("espada-de-desbravador", "mago", 1));
    }

    [Fact]
    public void LevelTooLow_AddsTheLevelWarning()
    {
        Assert.Equal(
            "Capa de Viagem\nEquipamento — Capa\nNível exigido: 5\nClasses: DK, Arqueiro, Mago, Healer\nDefesa mágica +1\n" +
            "Requer o nível 5.",
            Tooltip("capa-de-viagem", "dk", 4));
    }

    [Fact]
    public void LevelReached_HasNoWarning()
    {
        Assert.DoesNotContain("Requer", Tooltip("capa-de-viagem", "dk", 5), StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyClass_HasNoWarning()
    {
        Assert.Equal(
            "Espada de Desbravador\nEquipamento — Mão principal\nNível exigido: 1\nClasses: DK\nAtaque físico +3",
            Tooltip("espada-de-desbravador", string.Empty, 1));
    }

    [Fact]
    public void Classes_UseTheDisplayNamesInJsonOrder()
    {
        Assert.Contains("\nClasses: DK, Healer\n", Tooltip("escudo-de-tabuas", "dk", 1), StringComparison.Ordinal);
    }
}
