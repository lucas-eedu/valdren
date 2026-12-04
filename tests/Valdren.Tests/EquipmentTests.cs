using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Stats;

namespace Valdren.Tests;

/// <summary>
/// A classe <see cref="Equipment"/> sem rede nem banco: equipar, trocar,
/// cada recusa (sem mudar nada), duas mãos, desequipar, soma dos bônus,
/// aparência e a carga das entradas salvas.
/// </summary>
public class EquipmentTests
{
    private const string Sword = "espada-de-desbravador";
    private const string Shield = "escudo-de-tabuas";
    private const string Bow = "arco-de-freixo";
    private const string Vest = "gibao-de-tharn";
    private const string Cloak = "capa-de-viagem";
    private const string Stone = "pedra-com-marca";

    /// <summary>Arma de duas mãos de teste para o DK, que também usa escudo.</summary>
    private const string GreatSword = "montante-teste";

    /// <summary>Outra espada de uma mão de teste para o DK.</summary>
    private const string Axe = "machado-teste";

    /// <summary>Os dados reais mais duas armas de teste do DK.</summary>
    private static GameData Data { get; } = new(
        TestGameData.Real.Classes,
        TestGameData.Real.Monsters,
        TestGameData.Real.Levels,
        TestGameData.Real.Skills,
        [
            .. TestGameData.Real.Items,
            new ItemData(
                GreatSword, "Montante", ItemType.Equipment, false, 1,
                new EquipmentData(EquipmentSlot.MainHand, ["dk"], 1, true, new ItemBonuses(PhysicalAttack: 7))),
            new ItemData(
                Axe, "Machado", ItemType.Equipment, false, 1,
                new EquipmentData(EquipmentSlot.MainHand, ["dk"], 1, false, new ItemBonuses(PhysicalAttack: 4))),
        ]);

    private readonly Inventory _inventory = new(Data);
    private readonly Equipment _equipment = new(Data);

    /// <summary>Põe o item no espaço do inventário (o inventário começa vazio).</summary>
    private void Put(int slot, string itemId, int quantity = 1)
    {
        Assert.True(_inventory.TryAdd(itemId, quantity).Success);
        var at = Array.FindIndex(_inventory.ToEntries(), e => e.ItemId == itemId);
        var from = _inventory.ToEntries()[at].Slot;
        if (from != slot)
        {
            Assert.True(_inventory.TryMove(from, slot).Success);
        }
    }

    /// <summary>Enche todos os espaços vazios do inventário com pedras.</summary>
    private void FillInventory()
    {
        var empty = Inventory.SlotCount - _inventory.ToEntries().Length;
        Assert.True(_inventory.TryAdd(Stone, empty * 20).Success);
        Assert.Equal(Inventory.SlotCount, _inventory.ToEntries().Length);
    }

    private void Equip(EquipmentSlot slot, string itemId)
    {
        Put(29, itemId);
        Assert.True(_equipment.TryEquip(_inventory, 29, slot, "dk", 30).Success);
    }

    /// <summary>Retrato do inventário e do equipamento, comparável pelo conteúdo.</summary>
    private string State() =>
        string.Join(", ", _inventory.ToEntries().Select(e => e.ToString()))
        + " | "
        + string.Join(", ", _equipment.ToEntries().Select(e => e.ToString()));

    // Equipar

    [Fact]
    public void Equip_EmptySlot_MovesTheItemFromInventory()
    {
        Put(4, Sword);

        var change = _equipment.TryEquip(_inventory, 4, EquipmentSlot.MainHand, "dk", 1);

        Assert.True(change.Success);
        Assert.Equal(EquipmentRejectReason.None, change.Reason);
        Assert.Equal([4], change.ChangedInventorySlots);
        Assert.Equal([EquipmentSlot.MainHand], change.ChangedEquipmentSlots);
        Assert.Equal(Sword, _equipment[EquipmentSlot.MainHand]);
        Assert.True(_inventory[4].IsEmpty);
    }

