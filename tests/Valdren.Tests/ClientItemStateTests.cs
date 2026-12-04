using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

public class ClientItemStateTests
{
    [Fact]
    public void CountOf_SumsEveryStackOfTheItem()
    {
        var state = new ClientItemState();
        state.Apply(new InventoryState(30,
        [
            new InventorySlotState(0, "tonico-de-cicatriz", 50),
            new InventorySlotState(4, "infusao-de-vigilia", 2),
            new InventorySlotState(9, "tonico-de-cicatriz", 7),
        ]));

        Assert.Equal(57, state.CountOf("tonico-de-cicatriz"));
        Assert.Equal(2, state.CountOf("infusao-de-vigilia"));
        Assert.Equal(0, state.CountOf("pedra-com-marca"));
        Assert.Equal(0, state.CountOf(null));
        Assert.Equal(0, state.CountOf(string.Empty));

        state.Apply(new InventorySlotChanged(9, string.Empty, 0));
        Assert.Equal(50, state.CountOf("tonico-de-cicatriz"));
    }

    [Fact]
    public void Initial_IsThirtyEmptySlotsAndNothingEquipped()
    {
        var state = new ClientItemState();

        Assert.Equal(30, state.SlotCount);
        Assert.All(Enumerable.Range(0, 30), i => Assert.True(state.SlotAt(i).IsEmpty));
        Assert.All(Enum.GetValues<EquipmentSlot>(), s => Assert.Null(state.EquippedAt(s)));
        Assert.False(state.IsOffHandBlocked(TestGameData.Real));
    }

    [Fact]
    public void InventoryState_ReplacesEverything()
    {
        var state = new ClientItemState();
        state.Apply(new InventorySlotChanged(5, "carta-do-comprador", 1));

        state.Apply(new InventoryState(30, [new InventorySlotState(2, "pedra-com-marca", 7)]));

        Assert.Equal(new InventorySlot("pedra-com-marca", 7), state.SlotAt(2));
        Assert.True(state.SlotAt(5).IsEmpty);
    }

    [Fact]
    public void InventoryState_UsesTheSlotCount()
    {
        var state = new ClientItemState();

        state.Apply(new InventoryState(12, [new InventorySlotState(11, "carta-do-comprador", 1), new InventorySlotState(20, "carta-do-comprador", 1)]));

        Assert.Equal(12, state.SlotCount);
        Assert.False(state.SlotAt(11).IsEmpty);
        Assert.True(state.SlotAt(20).IsEmpty);
    }

    [Fact]
    public void SlotChanged_FillsAndEmpties()
    {
        var state = new ClientItemState();

        state.Apply(new InventorySlotChanged(3, "pedra-com-marca", 4));
        Assert.Equal(new InventorySlot("pedra-com-marca", 4), state.SlotAt(3));

        state.Apply(new InventorySlotChanged(3, "", 0));
        Assert.True(state.SlotAt(3).IsEmpty);

        state.Apply(new InventorySlotChanged(4, "pedra-com-marca", 2));
        state.Apply(new InventorySlotChanged(4, "pedra-com-marca", 0));
        Assert.True(state.SlotAt(4).IsEmpty);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(30)]
    [InlineData(1000)]
    public void SlotChanged_OutOfRange_IsIgnored(int slot)
    {
        var state = new ClientItemState();

        state.Apply(new InventorySlotChanged(slot, "carta-do-comprador", 1));

        Assert.Equal(30, state.SlotCount);
        Assert.All(Enumerable.Range(0, 30), i => Assert.True(state.SlotAt(i).IsEmpty));
        Assert.True(state.SlotAt(slot).IsEmpty);
    }

    [Fact]
    public void SetEquipment_FewerThanEight_LeavesTheRestEmpty()
    {
        var state = new ClientItemState();
        state.SetEquipment(["a", "b", "c", "d", "e", "f", "g", "h"]);

        state.SetEquipment(["espada-de-desbravador", "", "elmo-x"]);

        Assert.Equal("espada-de-desbravador", state.EquippedAt(EquipmentSlot.MainHand));
        Assert.Null(state.EquippedAt(EquipmentSlot.OffHand));
        Assert.Equal("elmo-x", state.EquippedAt(EquipmentSlot.Helmet));
        Assert.All(
            new[] { EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Gloves, EquipmentSlot.Boots, EquipmentSlot.Cloak },
            s => Assert.Null(state.EquippedAt(s)));
    }

    [Fact]
    public void OffHand_IsBlockedByATwoHandedMainHand()
    {
        var state = new ClientItemState();

        state.SetEquipment(["arco-de-freixo"]);
        Assert.True(state.IsOffHandBlocked(TestGameData.Real));
        Assert.False(state.IsOffHandBlocked(null));

        state.SetEquipment(["espada-de-desbravador", "escudo-de-tabuas"]);
        Assert.False(state.IsOffHandBlocked(TestGameData.Real));
    }

    [Fact]
    public void Clear_GoesBackToTheInitialState()
    {
        var state = new ClientItemState();
        state.Apply(new InventoryState(12, [new InventorySlotState(0, "carta-do-comprador", 1)]));
        state.SetEquipment(["arco-de-freixo"]);

        state.Clear();

        Assert.Equal(30, state.SlotCount);
        Assert.True(state.SlotAt(0).IsEmpty);
        Assert.Null(state.EquippedAt(EquipmentSlot.MainHand));
    }
}
