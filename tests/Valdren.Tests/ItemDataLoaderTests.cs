using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Carga de <c>data/items.json</c> pelo <see cref="GameDataLoader"/>: um
/// equipamento e um item de missão válidos e cada recusa do formato, com a
/// mensagem exata.
/// </summary>
public class ItemDataLoaderTests
{
    private static readonly (string Field, string Value)[] EquipmentFields =
    [
        ("id", "\"espada-x\""),
        ("name", "\"Espada X\""),
        ("type", "\"equipamento\""),
        ("stackable", "false"),
        ("maxStack", "1"),
        ("slot", "\"mao_principal\""),
        ("allowedClasses", "[\"dk\", \"healer\"]"),
        ("requiredLevel", "3"),
        ("twoHanded", "false"),
        ("bonuses", "{ \"physicalAttack\": 4, \"maxHp\": -2 }"),
    ];

    private static readonly (string Field, string Value)[] QuestFields =
    [
        ("id", "\"pedra-x\""),
        ("name", "\"Pedra X\""),
        ("type", "\"missao\""),
        ("stackable", "true"),
        ("maxStack", "10"),
    ];

    /// <summary>Um elemento com os campos dados, trocando ou tirando campos. Os valores são o JSON cru.</summary>
    private static string Element(
        (string Field, string Value)[] fields, string? omit, params (string Field, string Value)[] overrides)
    {
        var values = fields
            .Where(f => f.Field != omit)
            .Select(f => overrides.FirstOrDefault(x => x.Field == f.Field) is { Field: not null } hit ? hit : f)
            .Concat(overrides.Where(o => !fields.Any(f => f.Field == o.Field)))
            .Select(f => $"\"{f.Field}\": {f.Value}");
        return $"{{ {string.Join(", ", values)} }}";
    }

    private static readonly (string Field, string Value)[] ConsumableFields =
    [
        ("id", "\"pocao-x\""),
        ("name", "\"Poção X\""),
        ("type", "\"consumivel\""),
        ("stackable", "true"),
        ("maxStack", "20"),
        ("restoreHp", "30"),
        ("restoreMp", "10"),
        ("cooldownMs", "5000"),
    ];

    private static string Consumable(string? omit = null, params (string Field, string Value)[] overrides) =>
        ItemsJson(Element(ConsumableFields, omit, overrides));

    private static string ItemsJson(params string[] elements) =>
        $$"""{ "provisorio": true, "items": [ {{string.Join(", ", elements)}} ] }""";

    private static string Equipment(string? omit = null, params (string Field, string Value)[] overrides) =>
        ItemsJson(Element(EquipmentFields, omit, overrides));

    private static string Quest(string? omit = null, params (string Field, string Value)[] overrides) =>
        ItemsJson(Element(QuestFields, omit, overrides));

    private static GameDataLoadResult Load(string itemsJson)
    {
        var files = TestSkills.Files(File.ReadAllText(Path.Combine(TestGameData.DataDir, "skills.json")));
        files["items.json"] = itemsJson;

        // As classes reais citam os itens reais no startingEquipment; com os
        // itens de teste no lugar, o campo sai para não gerar referência quebrada.
        files["classes.json"] = TestGameData.ClassesWithoutStartingEquipment(files["classes.json"]);

        // Pelo mesmo motivo, as missões reais de coleta (que citam os itens
        // reais de missão) saem, com as escolhas de diálogo delas. A ferro-e-pedra
        // (que também dá itens reais de recompensa) é de coleta e sai aqui; as
        // outras principais do ato 1 não citam item.
        TestGameData.RemoveQuestsWithObjectives(files, "coletar");

        // Desde a #233, a chegada e os coelhos dão tônicos reais de recompensa;
        // os itens de recompensa saem de todas as missões que ficam.
        files["quests.json"] = WithoutRewardItems(files["quests.json"]);

        // Desde a #239, os monstros dos pontos de caça têm drops com tônicos reais; a tabela de loot sai de todos os monstros.
        files["monsters.json"] = WithoutMonsterDrops(files["monsters.json"]);
        return GameDataLoader.Load(files);
    }

    /// <summary>O texto de <c>quests.json</c> sem o <c>rewards.items</c> de nenhuma missão.</summary>
    private static string WithoutRewardItems(string questsJson)
    {
        var root = System.Text.Json.Nodes.JsonNode.Parse(questsJson)!.AsObject();
        foreach (var quest in root["quests"]!.AsArray())
        {
            if (quest!["rewards"] is System.Text.Json.Nodes.JsonObject rewards)
            {
                rewards.Remove("items");
            }
        }

        return root.ToJsonString();
    }

