using Valdren.Shared.Items;

namespace Valdren.Tests;

/// <summary>
/// Regras do <see cref="Inventory"/> (sem rede nem banco), com os itens reais
/// de <c>data/items.json</c>: <c>pedra-com-marca</c> empilha até 20,
/// <c>carta-do-comprador</c> e os equipamentos não empilham.
/// </summary>
public class InventoryTests
{
    private const string Stone = "pedra-com-marca";
    private const string Letter = "carta-do-comprador";
    private const string Sword = "espada-de-desbravador";
    private const string Shield = "escudo-de-tabuas";

    private static Inventory New(params InventoryEntry[] entries)
    {
        Assert.True(Inventory.TryFromEntries(entries, TestGameData.Real, out var inventory, out var problem), problem);
        return inventory;
    }

    /// <summary>Inventário com todos os espaços ocupados por espadas, menos os dados.</summary>
    private static Inventory FullOfSwordsExcept(params InventoryEntry[] others)
    {
        var used = others.Select(o => o.Slot).ToHashSet();
        var swords = Enumerable.Range(0, Inventory.SlotCount)
            .Where(s => !used.Contains(s))
            .Select(s => new InventoryEntry(s, Sword, 1));
        return New([.. others, .. swords]);
    }

    [Fact]
    public void SlotCount_IsThirty()
    {
        Assert.Equal(30, Inventory.SlotCount);
    }

    [Fact]
    public void New_IsEmpty()
    {
        var inventory = new Inventory(TestGameData.Real);

        Assert.Empty(inventory.ToEntries());
        Assert.True(inventory[0].IsEmpty);
        Assert.True(inventory[29].IsEmpty);
    }

    // Dar

    [Fact]
    public void Add_Stackable_FillsExistingStackThenOverflowsToNextEmptySlot()
    {
        var inventory = New(new InventoryEntry(0, Sword, 1), new InventoryEntry(2, Stone, 15));

        var change = inventory.TryAdd(Stone, 10);

        Assert.True(change.Success);
        Assert.Equal(InventoryRejectReason.None, change.Reason);
        Assert.Equal([1, 2], change.ChangedSlots);
        Assert.Equal(
            [new InventoryEntry(0, Sword, 1), new InventoryEntry(1, Stone, 5), new InventoryEntry(2, Stone, 20)],
            inventory.ToEntries());
    }

    [Fact]
    public void Add_Stackable_FillsStacksInSlotOrderAndUsesSeveralEmptySlots()
    {
        var inventory = New(new InventoryEntry(4, Stone, 18), new InventoryEntry(7, Stone, 19));

        // 2 completam o espaço 4, 1 completa o 7 e os 42 restantes ocupam 0, 1 e 2.
        var change = inventory.TryAdd(Stone, 45);

        Assert.True(change.Success);
        Assert.Equal([0, 1, 2, 4, 7], change.ChangedSlots);
        Assert.Equal(
            [
                new InventoryEntry(0, Stone, 20),
                new InventoryEntry(1, Stone, 20),
                new InventoryEntry(2, Stone, 2),
                new InventoryEntry(4, Stone, 20),
                new InventoryEntry(7, Stone, 20),
            ],
            inventory.ToEntries());
        Assert.Equal(82, inventory.CountOf(Stone));
    }

    [Fact]
    public void Add_NotStackable_UsesOneSlotPerUnit()
    {
        var inventory = New(new InventoryEntry(0, Letter, 1));

        var change = inventory.TryAdd(Letter, 3);

        Assert.True(change.Success);
        Assert.Equal([1, 2, 3], change.ChangedSlots);
        Assert.Equal(4, inventory.CountOf(Letter));
        Assert.All(inventory.ToEntries(), e => Assert.Equal(1, e.Quantity));
    }

    [Fact]
    public void Add_Full_IsRefusedAndNothingChanges()
    {
        // Um espaço com 15 pedras: caberiam 5, mas o pedido é de 6.
        var inventory = FullOfSwordsExcept(new InventoryEntry(10, Stone, 15));
        var before = inventory.ToEntries();

        var change = inventory.TryAdd(Stone, 6);

        Assert.False(change.Success);
        Assert.Equal(InventoryRejectReason.Full, change.Reason);
        Assert.Empty(change.ChangedSlots);
        Assert.Equal(before, inventory.ToEntries());

        Assert.False(inventory.TryAdd(Sword, 1).Success);
        Assert.Equal(before, inventory.ToEntries());
    }

