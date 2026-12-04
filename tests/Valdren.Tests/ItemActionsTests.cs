using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

public class ItemActionsTests
{
    private static ClientItemState State()
    {
        var state = new ClientItemState();
        state.Apply(new InventoryState(30,
        [
            new InventorySlotState(0, "espada-de-desbravador", 1),
            new InventorySlotState(1, "pedra-com-marca", 3),
            new InventorySlotState(2, "item-que-nao-existe", 1),
            new InventorySlotState(3, "arco-de-freixo", 1),
        ]));
        state.SetEquipment(["", "escudo-de-tabuas", "", "gibao-de-tharn", "", "", "", ""]);
        return state;
    }

    [Fact]
    public void InventoryDoubleClick_OnEquipment_EquipsInTheItemSlot()
    {
        Assert.Equal(new EquipItem(0, EquipmentSlot.MainHand), ItemActions.InventoryDoubleClick(State(), 0, TestGameData.Real));
        Assert.Equal(new EquipItem(3, EquipmentSlot.MainHand), ItemActions.InventoryDoubleClick(State(), 3, TestGameData.Real));
    }

    [Theory]
    [InlineData(1)] // item de missão
    [InlineData(2)] // id desconhecido
    [InlineData(4)] // vazio
    [InlineData(99)] // fora do intervalo
    public void InventoryDoubleClick_SendsNothing(int slot)
    {
        Assert.Null(ItemActions.InventoryDoubleClick(State(), slot, TestGameData.Real));
    }

    [Fact]
    public void InventoryDoubleClick_OnConsumable_UsesTheItem()
    {
        var state = new ClientItemState();
        state.Apply(new InventoryState(30, [new InventorySlotState(5, "tonico-de-cicatriz", 3)]));

        Assert.Equal(new UseItem("tonico-de-cicatriz"), ItemActions.InventoryDoubleClick(state, 5, TestGameData.Real));
    }

    [Fact]
    public void InventoryDoubleClick_OnGold_SendsNothing()
    {
        var state = new ClientItemState();
        state.Apply(new InventoryState(30, [new InventorySlotState(2, "ouro", 500)]));

        Assert.Null(ItemActions.InventoryDoubleClick(state, 2, TestGameData.Real));
    }

    [Fact]
    public void InventoryDoubleClick_WithoutData_SendsNothing()
    {
        Assert.Null(ItemActions.InventoryDoubleClick(State(), 0, null));
    }

    [Fact]
    public void EquipmentDoubleClick_Occupied_Unequips()
    {
        Assert.Equal(new UnequipItem(EquipmentSlot.OffHand), ItemActions.EquipmentDoubleClick(State(), EquipmentSlot.OffHand));
    }

    [Fact]
    public void EquipmentDoubleClick_Empty_SendsNothing()
    {
        Assert.Null(ItemActions.EquipmentDoubleClick(State(), EquipmentSlot.MainHand));
    }

    [Fact]
    public void Drop_InventoryToOtherInventorySlot_Moves()
    {
        Assert.Equal(
            new MoveInventoryItem(0, 7),
            ItemActions.Drop(ItemSlotRef.InInventory(0), ItemSlotRef.InInventory(7)));
    }

    [Fact]
    public void Drop_InventoryOnItself_SendsNothing()
    {
        Assert.Null(ItemActions.Drop(ItemSlotRef.InInventory(4), ItemSlotRef.InInventory(4)));
    }

    [Fact]
    public void Drop_InventoryOnEquipment_Equips_EvenInTheWrongSlot()
    {
        Assert.Equal(
            new EquipItem(0, EquipmentSlot.MainHand),
            ItemActions.Drop(ItemSlotRef.InInventory(0), ItemSlotRef.InEquipment(EquipmentSlot.MainHand)));
        Assert.Equal(
            new EquipItem(0, EquipmentSlot.Cloak),
            ItemActions.Drop(ItemSlotRef.InInventory(0), ItemSlotRef.InEquipment(EquipmentSlot.Cloak)));
    }

    [Fact]
    public void Drop_EquipmentOnInventorySlotOrBackground_Unequips()
    {
        Assert.Equal(
            new UnequipItem(EquipmentSlot.Chest),
            ItemActions.Drop(ItemSlotRef.InEquipment(EquipmentSlot.Chest), ItemSlotRef.InInventory(12)));
        Assert.Equal(
            new UnequipItem(EquipmentSlot.Chest),
            ItemActions.Drop(ItemSlotRef.InEquipment(EquipmentSlot.Chest), ItemSlotRef.InventoryBackground));
    }

    [Fact]
    public void Drop_EquipmentOnEquipment_SendsNothing()
    {
        Assert.Null(ItemActions.Drop(
            ItemSlotRef.InEquipment(EquipmentSlot.OffHand), ItemSlotRef.InEquipment(EquipmentSlot.MainHand)));
        Assert.Null(ItemActions.Drop(
            ItemSlotRef.InEquipment(EquipmentSlot.OffHand), ItemSlotRef.InEquipment(EquipmentSlot.OffHand)));
    }

    [Fact]
    public void Drop_InventoryOnBackground_SendsNothing()
    {
        Assert.Null(ItemActions.Drop(ItemSlotRef.InInventory(0), ItemSlotRef.InventoryBackground));
    }
}