    /// <summary>O texto de <c>monsters.json</c> sem o <c>drops</c> de nenhum monstro.</summary>
    private static string WithoutMonsterDrops(string monstersJson)
    {
        var root = System.Text.Json.Nodes.JsonNode.Parse(monstersJson)!.AsObject();
        foreach (var monster in root["monsters"]!.AsArray())
        {
            if (monster is System.Text.Json.Nodes.JsonObject obj)
            {
                obj.Remove("drops");
            }
        }

        return root.ToJsonString();
    }

    private static string[] Messages(GameDataLoadResult result) => result.Errors.Select(e => e.ToString()).ToArray();

    private static string SingleError(GameDataLoadResult result)
    {
        Assert.False(result.Success);
        return Assert.Single(Messages(result));
    }

    // Carga

    [Fact]
    public void ValidItems_Load()
    {
        var result = Load(ItemsJson(Element(EquipmentFields, null), Element(QuestFields, null)));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.Equal(
            [
                new ItemData(
                    "espada-x",
                    "Espada X",
                    ItemType.Equipment,
                    false,
                    1,
                    new EquipmentData(EquipmentSlot.MainHand, ["dk", "healer"], 3, false, new ItemBonuses(MaxHp: -2, PhysicalAttack: 4))),
                new ItemData("pedra-x", "Pedra X", ItemType.Quest, true, 10),
            ],
            result.Data.Items);
        Assert.True(result.Data.TryGetItem("pedra-x", out var stone));
        Assert.Null(stone.Equipment);
        Assert.False(result.Data.TryGetItem("Pedra-x", out _));
    }

    [Fact]
    public void EmptyBonuses_AreAcceptedAsZero()
    {
        var result = Load(Equipment(null, ("bonuses", "{}")));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.Equal(new ItemBonuses(), Assert.Single(result.Data.Items).Equipment!.Bonuses);
    }

    [Theory]
    [InlineData("mao_principal", EquipmentSlot.MainHand)]
    [InlineData("mao_secundaria", EquipmentSlot.OffHand)]
    [InlineData("elmo", EquipmentSlot.Helmet)]
    [InlineData("torso", EquipmentSlot.Chest)]
    [InlineData("perna", EquipmentSlot.Legs)]
    [InlineData("luva", EquipmentSlot.Gloves)]
    [InlineData("bota", EquipmentSlot.Boots)]
    [InlineData("capa", EquipmentSlot.Cloak)]
    public void EverySlot_Loads(string name, EquipmentSlot slot)
    {
        var result = Load(Equipment(null, ("slot", $"\"{name}\"")));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.Equal(slot, Assert.Single(result.Data.Items).Equipment!.Slot);
    }

    [Fact]
    public void TwoHandedMainHand_Loads()
    {
        var result = Load(Equipment(null, ("twoHanded", "true")));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.True(Assert.Single(result.Data.Items).Equipment!.TwoHanded);
    }

    [Fact]
    public void ItemsSpec_HasTheFields()
    {
        Assert.Equal(
            [
                "name", "type", "stackable", "maxStack", "slot", "allowedClasses", "requiredLevel", "twoHanded", "bonuses", "visual",
                "restoreHp", "restoreMp", "cooldownMs",
            ],
            GameDataLoader.ItemsSpec.Fields.Select(f => f.Name));
        Assert.Equal("items.json", GameDataLoader.ItemsSpec.FileName);
    }

