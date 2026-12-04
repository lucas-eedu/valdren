using System.Globalization;
using System.Text;
using Valdren.Shared.Appearance;
using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Sets dos níveis 1, 5 e 10 e armas dos níveis 1 e 10 das quatro classes nos
/// Campos de Tharn (tarefa 8.6). Valores provisórios de
/// <c>docs/design/2026-12-02-valores-provisorios-equipamento.md</c>; peças e
/// cores de <c>docs/design/2026-12-02-valores-provisorios-boneco.md</c>.
/// </summary>
public class EquipmentSetsTests
{
    private static readonly string[] Classes = ["dk", "arqueiro", "mago", "healer"];

    private static readonly int[] SetLevels = [1, 5, 10];

    private static readonly EquipmentSlot[] SetSlots =
    [
        EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs,
        EquipmentSlot.Gloves, EquipmentSlot.Boots, EquipmentSlot.Cloak,
    ];

    private const string Kettle = "hat/helmet/kettle/adult";
    private const string Greathelm = "hat/helmet/greathelm/male";
    private const string Leather = "torso/armour/leather/male";
    private const string Chainmail = "torso/chainmail/male";
    private const string PlateTorso = "torso/armour/plate/male";
    private const string Pantaloons = "legs/pantaloons/male";
    private const string PlateLegs = "legs/armour/plate/male";
    private const string Gloves = "arms/hands/gloves/male";
    private const string PlateArms = "arms/armour/plate/male";
    private const string Boots = "feet/boots/basic/male";
    private const string PlateFeet = "feet/armour/plate/male";
    private const string Cape = "cape/solid";

    private static ItemData Piece(
        string classId, int level, EquipmentSlot slot, string id, string name, ItemBonuses bonuses, string piece, string? modulate) =>
        new(id, name, ItemType.Equipment, false, 1,
            new EquipmentData(slot, [classId], level, false, bonuses, new ItemVisual(piece, modulate)));

    private static ItemData Hand(
        string classId, EquipmentSlot slot, string id, string name, bool twoHanded, ItemBonuses bonuses, string piece, string? modulate) =>
        new(id, name, ItemType.Equipment, false, 1,
            new EquipmentData(slot, [classId], 10, twoHanded, bonuses, new ItemVisual(piece, modulate)));