    [Fact]
    public void Equip_OccupiedSlot_SwapsBackToTheSameInventorySlot()
    {
        Equip(EquipmentSlot.MainHand, Sword);
        Put(7, Axe);

        var change = _equipment.TryEquip(_inventory, 7, EquipmentSlot.MainHand, "dk", 1);

        Assert.True(change.Success);
        Assert.Equal([7], change.ChangedInventorySlots);
        Assert.Equal(Axe, _equipment[EquipmentSlot.MainHand]);
        Assert.Equal(new InventorySlot(Sword, 1), _inventory[7]);
    }

    [Fact]
    public void Equip_SwapWithFullInventory_StillWorks()
    {
        Equip(EquipmentSlot.MainHand, Sword);
        Put(0, Axe);
        FillInventory();

        Assert.True(_equipment.TryEquip(_inventory, 0, EquipmentSlot.MainHand, "dk", 1).Success);
        Assert.Equal(new InventorySlot(Sword, 1), _inventory[0]);
    }

    [Fact]
    public void Equip_AtExactlyTheRequiredLevel_Works()
    {
        Put(0, Cloak);

        Assert.True(_equipment.TryEquip(_inventory, 0, EquipmentSlot.Cloak, "mago", 5).Success);
    }

    // Recusas

    [Theory]
    [InlineData(-1, EquipmentSlot.MainHand, EquipmentRejectReason.InvalidSlot)]
    [InlineData(30, EquipmentSlot.MainHand, EquipmentRejectReason.InvalidSlot)]
    [InlineData(0, (EquipmentSlot)8, EquipmentRejectReason.InvalidSlot)]
    [InlineData(0, (EquipmentSlot)(-1), EquipmentRejectReason.InvalidSlot)]
    [InlineData(5, EquipmentSlot.MainHand, EquipmentRejectReason.EmptySource)]
    [InlineData(1, EquipmentSlot.MainHand, EquipmentRejectReason.NotEquipment)]
    [InlineData(0, EquipmentSlot.OffHand, EquipmentRejectReason.WrongSlot)]
    [InlineData(2, EquipmentSlot.MainHand, EquipmentRejectReason.WrongClass)]
    [InlineData(3, EquipmentSlot.Cloak, EquipmentRejectReason.LevelTooLow)]
    public void Equip_Refused_ChangesNothing(int inventorySlot, EquipmentSlot slot, EquipmentRejectReason reason)
    {
        Put(0, Sword);
        Put(1, Stone, 3);
        Put(2, Bow);
        Put(3, Cloak);
        Equip(EquipmentSlot.Chest, Vest);
        var before = State();

        var change = _equipment.TryEquip(_inventory, inventorySlot, slot, "dk", 4);

        Assert.False(change.Success);
        Assert.Equal(reason, change.Reason);
        Assert.Empty(change.ChangedInventorySlots);
        Assert.Empty(change.ChangedEquipmentSlots);
        Assert.Equal(before, State());
    }

    [Fact]
    public void Equip_OffHandWithTwoHandedMainHand_IsRefusedWithOffHandBlocked()
    {
        Equip(EquipmentSlot.MainHand, GreatSword);
        Put(0, Shield);
        var before = State();

        var change = _equipment.TryEquip(_inventory, 0, EquipmentSlot.OffHand, "dk", 1);

        Assert.Equal(EquipmentRejectReason.OffHandBlocked, change.Reason);
        Assert.Equal(before, State());
    }

    // Duas mãos

    [Fact]
    public void TwoHanded_WithOffHandAndEmptyMainHand_SendsOffHandToTheVacatedSlot()
    {
        Equip(EquipmentSlot.OffHand, Shield);
        Put(5, GreatSword);
        FillInventory();

        var change = _equipment.TryEquip(_inventory, 5, EquipmentSlot.MainHand, "dk", 1);

        Assert.True(change.Success);
        Assert.Equal([5], change.ChangedInventorySlots);
        Assert.Equal([EquipmentSlot.MainHand, EquipmentSlot.OffHand], change.ChangedEquipmentSlots);
        Assert.Equal(GreatSword, _equipment[EquipmentSlot.MainHand]);
        Assert.Null(_equipment[EquipmentSlot.OffHand]);
        Assert.Equal(new InventorySlot(Shield, 1), _inventory[5]);
    }