    [Fact]
    public void EquipmentData_EqualityComparesTheClassList()
    {
        var a = new EquipmentData(EquipmentSlot.Chest, new List<string> { "dk", "mago" }, 1, false, new ItemBonuses());
        var b = new EquipmentData(EquipmentSlot.Chest, new[] { "dk", "mago" }, 1, false, new ItemBonuses());
        var c = new EquipmentData(EquipmentSlot.Chest, new[] { "mago", "dk" }, 1, false, new ItemBonuses());

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, c);
    }

    // Campos comuns

    [Theory]
    [InlineData("name")]
    [InlineData("type")]
    [InlineData("stackable")]
    [InlineData("maxStack")]
    public void MissingCommonField_IsRefused(string field)
    {
        Assert.Equal($"items.json: pedra-x: {field}: campo obrigatório ausente", SingleError(Load(Quest(omit: field))));
    }

    [Theory]
    [InlineData("type", "\"arma\"", "valor 'arma' não é equipamento, missao, consumivel nem moeda")]
    [InlineData("stackable", "\"sim\"", "esperado booleano (true ou false), veio texto")]
    [InlineData("stackable", "1", "esperado booleano (true ou false), veio número")]
    [InlineData("maxStack", "0", "0 é menor que o mínimo 1")]
    [InlineData("name", "\"\"", "texto vazio")]
    public void InvalidCommonField_IsRefused(string field, string value, string message)
    {
        Assert.Equal($"items.json: pedra-x: {field}: {message}", SingleError(Load(Quest(null, (field, value)))));
    }

    [Fact]
    public void UnknownField_IsRefused()
    {
        Assert.Equal("items.json: pedra-x: icone: campo desconhecido", SingleError(Load(Quest(null, ("icone", "\"x\"")))));
    }

    // Pilha

    [Fact]
    public void NotStackableWithMaxStackAboveOne_IsRefused()
    {
        Assert.Equal(
            "items.json: pedra-x: maxStack: item que não empilha precisa de maxStack 1, veio 5",
            SingleError(Load(Quest(null, ("stackable", "false"), ("maxStack", "5")))));
    }

    [Fact]
    public void StackableWithMaxStackOne_IsRefused()
    {
        Assert.Equal(
            "items.json: pedra-x: maxStack: item que empilha precisa de maxStack pelo menos 2, veio 1",
            SingleError(Load(Quest(null, ("maxStack", "1")))));
    }

    [Fact]
    public void StackableEquipment_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: stackable: equipamento não empilha",
            SingleError(Load(Equipment(null, ("stackable", "true"), ("maxStack", "5")))));
    }

    // Campos de equipamento

    [Theory]
    [InlineData("slot", "\"torso\"", "só equipamento tem espaço")]
    [InlineData("allowedClasses", "[\"dk\"]", "só equipamento tem classes permitidas")]
    [InlineData("requiredLevel", "1", "só equipamento tem nível exigido")]
    [InlineData("twoHanded", "false", "só equipamento tem duas mãos")]
    [InlineData("bonuses", "{}", "só equipamento tem bônus")]
    public void EquipmentFieldInQuestItem_IsRefused(string field, string value, string message)
    {
        Assert.Equal(
            $"items.json: carta-x: {field}: {message}",
            SingleError(Load(Quest(null, ("id", "\"carta-x\""), ("stackable", "false"), ("maxStack", "1"), (field, value)))));
    }

    [Theory]
    [InlineData("slot")]
    [InlineData("allowedClasses")]
    [InlineData("requiredLevel")]
    [InlineData("twoHanded")]
    [InlineData("bonuses")]
    public void MissingEquipmentField_IsRefused(string field)
    {
        Assert.Equal(
            $"items.json: espada-x: {field}: campo obrigatório ausente em equipamento",
            SingleError(Load(Equipment(omit: field))));
    }

    [Fact]
    public void TwoHandedOutsideMainHand_IsRefused()
    {
        Assert.Equal(
            "items.json: escudo-x: twoHanded: só a mão principal pode ser de duas mãos, veio mao_secundaria",
            SingleError(Load(Equipment(null, ("id", "\"escudo-x\""), ("slot", "\"mao_secundaria\""), ("twoHanded", "true")))));
    }

    [Theory]
    [InlineData("31", "31 é maior que o máximo 30")]
    [InlineData("0", "0 é menor que o mínimo 1")]
    [InlineData("\"1\"", "esperado número inteiro, veio texto")]
    public void InvalidRequiredLevel_IsRefused(string value, string message)
    {
        Assert.Equal(
            $"items.json: espada-x: requiredLevel: {message}",
            SingleError(Load(Equipment(null, ("requiredLevel", value)))));
    }

    [Theory]
    [InlineData("\"escudo\"", "valor 'escudo' não é mao_principal, mao_secundaria, elmo, torso, perna, luva, bota nem capa")]
    [InlineData("3", "esperado texto, veio número")]
    public void InvalidSlot_IsRefused(string value, string message)
    {
        Assert.Equal($"items.json: espada-x: slot: {message}", SingleError(Load(Equipment(null, ("slot", value)))));
    }

    [Fact]
    public void TwoHandedNotBoolean_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: twoHanded: esperado booleano (true ou false), veio null",
            SingleError(Load(Equipment(null, ("twoHanded", "null")))));
    }

    // Classes permitidas

    [Fact]
    public void AllowedClassThatDoesNotExist_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: allowedClasses[1]: id 'guerreiro' não existe em classes.json",
            SingleError(Load(Equipment(null, ("allowedClasses", "[\"dk\", \"guerreiro\"]")))));
    }

    [Fact]
    public void AllowedClassWithOtherCase_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: allowedClasses[0]: id 'DK' não existe em classes.json",
            SingleError(Load(Equipment(null, ("allowedClasses", "[\"DK\"]")))));
    }

    [Fact]
    public void EmptyAllowedClasses_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: allowedClasses: lista vazia",
            SingleError(Load(Equipment(null, ("allowedClasses", "[]")))));
    }

    [Fact]
    public void RepeatedAllowedClass_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: allowedClasses[2]: id 'dk' repetido",
            SingleError(Load(Equipment(null, ("allowedClasses", "[\"dk\", \"mago\", \"dk\"]")))));
    }

    [Theory]
    [InlineData("\"dk\"", "allowedClasses", "esperado lista de ids, veio texto")]
    [InlineData("[\"dk\", 3]", "allowedClasses[1]", "esperado texto, veio número")]
    [InlineData("[\"\"]", "allowedClasses[0]", "texto vazio")]
    public void MalformedAllowedClasses_IsRefused(string value, string field, string message)
    {
        Assert.Equal(
            $"items.json: espada-x: {field}: {message}",
            SingleError(Load(Equipment(null, ("allowedClasses", value)))));
    }

    // Bônus

    [Fact]
    public void UnknownBonus_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: bonuses.sorte: campo desconhecido",
            SingleError(Load(Equipment(null, ("bonuses", "{ \"sorte\": 2 }")))));
    }

    [Fact]
    public void ZeroBonus_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: bonuses.physicalAttack: 0 não muda o atributo",
            SingleError(Load(Equipment(null, ("bonuses", "{ \"physicalAttack\": 0 }")))));
    }

    [Theory]
    [InlineData("\"x\"", "esperado número inteiro, veio texto")]
    [InlineData("1.5", "esperado número inteiro, veio 1.5")]
    public void NotIntegerBonus_IsRefused(string value, string message)
    {
        Assert.Equal(
            $"items.json: espada-x: bonuses.maxHp: {message}",
            SingleError(Load(Equipment(null, ("bonuses", $"{{ \"maxHp\": {value} }}")))));
    }

    [Fact]
    public void RepeatedBonus_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: bonuses.maxHp: campo repetido",
            SingleError(Load(Equipment(null, ("bonuses", "{ \"maxHp\": 1, \"maxHp\": 2 }")))));
    }

    [Fact]
    public void BonusesNotObject_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: bonuses: esperado objeto, veio lista",
            SingleError(Load(Equipment(null, ("bonuses", "[]")))));
    }

    // Visual

    [Fact]
    public void Visual_Loads()
    {
        var result = Load(Equipment(null, ("visual", "{ \"piece\": \"weapon/sword/arming\", \"modulate\": \"#A07848\" }")));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.Equal(
            new ItemVisual("weapon/sword/arming", "#A07848"),
            Assert.Single(result.Data.Items).Equipment!.Visual);
    }

    [Fact]
    public void VisualWithoutModulate_Loads()
    {
        var result = Load(Equipment(null, ("visual", "{ \"piece\": \"weapon/magic/simple\" }")));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.Equal(new ItemVisual("weapon/magic/simple", null), Assert.Single(result.Data.Items).Equipment!.Visual);
    }

    [Fact]
    public void MissingVisual_LoadsAsNull()
    {
        var result = Load(Equipment());

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.Null(Assert.Single(result.Data.Items).Equipment!.Visual);
    }

    [Theory]
    [InlineData("elmo", "hat/helmet/kettle/adult")]
    [InlineData("luva", "arms/hands/gloves/male")]
    [InlineData("capa", "cape/solid")]
    [InlineData("mao_secundaria", "shield/crusader")]
    public void VisualOfTheSlotKind_Loads(string slot, string piece)
    {
        var result = Load(Equipment(null, ("slot", $"\"{slot}\""), ("visual", $"{{ \"piece\": \"{piece}\" }}")));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
    }

    // Consumível (#233)

    [Fact]
    public void ValidConsumable_Loads()
    {
        var result = Load(Consumable());

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.Equal(
            new ItemData("pocao-x", "Poção X", ItemType.Consumable, true, 20, null, new ConsumableData(30, 10, 5000)),
            Assert.Single(result.Data.Items));
    }

    [Theory]
    [InlineData("0", "10")]
    [InlineData("30", "0")]
    public void ConsumableThatRestoresOnlyOne_Loads(string hp, string mp)
    {
        var result = Load(Consumable(null, ("restoreHp", hp), ("restoreMp", mp), ("cooldownMs", "0")));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
    }

    [Theory]
    [InlineData("restoreHp")]
    [InlineData("restoreMp")]
    [InlineData("cooldownMs")]
    public void MissingConsumableField_IsRefused(string field)
    {
        Assert.Equal(
            $"items.json: pocao-x: {field}: campo obrigatório ausente em consumível",
            SingleError(Load(Consumable(omit: field))));
    }

    [Fact]
    public void ConsumableThatRestoresNothing_IsRefused()
    {
        Assert.Equal(
            "items.json: pocao-x: restoreHp: restoreHp + restoreMp precisa ser pelo menos 1, veio 0",
            SingleError(Load(Consumable(null, ("restoreHp", "0"), ("restoreMp", "0")))));
    }

    [Theory]
    [InlineData("restoreHp", "-1", "-1 é menor que o mínimo 0")]
    [InlineData("cooldownMs", "-5", "-5 é menor que o mínimo 0")]
    public void NegativeConsumableField_IsRefused(string field, string value, string message)
    {
        Assert.Equal($"items.json: pocao-x: {field}: {message}", SingleError(Load(Consumable(null, (field, value)))));
    }

    [Theory]
    [InlineData("restoreHp", "só consumível restaura vida")]
    [InlineData("restoreMp", "só consumível restaura mana")]
    [InlineData("cooldownMs", "só consumível tem recarga")]
    public void ConsumableFieldInQuestItem_IsRefused(string field, string message)
    {
        Assert.Equal(
            $"items.json: pedra-x: {field}: {message}",
            SingleError(Load(Quest(null, (field, "1")))));
    }

    [Fact]
    public void ConsumableFieldInEquipment_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: restoreHp: só consumível restaura vida",
            SingleError(Load(Equipment(null, ("restoreHp", "5")))));
    }

    [Fact]
    public void EquipmentFieldInConsumable_IsRefused()
    {
        Assert.Equal(
            "items.json: pocao-x: slot: só equipamento tem espaço",
            SingleError(Load(Consumable(null, ("slot", "\"torso\"")))));
    }

    // Moeda (#237)

    private static string Currency(params (string Field, string Value)[] overrides) =>
        ItemsJson(Element(
            [("id", "\"moeda-x\""), ("name", "\"Moeda X\""), ("type", "\"moeda\""), ("stackable", "true"), ("maxStack", "1000000000")],
            null,
            overrides));

    [Fact]
    public void Currency_Loads()
    {
        var result = Load(Currency());

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.True(result.Data!.TryGetItem("moeda-x", out var item));
        Assert.Equal(new ItemData("moeda-x", "Moeda X", ItemType.Currency, true, 1_000_000_000), item);
        Assert.Equal("moeda", GameDataLoader.ItemTypeNames[(int)ItemType.Currency]);
    }

    [Theory]
    [InlineData("slot", "\"torso\"", "só equipamento tem espaço")]
    [InlineData("bonuses", "{}", "só equipamento tem bônus")]
    [InlineData("visual", "{ \"piece\": \"cape/solid\" }", "só equipamento tem visual")]
    [InlineData("restoreHp", "1", "só consumível restaura vida")]
    [InlineData("cooldownMs", "1", "só consumível tem recarga")]
    public void EquipmentAndConsumableFieldsInCurrency_AreRefused(string field, string value, string message)
    {
        Assert.Equal($"items.json: moeda-x: {field}: {message}", SingleError(Load(Currency((field, value)))));
    }

    [Fact]
    public void VisualInQuestItem_IsRefused()
    {
        Assert.Equal(
            "items.json: carta-x: visual: só equipamento tem visual",
            SingleError(Load(Quest(
                null,
                ("id", "\"carta-x\""),
                ("stackable", "false"),
                ("maxStack", "1"),
                ("visual", "{ \"piece\": \"cape/solid\" }")))));
    }

    [Fact]
    public void VisualNotObject_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: visual: esperado objeto, veio lista",
            SingleError(Load(Equipment(null, ("visual", "[]")))));
    }

    [Fact]
    public void VisualWithoutPiece_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: visual.piece: campo obrigatório ausente",
            SingleError(Load(Equipment(null, ("visual", "{ \"modulate\": \"#ffffff\" }")))));
    }

    [Theory]
    [InlineData("\"x/y\"", "peça 'x/y' não existe no catálogo")]
    [InlineData("\"Weapon/sword/arming\"", "peça 'Weapon/sword/arming' não existe no catálogo")]
    [InlineData("\"cape/solid\"", "peça 'cape/solid' é de capa, o item é de mao_principal")]
    [InlineData("\"shield/crusader\"", "peça 'shield/crusader' é de escudo, o item é de mao_principal")]
    [InlineData("\"aparencia/corpo/male/light\"", "peça 'aparencia/corpo/male/light' é de corpo, o item é de mao_principal")]
    [InlineData("3", "esperado texto, veio número")]
    [InlineData("\"\"", "texto vazio")]
    public void InvalidVisualPiece_IsRefused(string value, string message)
    {
        Assert.Equal(
            $"items.json: espada-x: visual.piece: {message}",
            SingleError(Load(Equipment(null, ("visual", $"{{ \"piece\": {value} }}")))));
    }

    [Fact]
    public void WeaponPieceInTheTorso_IsRefused()
    {
        Assert.Equal(
            "items.json: gibao-x: visual.piece: peça 'weapon/sword/arming' é de arma, o item é de torso",
            SingleError(Load(Equipment(
                null, ("id", "\"gibao-x\""), ("slot", "\"torso\""), ("visual", "{ \"piece\": \"weapon/sword/arming\" }")))));
    }

    [Theory]
    [InlineData("\"azul\"", "'azul'")]
    [InlineData("\"#12345\"", "'#12345'")]
    [InlineData("\"#1234567\"", "'#1234567'")]
    [InlineData("\"12345678\"", "'12345678'")]
    [InlineData("\"#gg0000\"", "'#gg0000'")]
    [InlineData("255", "número")]
    public void InvalidVisualModulate_IsRefused(string value, string came)
    {
        Assert.Equal(
            $"items.json: espada-x: visual.modulate: esperado cor #RRGGBB, veio {came}",
            SingleError(Load(Equipment(
                null, ("visual", $"{{ \"piece\": \"weapon/sword/arming\", \"modulate\": {value} }}")))));
    }

    [Fact]
    public void UnknownVisualField_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: visual.cor: campo desconhecido",
            SingleError(Load(Equipment(null, ("visual", "{ \"piece\": \"weapon/sword/arming\", \"cor\": \"#ffffff\" }")))));
    }

    [Fact]
    public void RepeatedVisualField_IsRefused()
    {
        Assert.Equal(
            "items.json: espada-x: visual.piece: campo repetido",
            SingleError(Load(Equipment(
                null, ("visual", "{ \"piece\": \"weapon/sword/arming\", \"piece\": \"weapon/magic/simple\" }")))));
    }

    [Fact]
    public void EquipmentData_EqualityComparesTheVisual()
    {
        var a = new EquipmentData(EquipmentSlot.Cloak, ["dk"], 1, false, new ItemBonuses(), new ItemVisual("cape/solid", "#5a6a48"));
        var b = new EquipmentData(EquipmentSlot.Cloak, ["dk"], 1, false, new ItemBonuses(), new ItemVisual("cape/solid", "#5a6a48"));
        var c = new EquipmentData(EquipmentSlot.Cloak, ["dk"], 1, false, new ItemBonuses(), new ItemVisual("cape/solid"));
        var d = new EquipmentData(EquipmentSlot.Cloak, ["dk"], 1, false, new ItemBonuses());

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, c);
        Assert.NotEqual(a, d);
    }

    [Fact]
    public void SeveralProblems_AreAllReported()
    {
        var result = Load(ItemsJson(
            Element(EquipmentFields, "slot", ("bonuses", "{ \"sorte\": 1 }")),
            Element(QuestFields, null, ("maxStack", "1"))));

        Assert.Equal(
            [
                "items.json: espada-x: slot: campo obrigatório ausente em equipamento",
                "items.json: espada-x: bonuses.sorte: campo desconhecido",
                "items.json: pedra-x: maxStack: item que empilha precisa de maxStack pelo menos 2, veio 1",
            ],
            Messages(result));
    }
}