    /// <summary>As 72 peças de set e as 6 armas e escudos do nível 10, como no documento.</summary>
    public static ItemData[] Expected { get; } =
    [
        // DK.
        Piece("dk", 1, EquipmentSlot.Helmet, "elmo-do-recruta", "Elmo do Recruta", new(PhysicalDefense: 1), Kettle, "#a08868"),
        Piece("dk", 1, EquipmentSlot.Chest, "gibao-do-recruta", "Gibão do Recruta", new(MaxHp: 10, PhysicalDefense: 2), Leather, "#a08868"),
        Piece("dk", 1, EquipmentSlot.Legs, "calcas-do-recruta", "Calças do Recruta", new(PhysicalDefense: 1), Pantaloons, "#a08868"),
        Piece("dk", 1, EquipmentSlot.Gloves, "luvas-do-recruta", "Luvas do Recruta", new(PhysicalAttack: 1), Gloves, "#a08868"),
        Piece("dk", 1, EquipmentSlot.Boots, "botas-do-recruta", "Botas do Recruta", new(PhysicalDefense: 1), Boots, "#a08868"),
        Piece("dk", 1, EquipmentSlot.Cloak, "capa-do-recruta", "Capa do Recruta", new(MagicDefense: 1), Cape, "#a08868"),
        Piece("dk", 5, EquipmentSlot.Helmet, "elmo-da-palicada", "Elmo da Paliçada", new(MaxHp: 10, PhysicalDefense: 2), Kettle, "#9098a0"),
        Piece("dk", 5, EquipmentSlot.Chest, "cota-da-palicada", "Cota da Paliçada", new(MaxHp: 20, PhysicalDefense: 4), Chainmail, "#9098a0"),
        Piece("dk", 5, EquipmentSlot.Legs, "perneiras-da-palicada", "Perneiras da Paliçada", new(MaxHp: 10, PhysicalDefense: 3), Pantaloons, "#9098a0"),
        Piece("dk", 5, EquipmentSlot.Gloves, "luvas-da-palicada", "Luvas da Paliçada", new(PhysicalAttack: 2, PhysicalDefense: 1), Gloves, "#9098a0"),
        Piece("dk", 5, EquipmentSlot.Boots, "botas-da-palicada", "Botas da Paliçada", new(PhysicalDefense: 2), Boots, "#9098a0"),
        Piece("dk", 5, EquipmentSlot.Cloak, "capa-da-palicada", "Capa da Paliçada", new(MagicDefense: 3), Cape, "#9098a0"),
        Piece("dk", 10, EquipmentSlot.Helmet, "elmo-da-vigilia", "Elmo da Vigília", new(MaxHp: 20, PhysicalDefense: 4), Greathelm, "#c8ccd4"),
        Piece("dk", 10, EquipmentSlot.Chest, "couraca-da-vigilia", "Couraça da Vigília", new(MaxHp: 40, PhysicalDefense: 7), PlateTorso, "#c8ccd4"),
        Piece("dk", 10, EquipmentSlot.Legs, "grevas-da-vigilia", "Grevas da Vigília", new(MaxHp: 20, PhysicalDefense: 5), PlateLegs, "#c8ccd4"),
        Piece("dk", 10, EquipmentSlot.Gloves, "manoplas-da-vigilia", "Manoplas da Vigília", new(PhysicalAttack: 4, PhysicalDefense: 2), PlateArms, "#c8ccd4"),
        Piece("dk", 10, EquipmentSlot.Boots, "botas-da-vigilia", "Botas da Vigília", new(MaxHp: 10, PhysicalDefense: 3), PlateFeet, "#c8ccd4"),
        Piece("dk", 10, EquipmentSlot.Cloak, "manto-da-vigilia", "Manto da Vigília", new(MagicDefense: 6), Cape, "#c8ccd4"),
        Hand("dk", EquipmentSlot.MainHand, "espada-da-vigilia", "Espada da Vigília", false, new(PhysicalAttack: 10), "weapon/sword/arming", "#d0d8e8"),
        Hand("dk", EquipmentSlot.OffHand, "escudo-da-vigilia", "Escudo da Vigília", false, new(MaxHp: 20, PhysicalDefense: 6), "shield/crusader", null),

        // Arqueiro.
        Piece("arqueiro", 1, EquipmentSlot.Helmet, "capuz-do-batedor", "Capuz do Batedor", new(PhysicalDefense: 1), Kettle, "#8a9a6a"),
        Piece("arqueiro", 1, EquipmentSlot.Chest, "gibao-do-batedor", "Gibão do Batedor", new(MaxHp: 8, PhysicalDefense: 1), Leather, "#8a9a6a"),
        Piece("arqueiro", 1, EquipmentSlot.Legs, "calcas-do-batedor", "Calças do Batedor", new(PhysicalDefense: 1), Pantaloons, "#8a9a6a"),
        Piece("arqueiro", 1, EquipmentSlot.Gloves, "luvas-do-batedor", "Luvas do Batedor", new(PhysicalAttack: 2), Gloves, "#8a9a6a"),
        Piece("arqueiro", 1, EquipmentSlot.Boots, "botas-do-batedor", "Botas do Batedor", new(PhysicalDefense: 1), Boots, "#8a9a6a"),
        Piece("arqueiro", 1, EquipmentSlot.Cloak, "capa-do-batedor", "Capa do Batedor", new(MagicDefense: 1), Cape, "#8a9a6a"),
        Piece("arqueiro", 5, EquipmentSlot.Helmet, "capuz-do-rastreador", "Capuz do Rastreador", new(PhysicalDefense: 2), Kettle, "#6a8a4a"),
        Piece("arqueiro", 5, EquipmentSlot.Chest, "gibao-do-rastreador", "Gibão do Rastreador", new(MaxHp: 15, PhysicalDefense: 3), Leather, "#6a8a4a"),
        Piece("arqueiro", 5, EquipmentSlot.Legs, "calcas-do-rastreador", "Calças do Rastreador", new(MaxHp: 5, PhysicalDefense: 2), Pantaloons, "#6a8a4a"),
        Piece("arqueiro", 5, EquipmentSlot.Gloves, "luvas-do-rastreador", "Luvas do Rastreador", new(PhysicalAttack: 3), Gloves, "#6a8a4a"),
        Piece("arqueiro", 5, EquipmentSlot.Boots, "botas-do-rastreador", "Botas do Rastreador", new(PhysicalAttack: 1, PhysicalDefense: 1), Boots, "#6a8a4a"),
        Piece("arqueiro", 5, EquipmentSlot.Cloak, "capa-do-rastreador", "Capa do Rastreador", new(MagicDefense: 2), Cape, "#6a8a4a"),
        Piece("arqueiro", 10, EquipmentSlot.Helmet, "elmo-da-orla", "Elmo da Orla", new(MaxHp: 10, PhysicalDefense: 3), Kettle, "#4a6a3a"),
        Piece("arqueiro", 10, EquipmentSlot.Chest, "cota-da-orla", "Cota da Orla", new(MaxHp: 30, PhysicalDefense: 5), Chainmail, "#4a6a3a"),
        Piece("arqueiro", 10, EquipmentSlot.Legs, "perneiras-da-orla", "Perneiras da Orla", new(MaxHp: 10, PhysicalDefense: 4), Pantaloons, "#4a6a3a"),
        Piece("arqueiro", 10, EquipmentSlot.Gloves, "bracadeiras-da-orla", "Braçadeiras da Orla", new(PhysicalAttack: 6), Gloves, "#4a6a3a"),
        Piece("arqueiro", 10, EquipmentSlot.Boots, "botas-da-orla", "Botas da Orla", new(PhysicalAttack: 2, PhysicalDefense: 2), Boots, "#4a6a3a"),
        Piece("arqueiro", 10, EquipmentSlot.Cloak, "capa-da-orla", "Capa da Orla", new(MagicDefense: 4), Cape, "#4a6a3a"),
        Hand("arqueiro", EquipmentSlot.MainHand, "arco-da-orla", "Arco da Orla", true, new(PhysicalAttack: 12), "weapon/ranged/bow/normal", "#806040"),

        // Mago.
        Piece("mago", 1, EquipmentSlot.Helmet, "capuz-do-aprendiz", "Capuz do Aprendiz", new(MagicDefense: 1), Kettle, "#8a8ab0"),
        Piece("mago", 1, EquipmentSlot.Chest, "tunica-do-aprendiz", "Túnica do Aprendiz", new(MaxMp: 10, MagicDefense: 1), Leather, "#8a8ab0"),
        Piece("mago", 1, EquipmentSlot.Legs, "calcas-do-aprendiz", "Calças do Aprendiz", new(PhysicalDefense: 1), Pantaloons, "#8a8ab0"),
        Piece("mago", 1, EquipmentSlot.Gloves, "luvas-do-aprendiz", "Luvas do Aprendiz", new(MagicAttack: 2), Gloves, "#8a8ab0"),
        Piece("mago", 1, EquipmentSlot.Boots, "botas-do-aprendiz", "Botas do Aprendiz", new(PhysicalDefense: 1), Boots, "#8a8ab0"),
        Piece("mago", 1, EquipmentSlot.Cloak, "capa-do-aprendiz", "Capa do Aprendiz", new(MagicDefense: 1), Cape, "#8a8ab0"),
        Piece("mago", 5, EquipmentSlot.Helmet, "capuz-do-erudito", "Capuz do Erudito", new(MaxMp: 10, MagicDefense: 2), Kettle, "#6a6ac0"),
        Piece("mago", 5, EquipmentSlot.Chest, "tunica-do-erudito", "Túnica do Erudito", new(MaxMp: 20, PhysicalDefense: 1, MagicDefense: 3), Leather, "#6a6ac0"),
        Piece("mago", 5, EquipmentSlot.Legs, "calcas-do-erudito", "Calças do Erudito", new(PhysicalDefense: 2, MagicDefense: 1), Pantaloons, "#6a6ac0"),
        Piece("mago", 5, EquipmentSlot.Gloves, "luvas-do-erudito", "Luvas do Erudito", new(MagicAttack: 3), Gloves, "#6a6ac0"),
        Piece("mago", 5, EquipmentSlot.Boots, "botas-do-erudito", "Botas do Erudito", new(PhysicalDefense: 2), Boots, "#6a6ac0"),
        Piece("mago", 5, EquipmentSlot.Cloak, "manto-do-erudito", "Manto do Erudito", new(MagicDefense: 3), Cape, "#6a6ac0"),
        Piece("mago", 10, EquipmentSlot.Helmet, "capuz-da-brasa", "Capuz da Brasa", new(MaxMp: 20, MagicDefense: 4), Kettle, "#a04a3a"),
        Piece("mago", 10, EquipmentSlot.Chest, "veste-da-brasa", "Veste da Brasa", new(MaxMp: 40, PhysicalDefense: 2, MagicDefense: 5), Leather, "#a04a3a"),
        Piece("mago", 10, EquipmentSlot.Legs, "calcas-da-brasa", "Calças da Brasa", new(PhysicalDefense: 3, MagicDefense: 2), Pantaloons, "#a04a3a"),
        Piece("mago", 10, EquipmentSlot.Gloves, "luvas-da-brasa", "Luvas da Brasa", new(MagicAttack: 6), Gloves, "#a04a3a"),
        Piece("mago", 10, EquipmentSlot.Boots, "botas-da-brasa", "Botas da Brasa", new(MaxHp: 10, PhysicalDefense: 3), Boots, "#a04a3a"),
        Piece("mago", 10, EquipmentSlot.Cloak, "manto-da-brasa", "Manto da Brasa", new(MagicDefense: 5), Cape, "#a04a3a"),
        Hand("mago", EquipmentSlot.MainHand, "cajado-da-brasa", "Cajado da Brasa", true, new(MagicAttack: 12), "weapon/magic/simple", "#c05030"),

        // Healer.
        Piece("healer", 1, EquipmentSlot.Helmet, "capuz-do-novico", "Capuz do Noviço", new(MagicDefense: 1), Kettle, "#d8d0b8"),
        Piece("healer", 1, EquipmentSlot.Chest, "tunica-do-novico", "Túnica do Noviço", new(MaxHp: 5, MaxMp: 5, MagicDefense: 1), Leather, "#d8d0b8"),
        Piece("healer", 1, EquipmentSlot.Legs, "calcas-do-novico", "Calças do Noviço", new(PhysicalDefense: 1), Pantaloons, "#d8d0b8"),
        Piece("healer", 1, EquipmentSlot.Gloves, "luvas-do-novico", "Luvas do Noviço", new(MagicAttack: 1), Gloves, "#d8d0b8"),
        Piece("healer", 1, EquipmentSlot.Boots, "botas-do-novico", "Botas do Noviço", new(PhysicalDefense: 1), Boots, "#d8d0b8"),
        Piece("healer", 1, EquipmentSlot.Cloak, "capa-do-novico", "Capa do Noviço", new(MagicDefense: 2), Cape, "#d8d0b8"),
        Piece("healer", 5, EquipmentSlot.Helmet, "capuz-do-peregrino", "Capuz do Peregrino", new(MaxMp: 10, MagicDefense: 2), Kettle, "#e8e0c0"),
        Piece("healer", 5, EquipmentSlot.Chest, "tunica-do-peregrino", "Túnica do Peregrino", new(MaxHp: 15, MaxMp: 10, PhysicalDefense: 2, MagicDefense: 3), Leather, "#e8e0c0"),
        Piece("healer", 5, EquipmentSlot.Legs, "calcas-do-peregrino", "Calças do Peregrino", new(PhysicalDefense: 2, MagicDefense: 1), Pantaloons, "#e8e0c0"),
        Piece("healer", 5, EquipmentSlot.Gloves, "luvas-do-peregrino", "Luvas do Peregrino", new(MaxMp: 5, MagicAttack: 2), Gloves, "#e8e0c0"),
        Piece("healer", 5, EquipmentSlot.Boots, "botas-do-peregrino", "Botas do Peregrino", new(PhysicalDefense: 2), Boots, "#e8e0c0"),
        Piece("healer", 5, EquipmentSlot.Cloak, "manto-do-peregrino", "Manto do Peregrino", new(MagicDefense: 4), Cape, "#e8e0c0"),
        Piece("healer", 10, EquipmentSlot.Helmet, "elmo-do-relicario", "Elmo do Relicário", new(MaxMp: 20, MagicDefense: 4), Kettle, "#f0e0a0"),
        Piece("healer", 10, EquipmentSlot.Chest, "cota-do-relicario", "Cota do Relicário", new(MaxHp: 30, MaxMp: 20, PhysicalDefense: 3, MagicDefense: 5), Chainmail, "#f0e0a0"),
        Piece("healer", 10, EquipmentSlot.Legs, "perneiras-do-relicario", "Perneiras do Relicário", new(PhysicalDefense: 3, MagicDefense: 2), Pantaloons, "#f0e0a0"),
        Piece("healer", 10, EquipmentSlot.Gloves, "luvas-do-relicario", "Luvas do Relicário", new(MaxMp: 10, MagicAttack: 4), Gloves, "#f0e0a0"),
        Piece("healer", 10, EquipmentSlot.Boots, "botas-do-relicario", "Botas do Relicário", new(MaxHp: 10, PhysicalDefense: 3), Boots, "#f0e0a0"),
        Piece("healer", 10, EquipmentSlot.Cloak, "manto-do-relicario", "Manto do Relicário", new(MagicDefense: 6), Cape, "#f0e0a0"),
        Hand("healer", EquipmentSlot.MainHand, "cetro-do-relicario", "Cetro do Relicário", false, new(MaxMp: 20, MagicAttack: 8), "weapon/magic/simple", "#d8e8f0"),
        Hand("healer", EquipmentSlot.OffHand, "escudo-do-relicario", "Escudo do Relicário", false, new(PhysicalDefense: 3, MagicDefense: 5), "shield/crusader", "#f0e0a0"),
    ];

