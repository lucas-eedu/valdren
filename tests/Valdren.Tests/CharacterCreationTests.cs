using Valdren.Shared;
using Valdren.Shared.Appearance;
using Valdren.Shared.Data;
using Valdren.Shared.Interface;
using Valdren.Shared.Messages;
using Valdren.Shared.Stats;

namespace Valdren.Tests;

/// <summary>
/// Funções puras da tela de criação de personagem: o painel da classe, o set
/// inicial no boneco, a escolha da aparência, o giro do boneco e o retorno
/// ao vivo do nome.
/// </summary>
public class CharacterCreationTests
{
    private static GameData Data => TestGameData.Real;

    public static TheoryData<string> ClassIds()
    {
        var data = new TheoryData<string>();
        foreach (var classData in TestGameData.Real.Classes)
        {
            data.Add(classData.Id);
        }

        return data;
    }

    private static ClassData Class(string id)
    {
        Assert.True(Data.TryGetClass(id, out var classData));
        return classData;
    }

    // --- dados reais ---

    [Fact]
    public void RealClasses_AreTheFourOfTheBase()
    {
        Assert.Equal(["dk", "arqueiro", "mago", "healer"], Data.Classes.Select(c => c.Id));
    }

    [Theory]
    [MemberData(nameof(ClassIds))]
    public void RealClass_HasDescriptionAndStartingSkill(string classId)
    {
        var overview = ClassOverview.For(Class(classId), Data);

        Assert.False(string.IsNullOrWhiteSpace(Class(classId).Description));
        Assert.Equal(Class(classId).Description, overview.Description);
        Assert.NotEmpty(overview.StartingSkills);
    }

    // --- ClassOverview ---

    [Theory]
    [MemberData(nameof(ClassIds))]
    public void ClassOverview_StatsMatchLevel1(string classId)
    {
        var classData = Class(classId);
        var level1 = classData.Level1;

        var overview = ClassOverview.For(classData, Data);

        Assert.Equal(classData.Name, overview.Name);
        Assert.Equal(classData.Role, overview.Role);
        Assert.Equal(classData.Weapon, overview.Weapon);
        Assert.Equal(
            [
                new ClassStatLine("Vida", level1.MaxHp.ToString()),
                new ClassStatLine("Mana", level1.MaxMp.ToString()),
                new ClassStatLine("Ataque físico", level1.PhysicalAttack.ToString()),
                new ClassStatLine("Ataque mágico", level1.MagicAttack.ToString()),
                new ClassStatLine("Defesa física", level1.PhysicalDefense.ToString()),
                new ClassStatLine("Defesa mágica", level1.MagicDefense.ToString()),
                new ClassStatLine("Alcance do ataque", ClassOverview.RangeText(level1.AttackRangeTiles)),
                new ClassStatLine("Ataque a cada", ClassOverview.IntervalText(level1.AttackIntervalMs)),
            ],
            overview.Stats);
    }

    [Fact]
    public void ClassOverview_DkNumbers_AreFormatted()
    {
        var overview = ClassOverview.For(Class("dk"), Data);

        Assert.Equal("120", overview.Stats[0].Value);
        Assert.Equal("3 tiles", overview.Stats[6].Value);
        Assert.Equal("1,5 s", overview.Stats[7].Value);
    }

    [Theory]
    [InlineData(1500, "1,5 s")]
    [InlineData(1200, "1,2 s")]
    [InlineData(2000, "2 s")]
    [InlineData(1250, "1,25 s")]
    [InlineData(100, "0,1 s")]
    public void ClassOverview_IntervalText_UsesSecondsWithComma(int milliseconds, string expected)
    {
        Assert.Equal(expected, ClassOverview.IntervalText(milliseconds));
    }

    [Theory]
    [InlineData(1, "1 tile")]
    [InlineData(6, "6 tiles")]
    public void ClassOverview_RangeText_InTiles(int tiles, string expected)
    {
        Assert.Equal(expected, ClassOverview.RangeText(tiles));
    }

    [Theory]
    [MemberData(nameof(ClassIds))]
    public void ClassOverview_StartingSkills_AreTheLevel1SkillsOfTheClass(string classId)
    {
        var expected = Data.Skills
            .Where(s => s.ClassId == classId && s.RequiredLevel == 1)
            .Select(s => new ClassSkillLine(s.Name, s.Description));

        Assert.Equal(expected, ClassOverview.For(Class(classId), Data).StartingSkills);
    }

    [Fact]
    public void ClassOverview_WithoutDescription_IsEmptyText()
    {
        var stats = new CharacterStats(1, 1, 0, 0, 0, 0, 1000, 1, 0, 0);
        var classData = new ClassData("dk", "DK", "Tanque", "Espada", stats, stats);

        Assert.Equal(string.Empty, ClassOverview.For(classData, Data).Description);
    }

    // --- StartingAppearance ---