    [Fact]
    public void Add_ExactlyWhatFits_IsAccepted()
    {
        var inventory = FullOfSwordsExcept(new InventoryEntry(10, Stone, 15));

        var change = inventory.TryAdd(Stone, 5);

        Assert.True(change.Success);
        Assert.Equal([10], change.ChangedSlots);
        Assert.Equal(new InventorySlot(Stone, 20), inventory[10]);
    }

    [Theory]
    [InlineData("nao-existe", 1, InventoryRejectReason.UnknownItem)]
    [InlineData("Pedra-com-marca", 1, InventoryRejectReason.UnknownItem)]
    [InlineData(null, 1, InventoryRejectReason.UnknownItem)]
    [InlineData(Stone, 0, InventoryRejectReason.InvalidQuantity)]
    [InlineData(Stone, -3, InventoryRejectReason.InvalidQuantity)]
    public void Add_UnknownItemOrInvalidQuantity_IsRefused(string? itemId, int quantity, InventoryRejectReason reason)
    {
        var inventory = New(new InventoryEntry(0, Stone, 1));

        var change = inventory.TryAdd(itemId, quantity);

        Assert.False(change.Success);
        Assert.Equal(reason, change.Reason);
        Assert.Equal([new InventoryEntry(0, Stone, 1)], inventory.ToEntries());
    }

    // Tirar

    [Fact]
    public void Remove_PartOfAStack()
    {
        var inventory = New(new InventoryEntry(3, Stone, 12));

        var change = inventory.TryRemove(Stone, 5);

        Assert.True(change.Success);
        Assert.Equal([3], change.ChangedSlots);
        Assert.Equal(new InventorySlot(Stone, 7), inventory[3]);
    }

    [Fact]
    public void Remove_FromSeveralStacks_TakesFromTheLastSlotFirstAndEmptiesSlots()
    {
        var inventory = New(
            new InventoryEntry(1, Stone, 20),
            new InventoryEntry(5, Sword, 1),
            new InventoryEntry(8, Stone, 4),
            new InventoryEntry(12, Stone, 6));

        var change = inventory.TryRemove(Stone, 13);

        Assert.True(change.Success);
        Assert.Equal([1, 8, 12], change.ChangedSlots);
        Assert.Equal(
            [new InventoryEntry(1, Stone, 17), new InventoryEntry(5, Sword, 1)],
            inventory.ToEntries());
        Assert.True(inventory[8].IsEmpty);
        Assert.True(inventory[12].IsEmpty);
    }

    [Fact]
    public void Remove_MoreThanItHas_IsRefusedAndNothingChanges()
    {
        var inventory = New(new InventoryEntry(1, Stone, 20), new InventoryEntry(2, Stone, 3));
        var before = inventory.ToEntries();

        var change = inventory.TryRemove(Stone, 24);

        Assert.False(change.Success);
        Assert.Equal(InventoryRejectReason.NotEnough, change.Reason);
        Assert.Empty(change.ChangedSlots);
        Assert.Equal(before, inventory.ToEntries());
        Assert.Equal(InventoryRejectReason.NotEnough, inventory.TryRemove(Letter, 1).Reason);
        Assert.Equal(InventoryRejectReason.InvalidQuantity, inventory.TryRemove(Stone, 0).Reason);
        Assert.Equal(before, inventory.ToEntries());
    }

    // Trocar (entrega de missão)

    [Fact]
    public void Exchange_FitsOnlyBecauseOfWhatLeaves()
    {
        // Cheio: as 3 pedras saem do espaço 4 e o escudo entra nele.
        var inventory = FullOfSwordsExcept(new InventoryEntry(4, Stone, 3));
        Assert.False(inventory.TryAdd(Shield, 1).Success);

        var change = inventory.TryExchange([(Stone, 3)], [(Shield, 1)]);

        Assert.True(change.Success);
        Assert.Equal(InventoryRejectReason.None, change.Reason);
        Assert.Equal([4], change.ChangedSlots);
        Assert.Equal(new InventorySlot(Shield, 1), inventory[4]);
        Assert.Equal(0, inventory.CountOf(Stone));
    }

    [Fact]
    public void Exchange_DoesNotFit_IsFullAndNothingChanges()
    {
        // Saem 3 de 4 pedras: o espaço continua ocupado e o escudo não cabe.
        var inventory = FullOfSwordsExcept(new InventoryEntry(4, Stone, 4));
        var before = inventory.ToEntries();

        var change = inventory.TryExchange([(Stone, 3)], [(Shield, 1)]);

        Assert.False(change.Success);
        Assert.Equal(InventoryRejectReason.Full, change.Reason);
        Assert.Empty(change.ChangedSlots);
        Assert.Equal(before, inventory.ToEntries());
    }