    [Fact]
    public void TwoHanded_WithOffHandAndOccupiedMainHand_SendsOffHandToTheFirstEmptySlot()
    {
        Equip(EquipmentSlot.MainHand, Sword);
        Equip(EquipmentSlot.OffHand, Shield);
        Put(0, Stone, 5);
        Put(3, GreatSword);

        var change = _equipment.TryEquip(_inventory, 3, EquipmentSlot.MainHand, "dk", 1);

        Assert.True(change.Success);
        Assert.Equal([1, 3], change.ChangedInventorySlots);
        Assert.Equal(new InventorySlot(Sword, 1), _inventory[3]);
        Assert.Equal(new InventorySlot(Shield, 1), _inventory[1]);
        Assert.Equal(
            [new EquipmentEntry(EquipmentSlot.MainHand, GreatSword)],
            _equipment.ToEntries());
    }

    [Fact]
    public void TwoHanded_WithOffHandOccupiedMainHandAndFullInventory_IsRefusedWithInventoryFull()
    {
        Equip(EquipmentSlot.MainHand, Sword);
        Equip(EquipmentSlot.OffHand, Shield);
        Put(0, GreatSword);
        FillInventory();
        var before = State();

        var change = _equipment.TryEquip(_inventory, 0, EquipmentSlot.MainHand, "dk", 1);

        Assert.Equal(EquipmentRejectReason.InventoryFull, change.Reason);
        Assert.Equal(before, State());
    }

    [Fact]
    public void TwoHanded_WithoutOffHand_IsASimpleEquip()
    {
        Put(0, Bow);

        var change = _equipment.TryEquip(_inventory, 0, EquipmentSlot.MainHand, "arqueiro", 1);

        Assert.True(change.Success);
        Assert.Equal([EquipmentSlot.MainHand], change.ChangedEquipmentSlots);
    }

    // Desequipar

    [Fact]
    public void Unequip_GoesToTheFirstEmptyInventorySlot()
    {
        Equip(EquipmentSlot.Chest, Vest);
        Put(0, Stone, 2);

        var change = _equipment.TryUnequip(_inventory, EquipmentSlot.Chest);

        Assert.True(change.Success);
        Assert.Equal([1], change.ChangedInventorySlots);
        Assert.Equal([EquipmentSlot.Chest], change.ChangedEquipmentSlots);
        Assert.Null(_equipment[EquipmentSlot.Chest]);
        Assert.Equal(new InventorySlot(Vest, 1), _inventory[1]);
    }

    [Fact]
    public void Unequip_WithFullInventory_IsRefusedWithInventoryFull()
    {
        Equip(EquipmentSlot.Chest, Vest);
        FillInventory();
        var before = State();

        var change = _equipment.TryUnequip(_inventory, EquipmentSlot.Chest);

        Assert.Equal(EquipmentRejectReason.InventoryFull, change.Reason);
        Assert.Equal(before, State());
    }

    [Theory]
    [InlineData(EquipmentSlot.Helmet, EquipmentRejectReason.EmptySource)]
    [InlineData((EquipmentSlot)8, EquipmentRejectReason.InvalidSlot)]
    public void Unequip_EmptyOrInvalidSlot_IsRefused(EquipmentSlot slot, EquipmentRejectReason reason)
    {
        Equip(EquipmentSlot.Chest, Vest);
        var before = State();

        Assert.Equal(reason, _equipment.TryUnequip(_inventory, slot).Reason);
        Assert.Equal(before, State());
    }

    // Bônus e aparência