    [Theory]
    [InlineData("dk", "espada-de-desbravador", "escudo-de-tabuas")]
    [InlineData("arqueiro", "arco-de-freixo", "")]
    [InlineData("mago", "cajado-de-aprendiz", "")]
    [InlineData("healer", "cetro-do-templo", "escudo-de-tabuas")]
    public void StartingAppearance_PutsWeaponAndShieldInTheHands(string classId, string mainHand, string offHand)
    {
        var slots = StartingAppearance.Slots(Class(classId), Data);

        Assert.Equal(8, slots.Length);
        Assert.Equal(mainHand, slots[(int)EquipmentSlot.MainHand]);
        Assert.Equal(offHand, slots[(int)EquipmentSlot.OffHand]);
    }

    [Theory]
    [MemberData(nameof(ClassIds))]
    public void StartingAppearance_EachItemGoesToItsSlot(string classId)
    {
        var slots = StartingAppearance.Slots(Class(classId), Data);

        for (var i = 0; i < slots.Length; i++)
        {
            if (slots[i].Length == 0)
            {
                continue;
            }

            Assert.True(Data.TryGetItem(slots[i], out var item));
            Assert.Equal((EquipmentSlot)i, item.Equipment!.Slot);
        }
    }

    [Fact]
    public void StartingAppearance_ClassWithoutSet_IsEmpty()
    {
        var stats = new CharacterStats(1, 1, 0, 0, 0, 0, 1000, 1, 0, 0);
        var classData = new ClassData("dk", "DK", "Tanque", "Espada", stats, stats);

        Assert.Equal(Enumerable.Repeat(string.Empty, 8), StartingAppearance.Slots(classData, Data));
    }

    [Fact]
    public void StartingAppearance_UnknownItem_IsIgnored()
    {
        var stats = new CharacterStats(1, 1, 0, 0, 0, 0, 1000, 1, 0, 0);
        var classData = new ClassData(
            "dk", "DK", "Tanque", "Espada", stats, stats, StartingEquipment: ["nao-existe", "espada-de-desbravador"]);

        var slots = StartingAppearance.Slots(classData, Data);

        Assert.Equal("espada-de-desbravador", slots[(int)EquipmentSlot.MainHand]);
        Assert.Equal(7, slots.Count(s => s.Length == 0));
    }

    // --- LookPicker ---

    [Fact]
    public void LookPicker_Options_AreInFileOrder()
    {
        Assert.Equal(
            Data.Appearance.Where(a => a.Option == AppearanceOption.SkinTone).Select(a => a.Id),
            LookPicker.Options(Data, AppearanceOption.SkinTone).Select(a => a.Id));
    }

    [Theory]
    [InlineData(AppearanceOption.Gender)]
    [InlineData(AppearanceOption.SkinTone)]
    [InlineData(AppearanceOption.Hairstyle)]
    [InlineData(AppearanceOption.HairColor)]
    public void LookPicker_Step_WrapsBothWaysAndChangesOnlyThatOption(AppearanceOption option)
    {
        var options = LookPicker.Options(Data, option);
        var first = LookPicker.With(CharacterLookDefaults.Look, option, options[0].Id);
        var last = LookPicker.With(CharacterLookDefaults.Look, option, options[^1].Id);

        var back = LookPicker.Step(first, option, -1, Data);
        var forward = LookPicker.Step(last, option, 1, Data);

        Assert.Equal(options[^1].Id, CharacterLooks.IdOf(back, option));
        Assert.Equal(options[0].Id, CharacterLooks.IdOf(forward, option));
        foreach (var other in CharacterLooks.Options.Where(o => o != option))
        {
            Assert.Equal(CharacterLooks.IdOf(first, other), CharacterLooks.IdOf(back, other));
            Assert.Equal(CharacterLooks.IdOf(last, other), CharacterLooks.IdOf(forward, other));
        }
    }

    [Fact]
    public void LookPicker_Step_GoesThroughEveryOptionAndBack()
    {
        var options = LookPicker.Options(Data, AppearanceOption.Hairstyle);
        var look = CharacterLookDefaults.Look;
        var seen = new List<string>();
        for (var i = 0; i < options.Count; i++)
        {
            seen.Add(look.HairstyleId);
            look = LookPicker.Step(look, AppearanceOption.Hairstyle, 1, Data);
        }

        Assert.Equal(CharacterLookDefaults.Look, look);
        Assert.Equal(options.Select(o => o.Id).Order(), seen.Order());
    }

    [Fact]
    public void LookPicker_Step_UnknownCurrentId_StartsFromTheFirst()
    {
        var look = CharacterLookDefaults.Look with { HairColorId = "nao-existe" };

        var stepped = LookPicker.Step(look, AppearanceOption.HairColor, 1, Data);

        Assert.Equal(LookPicker.Options(Data, AppearanceOption.HairColor)[0].Id, stepped.HairColorId);
    }

    [Fact]
    public void LookPicker_NameOf_UsesDisplayNameOrId()
    {
        Assert.Equal("Masculino", LookPicker.NameOf(CharacterLookDefaults.Look, AppearanceOption.Gender, Data));
        Assert.Equal("Castanho", LookPicker.NameOf(CharacterLookDefaults.Look, AppearanceOption.HairColor, Data));

        var unknown = CharacterLookDefaults.Look with { SkinToneId = "pele-azul" };
        Assert.Equal("pele-azul", LookPicker.NameOf(unknown, AppearanceOption.SkinTone, Data));
    }