    [Fact]
    public void Exchange_SecondRemovalFails_IsNotEnoughAndTheFirstIsUndone()
    {
        var inventory = New(new InventoryEntry(0, Stone, 5), new InventoryEntry(1, Letter, 1));
        var before = inventory.ToEntries();

        var change = inventory.TryExchange([(Stone, 5), (Letter, 2)], [(Shield, 1)]);

        Assert.False(change.Success);
        Assert.Equal(InventoryRejectReason.NotEnough, change.Reason);
        Assert.Empty(change.ChangedSlots);
        Assert.Equal(before, inventory.ToEntries());
    }

    [Fact]
    public void Exchange_SecondAdditionFails_UndoesEverything()
    {
        var inventory = New(new InventoryEntry(0, Stone, 5));
        var before = inventory.ToEntries();

        Assert.Equal(
            InventoryRejectReason.UnknownItem,
            inventory.TryExchange([(Stone, 2)], [(Shield, 1), ("nao-existe", 1)]).Reason);
        Assert.Equal(before, inventory.ToEntries());
        Assert.Equal(
            InventoryRejectReason.InvalidQuantity,
            inventory.TryExchange([(Stone, 2)], [(Shield, 1), (Sword, 0)]).Reason);
        Assert.Equal(before, inventory.ToEntries());
    }

    [Fact]
    public void Exchange_ChangedSlots_AreTheFinalDifferencesInOrderWithoutRepeats()
    {
        // As pedras saem do 2 e do 6; a espada entra no 2, o escudo no 3; o 6 fica vazio.
        var inventory = New(new InventoryEntry(0, Letter, 1), new InventoryEntry(2, Stone, 20), new InventoryEntry(6, Stone, 2));

        var change = inventory.TryExchange([(Stone, 22)], [(Sword, 1), (Shield, 1)]);

        Assert.True(change.Success);
        Assert.Equal([1, 2, 6], change.ChangedSlots);
        Assert.Equal(
            [new InventoryEntry(0, Letter, 1), new InventoryEntry(1, Sword, 1), new InventoryEntry(2, Shield, 1)],
            inventory.ToEntries());
    }

    [Fact]
    public void Exchange_SlotThatEndsAsItWas_IsNotChanged()
    {
        // Sai a espada do espaço 0 e entra outra igual no mesmo espaço.
        var inventory = New(new InventoryEntry(0, Sword, 1));

        var change = inventory.TryExchange([(Sword, 1)], [(Sword, 1)]);

        Assert.True(change.Success);
        Assert.Empty(change.ChangedSlots);
        Assert.Equal([new InventoryEntry(0, Sword, 1)], inventory.ToEntries());
    }

    [Fact]
    public void Exchange_EmptyLists_SucceedWithoutChange()
    {
        var inventory = New(new InventoryEntry(0, Stone, 1));

        var change = inventory.TryExchange([], []);

        Assert.True(change.Success);
        Assert.Empty(change.ChangedSlots);
        Assert.Equal([new InventoryEntry(0, Stone, 1)], inventory.ToEntries());
    }

    // Mover

    [Fact]
    public void Move_ToEmptySlot_MovesTheContent()
    {
        var inventory = New(new InventoryEntry(0, Stone, 9));

        var change = inventory.TryMove(0, 17);

        Assert.True(change.Success);
        Assert.Equal([0, 17], change.ChangedSlots);
        Assert.Equal([new InventoryEntry(17, Stone, 9)], inventory.ToEntries());
    }

    [Fact]
    public void Move_SameStackableItem_MergesUpToTheMaxAndKeepsTheRestAtTheSource()
    {
        var inventory = New(new InventoryEntry(0, Stone, 9), new InventoryEntry(1, Stone, 15));

        var change = inventory.TryMove(0, 1);

        Assert.True(change.Success);
        Assert.Equal([0, 1], change.ChangedSlots);
        Assert.Equal([new InventoryEntry(0, Stone, 4), new InventoryEntry(1, Stone, 20)], inventory.ToEntries());
    }

    [Fact]
    public void Move_SameStackableItem_AllFits_EmptiesTheSource()
    {
        var inventory = New(new InventoryEntry(0, Stone, 5), new InventoryEntry(1, Stone, 15));

        var change = inventory.TryMove(0, 1);

        Assert.True(change.Success);
        Assert.Equal([0, 1], change.ChangedSlots);
        Assert.Equal([new InventoryEntry(1, Stone, 20)], inventory.ToEntries());
    }