    /// <summary>Peças de set: equipamento de uma classe só fora das mãos.</summary>
    private static ItemData[] SetPieces() =>
        [.. TestGameData.Real.Items.Where(i =>
            i.Equipment is { } e
            && e.AllowedClasses.Count == 1
            && e.Slot is not (EquipmentSlot.MainHand or EquipmentSlot.OffHand))];

    private static ItemData SetPiece(string classId, int level, EquipmentSlot slot) =>
        Assert.Single(SetPieces(), i =>
            i.Equipment!.AllowedClasses[0] == classId && i.Equipment.RequiredLevel == level && i.Equipment.Slot == slot);

    private static ItemBonuses SetTotal(string classId, int level)
    {
        var pieces = SetSlots.Select(s => SetPiece(classId, level, s).Equipment!.Bonuses).ToArray();
        return new ItemBonuses(
            pieces.Sum(b => b.MaxHp),
            pieces.Sum(b => b.MaxMp),
            pieces.Sum(b => b.PhysicalAttack),
            pieces.Sum(b => b.MagicAttack),
            pieces.Sum(b => b.PhysicalDefense),
            pieces.Sum(b => b.MagicDefense));
    }

    private static int[] Values(ItemBonuses b) =>
        [b.MaxHp, b.MaxMp, b.PhysicalAttack, b.MagicAttack, b.PhysicalDefense, b.MagicDefense];