    [Fact]
    public void LookPicker_Randomize_IsAlwaysValidAndVaries()
    {
        var looks = new HashSet<CharacterLook>();
        for (var seed = 0; seed < 50; seed++)
        {
            var look = LookPicker.Randomize(Data, new Random(seed));
            Assert.True(CharacterLooks.IsValid(look, Data));
            looks.Add(look);
        }

        Assert.True(looks.Count >= 2);
    }

    [Fact]
    public void LookPicker_Randomize_SameSeed_SameLook()
    {
        Assert.Equal(LookPicker.Randomize(Data, new Random(7)), LookPicker.Randomize(Data, new Random(7)));
    }

    // --- PreviewFacing ---

    [Theory]
    [InlineData(SpriteFacing.Down, 1, SpriteFacing.Right)]
    [InlineData(SpriteFacing.Right, 1, SpriteFacing.Up)]
    [InlineData(SpriteFacing.Up, 1, SpriteFacing.Left)]
    [InlineData(SpriteFacing.Left, 1, SpriteFacing.Down)]
    [InlineData(SpriteFacing.Down, -1, SpriteFacing.Left)]
    [InlineData(SpriteFacing.Left, -1, SpriteFacing.Up)]
    [InlineData(SpriteFacing.Up, -1, SpriteFacing.Right)]
    [InlineData(SpriteFacing.Right, -1, SpriteFacing.Down)]
    [InlineData(SpriteFacing.Down, 4, SpriteFacing.Down)]
    [InlineData(SpriteFacing.Right, -4, SpriteFacing.Right)]
    [InlineData(SpriteFacing.Down, 0, SpriteFacing.Down)]
    [InlineData(SpriteFacing.Down, -5, SpriteFacing.Left)]
    [InlineData(SpriteFacing.Down, -1001, SpriteFacing.Left)]
    [InlineData(SpriteFacing.Down, int.MinValue, SpriteFacing.Down)]
    [InlineData(SpriteFacing.Down, int.MaxValue, SpriteFacing.Left)]
    public void PreviewFacing_Rotate_CyclesThroughTheFourDirections(SpriteFacing start, int steps, SpriteFacing expected)
    {
        Assert.Equal(expected, PreviewFacing.Rotate(start, steps));
    }

    [Theory]
    [InlineData(0f, 0)]
    [InlineData(31.9f, 0)]
    [InlineData(-31.9f, 0)]
    [InlineData(32f, 1)]
    [InlineData(-32f, -1)]
    [InlineData(70f, 2)]
    [InlineData(-100f, -3)]
    public void PreviewFacing_DragSteps_OneStepPerThreshold(float pixels, int expected)
    {
        Assert.Equal(expected, PreviewFacing.DragSteps(pixels, 32f));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void PreviewFacing_DragSteps_ThresholdMustBePositive(float threshold)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PreviewFacing.DragSteps(10f, threshold));
    }

    // --- CharacterNameFeedback ---

    [Theory]
    [InlineData("", NameFeedback.Empty)]
    [InlineData("   ", NameFeedback.Empty)]
    [InlineData(null, NameFeedback.Empty)]
    [InlineData("Ab", NameFeedback.TooShort)]
    [InlineData("Abc", NameFeedback.Valid)]
    [InlineData("  Abc  ", NameFeedback.Valid)]
    [InlineData("Abcdefghijklmnop", NameFeedback.Valid)]
    [InlineData("Abcdefghijklmnopq", NameFeedback.TooLong)]
    [InlineData("João", NameFeedback.InvalidCharacters)]
    [InlineData("Jo ao", NameFeedback.InvalidCharacters)]
    [InlineData("Jo-ao", NameFeedback.InvalidCharacters)]
    [InlineData("12345", NameFeedback.Valid)]
    public void CharacterNameFeedback_For_ClassifiesTheName(string? text, NameFeedback expected)
    {
        Assert.Equal(expected, CharacterNameFeedback.For(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Ab")]
    [InlineData("Abc")]
    [InlineData("Abcdefghijklmnop")]
    [InlineData("Abcdefghijklmnopq")]
    [InlineData("Lúcia")]
    [InlineData("Jo ao")]
    [InlineData("Jo-ao")]
    [InlineData("123")]
    [InlineData("  Abc ")]
    [InlineData("Ab_c")]
    [InlineData("Ç")]
    public void CharacterNameFeedback_ValidIfAndOnlyIfRulesAccept(string text)
    {
        Assert.Equal(
            CharacterNameRules.IsValid(text.Trim()),
            CharacterNameFeedback.For(text) == NameFeedback.Valid);
    }

    [Fact]
    public void CharacterNameFeedback_EveryCaseHasText()
    {
        foreach (var feedback in Enum.GetValues<NameFeedback>())
        {
            Assert.False(string.IsNullOrWhiteSpace(CharacterNameFeedback.Text(feedback)));
        }
    }
}