    [Fact]
    public void TotalBonuses_SumsTheSixAttributesOfEveryEquippedItem()
    {
        Assert.Equal(CharacterStats.Zero, _equipment.TotalBonuses());

        Equip(EquipmentSlot.MainHand, Sword);
        Equip(EquipmentSlot.OffHand, Shield);
        Equip(EquipmentSlot.Chest, Vest);
        Equip(EquipmentSlot.Cloak, Cloak);

        Assert.Equal(new CharacterStats(10, 0, 3, 0, 4, 1, 0, 0, 0, 0), _equipment.TotalBonuses());
    }

    [Fact]
    public void TotalBonuses_EnterTheStatCalculator()
    {
        Assert.True(Data.TryGetClass("dk", out var dk));
        Equip(EquipmentSlot.Chest, Vest);

        var stats = StatCalculator.Compute(dk, 1, [_equipment.TotalBonuses()]);

        Assert.Equal(StatCalculator.Compute(dk, 1) with { MaxHp = 130, PhysicalDefense = 12 }, stats);
    }

    [Fact]
    public void AppearanceIds_AreTheEightSlotsInEnumOrderWithEmptyText()
    {
        Assert.Equal(Equipment.EmptyAppearance(), _equipment.AppearanceIds());
        Assert.Equal(8, Equipment.EmptyAppearance().Length);

        Equip(EquipmentSlot.Cloak, Cloak);
        Equip(EquipmentSlot.MainHand, Sword);

        Assert.Equal([Sword, "", "", "", "", "", "", Cloak], _equipment.AppearanceIds());
    }

    [Fact]
    public void ToEntries_OnlyOccupiedInEnumOrder()
    {
        Equip(EquipmentSlot.Cloak, Cloak);
        Equip(EquipmentSlot.MainHand, Sword);

        Assert.Equal(
            [new EquipmentEntry(EquipmentSlot.MainHand, Sword), new EquipmentEntry(EquipmentSlot.Cloak, Cloak)],
            _equipment.ToEntries());
    }

    // Carga

    [Fact]
    public void TryFromEntries_RoundTripsAndDoesNotRecheckClassNorLevel()
    {
        // O arco é do Arqueiro e a capa é do nível 5: a carga não reconfere.
        EquipmentEntry[] entries = [new(EquipmentSlot.MainHand, Bow), new(EquipmentSlot.Cloak, Cloak)];

        Assert.True(Equipment.TryFromEntries(entries, Data, out var loaded, out var problem), problem);
        Assert.Equal(entries, loaded.ToEntries());
    }

    [Theory]
    [MemberData(nameof(InvalidEntries))]
    public void TryFromEntries_Invalid_RefusesTheWholeSetWithTheProblem(EquipmentEntry[] entries, string expected)
    {
        Assert.False(Equipment.TryFromEntries(entries, Data, out var loaded, out var problem));
        Assert.Null(loaded);
        Assert.Equal(expected, problem);
    }

    public static TheoryData<EquipmentEntry[], string> InvalidEntries => new()
    {
        { [new EquipmentEntry((EquipmentSlot)8, Vest)], "espaço 8 fora do intervalo 0 a 7" },
        { [new EquipmentEntry(EquipmentSlot.Chest, Vest), new EquipmentEntry(EquipmentSlot.Chest, Vest)], "espaço torso repetido" },
        { [new EquipmentEntry(EquipmentSlot.MainHand, "sumido")], "item 'sumido' no espaço mao_principal não existe em items.json" },
        { [new EquipmentEntry(EquipmentSlot.Chest, Stone)], "item 'pedra-com-marca' no espaço torso não é equipamento" },
        { [new EquipmentEntry(EquipmentSlot.OffHand, Sword)], "item 'espada-de-desbravador' no espaço mao_secundaria é do espaço mao_principal" },
        {
            [new EquipmentEntry(EquipmentSlot.OffHand, Shield), new EquipmentEntry(EquipmentSlot.MainHand, GreatSword)],
            "item 'escudo-de-tabuas' no espaço mao_secundaria com a arma de duas mãos 'montante-teste' no espaço mao_principal"
        },
    };
}