    [Fact]
    public void Move_SameStackableItem_FullTarget_SwapsBoth()
    {
        var inventory = New(new InventoryEntry(0, Stone, 5), new InventoryEntry(1, Stone, 20));

        var change = inventory.TryMove(0, 1);

        Assert.True(change.Success);
        Assert.Equal([0, 1], change.ChangedSlots);
        Assert.Equal([new InventoryEntry(0, Stone, 20), new InventoryEntry(1, Stone, 5)], inventory.ToEntries());
    }

    [Fact]
    public void Move_DifferentItems_SwapsBothSlots()
    {
        var inventory = New(new InventoryEntry(2, Sword, 1), new InventoryEntry(9, Stone, 7));

        var change = inventory.TryMove(2, 9);

        Assert.True(change.Success);
        Assert.Equal([2, 9], change.ChangedSlots);
        Assert.Equal([new InventoryEntry(2, Stone, 7), new InventoryEntry(9, Sword, 1)], inventory.ToEntries());
    }

    [Fact]
    public void Move_SameNotStackableItem_SwapsWithoutChangingAnything()
    {
        var inventory = New(new InventoryEntry(0, Shield, 1), new InventoryEntry(1, Shield, 1));

        var change = inventory.TryMove(0, 1);

        Assert.True(change.Success);
        Assert.Empty(change.ChangedSlots);
        Assert.Equal([new InventoryEntry(0, Shield, 1), new InventoryEntry(1, Shield, 1)], inventory.ToEntries());
    }

    [Theory]
    [InlineData(-1, 0, InventoryRejectReason.InvalidSlot)]
    [InlineData(0, 30, InventoryRejectReason.InvalidSlot)]
    [InlineData(30, 0, InventoryRejectReason.InvalidSlot)]
    [InlineData(0, -5, InventoryRejectReason.InvalidSlot)]
    [InlineData(5, 0, InventoryRejectReason.EmptySource)]
    [InlineData(0, 0, InventoryRejectReason.SameSlot)]
    public void Move_Invalid_IsRefusedAndNothingChanges(int from, int to, InventoryRejectReason reason)
    {
        var inventory = New(new InventoryEntry(0, Stone, 3), new InventoryEntry(1, Sword, 1));
        var before = inventory.ToEntries();

        var change = inventory.TryMove(from, to);

        Assert.False(change.Success);
        Assert.Equal(reason, change.Reason);
        Assert.Empty(change.ChangedSlots);
        Assert.Equal(before, inventory.ToEntries());
    }

    // Carga

    [Fact]
    public void FromEntries_InAnyOrder_ToEntriesComesInSlotOrder()
    {
        var inventory = New(new InventoryEntry(20, Stone, 2), new InventoryEntry(3, Sword, 1));

        Assert.Equal([new InventoryEntry(3, Sword, 1), new InventoryEntry(20, Stone, 2)], inventory.ToEntries());
    }

    [Theory]
    [MemberData(nameof(InvalidEntries))]
    public void FromEntries_Invalid_IsRefusedWithTheProblem(InventoryEntry[] entries, string problem)
    {
        Assert.False(Inventory.TryFromEntries(entries, TestGameData.Real, out var inventory, out var found));
        Assert.Null(inventory);
        Assert.Equal(problem, found);
    }

    public static TheoryData<InventoryEntry[], string> InvalidEntries => new()
    {
        { [new InventoryEntry(0, "nao-existe", 1)], "item 'nao-existe' no espaço 0 não existe em items.json" },
        { [new InventoryEntry(30, Stone, 1)], "espaço 30 fora do intervalo 0 a 29" },
        { [new InventoryEntry(-1, Stone, 1)], "espaço -1 fora do intervalo 0 a 29" },
        { [new InventoryEntry(4, Stone, 1), new InventoryEntry(4, Sword, 1)], "espaço 4 repetido" },
        { [new InventoryEntry(2, Stone, 21)], "quantidade 21 do item 'pedra-com-marca' no espaço 2 fora de 1 a 20" },
        { [new InventoryEntry(2, Sword, 2)], "quantidade 2 do item 'espada-de-desbravador' no espaço 2 fora de 1 a 1" },
        { [new InventoryEntry(2, Stone, 0)], "quantidade 0 do item 'pedra-com-marca' no espaço 2 fora de 1 a 20" },
    };
}