    private static ItemData Item(string id) => Assert.Single(TestGameData.Real.Items, i => i.Id == id);

    [Fact]
    public void Items_ContainTheExpectedSetsAndWeapons()
    {
        foreach (var expected in Expected)
        {
            Assert.Equal(expected, Item(expected.Id));
        }
    }

    [Fact]
    public void Items_HaveOnePieceOfEachSlotPerClassAndLevel()
    {
        var pieces = SetPieces();

        Assert.Equal(72, pieces.Length);
        foreach (var classId in Classes)
        {
            foreach (var level in SetLevels)
            {
                foreach (var slot in SetSlots)
                {
                    var piece = SetPiece(classId, level, slot);
                    Assert.Equal(ItemType.Equipment, piece.Type);
                    Assert.False(piece.Stackable, piece.Id);
                    Assert.False(piece.Equipment!.TwoHanded, piece.Id);
                }
            }
        }
    }

    [Fact]
    public void Items_CountsMatchTheRegion()
    {
        Assert.Equal(103, TestGameData.Real.Items.Count);
        Assert.Equal(87, TestGameData.Real.Items.Count(i => i.Type == ItemType.Equipment));
        Assert.Equal(13, TestGameData.Real.Items.Count(i => i.Type == ItemType.Quest));
        Assert.Equal(2, TestGameData.Real.Items.Count(i => i.Type == ItemType.Consumable));
        Assert.Equal(1, TestGameData.Real.Items.Count(i => i.Type == ItemType.Currency));
    }

    [Fact]
    public void Items_IdsAreUniqueShortAndDerivedFromTheName()
    {
        Assert.Equal(
            TestGameData.Real.Items.Count,
            TestGameData.Real.Items.Select(i => i.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.All(Expected, i =>
        {
            Assert.True(i.Id.Length <= 64, i.Id);
            Assert.Equal(IdFromName(i.Name), i.Id);
        });
    }

    [Fact]
    public void Sets_GrowWithTheLevel()
    {
        foreach (var classId in Classes)
        {
            foreach (var slot in SetSlots)
            {
                var levels = SetLevels.Select(l => Values(SetPiece(classId, l, slot).Equipment!.Bonuses)).ToArray();
                for (var n = 1; n < levels.Length; n++)
                {
                    for (var k = 0; k < levels[n].Length; k++)
                    {
                        Assert.True(levels[n][k] >= levels[n - 1][k], $"{classId} {slot} nível {SetLevels[n]}, atributo {k}");
                    }

                    Assert.True(levels[n].Sum() > levels[n - 1].Sum(), $"{classId} {slot} nível {SetLevels[n]}");
                }
            }
        }
    }

    [Theory]
    [InlineData("espada-de-desbravador", "espada-da-vigilia")]
    [InlineData("escudo-de-tabuas", "escudo-da-vigilia")]
    [InlineData("arco-de-freixo", "arco-da-orla")]
    [InlineData("cajado-de-aprendiz", "cajado-da-brasa")]
    [InlineData("cetro-do-templo", "cetro-do-relicario")]
    [InlineData("escudo-de-tabuas", "escudo-do-relicario")]
    public void Weapons_LevelTenIsStrongerThanLevelOne(string levelOne, string levelTen)
    {
        var one = Item(levelOne).Equipment!;
        var ten = Item(levelTen).Equipment!;

        Assert.Equal(1, one.RequiredLevel);
        Assert.Equal(10, ten.RequiredLevel);
        Assert.Equal(one.Slot, ten.Slot);
        Assert.Equal(one.TwoHanded, ten.TwoHanded);
        Assert.True(Values(ten.Bonuses).Sum() > Values(one.Bonuses).Sum(), levelTen);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void Sets_FollowTheRoleOfEachClass(int level)
    {
        var totals = Classes.ToDictionary(c => c, c => SetTotal(c, level));

        void Leads(string classId, Func<ItemBonuses, int> stat, string name) =>
            Assert.All(
                Classes.Where(c => c != classId),
                other => Assert.True(stat(totals[classId]) > stat(totals[other]), $"nível {level}: {name} de {classId} contra {other}"));

        Leads("dk", b => b.MaxHp, "vida");
        Leads("dk", b => b.PhysicalDefense, "defesa física");
        Leads("arqueiro", b => b.PhysicalAttack, "ataque físico");
        Leads("mago", b => b.MagicAttack, "ataque mágico");
        Leads("mago", b => b.MaxMp, "mana");
        Leads("healer", b => b.MagicDefense, "defesa mágica");
    }

    [Fact]
    public void Sets_UseCataloguedPiecesOfTheSlotKind()
    {
        Assert.All(Expected, i =>
        {
            var visual = Assert.IsType<ItemVisual>(i.Equipment!.Visual);
            Assert.True(LpcPieces.TryGet(visual.Piece, out var piece), $"{i.Id}: {visual.Piece}");
            Assert.Equal(LpcPieces.KindFor(i.Equipment.Slot), piece.Kind);
        });
    }

    [Theory]
    [InlineData("dk", new[] { "espada-de-desbravador", "escudo-de-tabuas" })]
    [InlineData("arqueiro", new[] { "arco-de-freixo" })]
    [InlineData("mago", new[] { "cajado-de-aprendiz" })]
    [InlineData("healer", new[] { "cetro-do-templo", "escudo-de-tabuas" })]
    public void Classes_StartWithTheWeaponAndTheLevelOneSet(string classId, string[] hands)
    {
        Assert.True(TestGameData.Real.TryGetClass(classId, out var cls));
        string[] expected = [.. hands, .. SetSlots.Select(s => SetPiece(classId, 1, s).Id)];

        Assert.Equal(expected, cls.StartingEquipment!);
    }

    /// <summary>Nome em minúsculas, sem acento, com <c>ç</c> virando <c>c</c> e espaço virando hífen.</summary>
    private static string IdFromName(string name)
    {
        var builder = new StringBuilder();
        foreach (var ch in name.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(ch == ' ' ? '-' : ch);
            }
        }

        return builder.ToString();
    }
}
