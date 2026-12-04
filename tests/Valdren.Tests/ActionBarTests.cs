using Valdren.Shared.ActionBar;
using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Estado da barra de ação (<see cref="ActionBar"/>, #233) com os dados reais:
/// troca e movimento de espaços, conteúdo único, colocação no primeiro espaço
/// vazio, saneamento da carga e a barra padrão.
/// </summary>
public class ActionBarTests
{
    private static GameData Data => TestGameData.Real;

    // O DK aprendeu duas das três skills da classe; a pancada-de-escudo fica de fora.
    private static readonly HashSet<string> DkLearned =
        new(["talho-firme", "postura-de-muralha"], StringComparer.Ordinal);

    private static bool DkKnows(string id) => DkLearned.Contains(id);

    private static ActionBar DkBar() => ActionBar.DefaultFor(Data, "dk", DkLearned);

    // Básico

    [Fact]
    public void NewBar_Has24EmptySlots()
    {
        var bar = new ActionBar();

        Assert.Equal(24, ActionBar.SlotCount);
        Assert.Empty(bar.ToEntries());
        for (var i = 0; i < ActionBar.SlotCount; i++)
        {
            Assert.True(bar.SlotAt(i).IsEmpty);
            Assert.Equal(i, bar.SlotAt(i).Slot);
        }

        Assert.True(bar.SlotAt(-1).IsEmpty);
        Assert.True(bar.SlotAt(24).IsEmpty);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(23, true)]
    [InlineData(24, false)]
    public void IsValidSlot_Is0To23(int slot, bool expected)
    {
        Assert.Equal(expected, ActionBar.IsValidSlot(slot));
    }

    // TrySet

    [Fact]
    public void TrySet_LearnedSkillOfTheClass_Accepted()
    {
        var bar = new ActionBar();

        Assert.True(bar.TrySet(5, ActionBarSlotKind.Skill, "postura-de-muralha", true, Data, "dk", DkKnows, out var changed));

        Assert.Equal([5], changed);
        Assert.Equal(new ActionBarEntry(5, ActionBarSlotKind.Skill, "postura-de-muralha", true), bar.SlotAt(5));
    }

    [Theory]
    [InlineData("nao-existe")]
    [InlineData("seta-de-brasa")] // de outra classe
    [InlineData("pancada-de-escudo")] // da classe, não aprendida
    [InlineData("marca-da-fraqueza")] // de monstro
    public void TrySet_BadSkill_Refused_NothingChanges(string skillId)
    {
        var bar = DkBar();
        var before = bar.ToEntries();

        Assert.False(bar.TrySet(10, ActionBarSlotKind.Skill, skillId, false, Data, "dk", DkKnows, out var changed));

        Assert.Empty(changed);
        Assert.Equal(before, bar.ToEntries());
    }

    [Fact]
    public void TrySet_Consumable_Accepted_WithoutHavingIt()
    {
        var bar = new ActionBar();

        Assert.True(bar.TrySet(12, ActionBarSlotKind.Item, "tonico-de-cicatriz", false, Data, "dk", _ => false, out var changed));

        Assert.Equal([12], changed);
        Assert.Equal(ActionBarSlotKind.Item, bar.SlotAt(12).Kind);
    }

    [Theory]
    [InlineData("espada-de-desbravador")] // equipamento
    [InlineData("pedra-com-marca")] // item de missão
    [InlineData("nao-existe")]
    public void TrySet_ItemThatIsNotConsumable_Refused(string itemId)
    {
        var bar = new ActionBar();

        Assert.False(bar.TrySet(0, ActionBarSlotKind.Item, itemId, false, Data, "dk", DkKnows, out _));
        Assert.True(bar.SlotAt(0).IsEmpty);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(24)]
    public void TrySet_SlotOutOfRange_Refused(int slot)
    {
        var bar = new ActionBar();

        Assert.False(bar.TrySet(slot, ActionBarSlotKind.Item, "tonico-de-cicatriz", false, Data, "dk", DkKnows, out var changed));
        Assert.Empty(changed);
    }

    [Fact]
    public void TrySet_KindOutsideTheEnum_Refused()
    {
        var bar = new ActionBar();

        Assert.False(bar.TrySet(0, (ActionBarSlotKind)9, "talho-firme", false, Data, "dk", DkKnows, out _));
    }

    [Fact]
    public void TrySet_Empty_ClearsTheSlotAndTheAutoUse()
    {
        var bar = new ActionBar();
        bar.TrySet(3, ActionBarSlotKind.Item, "tonico-de-cicatriz", true, Data, "dk", DkKnows, out _);

        Assert.True(bar.TrySet(3, ActionBarSlotKind.Empty, "lixo", true, Data, "dk", DkKnows, out var changed));

        Assert.Equal([3], changed);
        Assert.Equal(ActionBarEntry.EmptyAt(3), bar.SlotAt(3));
    }

    [Fact]
    public void TrySet_SameSkillElsewhere_MovesIt_TheOtherSlotEmpties()
    {
        var bar = DkBar();
        Assert.Equal("talho-firme", bar.SlotAt(0).RefId);

        Assert.True(bar.TrySet(20, ActionBarSlotKind.Skill, "talho-firme", false, Data, "dk", DkKnows, out var changed));

        Assert.Equal([20, 0], changed);
        Assert.True(bar.SlotAt(0).IsEmpty);
        Assert.Equal("talho-firme", bar.SlotAt(20).RefId);
        Assert.Single(bar.ToEntries(), e => e.RefId == "talho-firme");
    }

    [Fact]
    public void TrySet_SameItemElsewhere_MovesIt()
    {
        var bar = new ActionBar();
        bar.TrySet(1, ActionBarSlotKind.Item, "tonico-de-cicatriz", true, Data, "dk", DkKnows, out _);

        Assert.True(bar.TrySet(2, ActionBarSlotKind.Item, "tonico-de-cicatriz", false, Data, "dk", DkKnows, out var changed));

        Assert.Equal([2, 1], changed);
        Assert.Single(bar.ToEntries());
        Assert.False(bar.SlotAt(2).AutoUse);
    }

    // TryMove

    [Fact]
    public void TryMove_SwapsTheContentsWithTheAutoUse()
    {
        var bar = DkBar();
        bar.TrySet(7, ActionBarSlotKind.Item, "infusao-de-vigilia", true, Data, "dk", DkKnows, out _);

        Assert.True(bar.TryMove(0, 7, out var changed));

        Assert.Equal([0, 7], changed);
        Assert.Equal(new ActionBarEntry(0, ActionBarSlotKind.Item, "infusao-de-vigilia", true), bar.SlotAt(0));
        Assert.Equal(new ActionBarEntry(7, ActionBarSlotKind.Skill, "talho-firme", false), bar.SlotAt(7));
    }

    [Fact]
    public void TryMove_ToAnEmptySlot_LeavesTheOriginEmpty()
    {
        var bar = DkBar();

        Assert.True(bar.TryMove(0, 23, out _));

        Assert.True(bar.SlotAt(0).IsEmpty);
        Assert.Equal("talho-firme", bar.SlotAt(23).RefId);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 3)]
    [InlineData(3, 24)]
    public void TryMove_Invalid_NothingChanges(int from, int to)
    {
        var bar = DkBar();
        var before = bar.ToEntries();

        Assert.False(bar.TryMove(from, to, out var changed));
        Assert.Empty(changed);
        Assert.Equal(before, bar.ToEntries());
    }

    // PlaceInFirstEmpty

    [Fact]
    public void PlaceInFirstEmpty_UsesTheLowestEmptySlot()
    {
        var bar = DkBar();
        bar.TryMove(1, 15, out _);

        Assert.True(bar.PlaceInFirstEmpty(ActionBarSlotKind.Skill, "pancada-de-escudo", out var slot));

        Assert.Equal(1, slot);
        Assert.Equal(new ActionBarEntry(1, ActionBarSlotKind.Skill, "pancada-de-escudo", false), bar.SlotAt(1));
    }

    [Fact]
    public void PlaceInFirstEmpty_AlreadyOnTheBar_DoesNothing()
    {
        var bar = DkBar();

        Assert.False(bar.PlaceInFirstEmpty(ActionBarSlotKind.Skill, "talho-firme", out var slot));
        Assert.Equal(-1, slot);
    }

    [Fact]
    public void PlaceInFirstEmpty_FullBar_DoesNothing()
    {
        var bar = new ActionBar();
        for (var i = 0; i < ActionBar.SlotCount; i++)
        {
            Assert.True(bar.PlaceInFirstEmpty(ActionBarSlotKind.Item, $"item-{i}", out _));
        }

        Assert.False(bar.PlaceInFirstEmpty(ActionBarSlotKind.Skill, "talho-firme", out var slot));
        Assert.Equal(-1, slot);
    }

    // FromEntries

    [Fact]
    public void FromEntries_Valid_KeepsEverythingInSlotOrder()
    {
        ActionBarEntry[] saved =
        [
            new(9, ActionBarSlotKind.Item, "tonico-de-cicatriz", true),
            new(0, ActionBarSlotKind.Skill, "talho-firme", false),
        ];

        var bar = ActionBar.FromEntries(saved, Data, "dk", DkKnows, out var discarded);

        Assert.Empty(discarded);
        Assert.Equal([saved[1], saved[0]], bar.ToEntries());
    }

    [Theory]
    [InlineData(24, ActionBarSlotKind.Skill, "talho-firme", ActionBarDiscardReason.SlotOutOfRange)]
    [InlineData(-1, ActionBarSlotKind.Skill, "talho-firme", ActionBarDiscardReason.SlotOutOfRange)]
    [InlineData(2, (ActionBarSlotKind)7, "talho-firme", ActionBarDiscardReason.InvalidKind)]
    [InlineData(2, ActionBarSlotKind.Empty, "", ActionBarDiscardReason.InvalidKind)]
    [InlineData(2, ActionBarSlotKind.Skill, "nao-existe", ActionBarDiscardReason.UnknownSkill)]
    [InlineData(2, ActionBarSlotKind.Skill, "seta-de-brasa", ActionBarDiscardReason.WrongClass)]
    [InlineData(2, ActionBarSlotKind.Skill, "pancada-de-escudo", ActionBarDiscardReason.NotLearned)]
    [InlineData(2, ActionBarSlotKind.Skill, "marca-da-fraqueza", ActionBarDiscardReason.WrongClass)]
    [InlineData(2, ActionBarSlotKind.Item, "nao-existe", ActionBarDiscardReason.UnknownItem)]
    [InlineData(2, ActionBarSlotKind.Item, "espada-de-desbravador", ActionBarDiscardReason.NotConsumable)]
    public void FromEntries_EachBadEntry_IsDiscardedWithTheReason(
        int slot, ActionBarSlotKind kind, string refId, ActionBarDiscardReason reason)
    {
        var bad = new ActionBarEntry(slot, kind, refId, false);
        var good = new ActionBarEntry(0, ActionBarSlotKind.Skill, "talho-firme", false);

        var bar = ActionBar.FromEntries([good, bad], Data, "dk", DkKnows, out var discarded);

        Assert.Equal(new ActionBarDiscard(bad, reason), Assert.Single(discarded));
        Assert.Equal([good], bar.ToEntries());
    }

    [Fact]
    public void FromEntries_RepeatedRef_KeepsTheLowestSlot()
    {
        var high = new ActionBarEntry(10, ActionBarSlotKind.Item, "tonico-de-cicatriz", false);
        var low = new ActionBarEntry(4, ActionBarSlotKind.Item, "tonico-de-cicatriz", true);

        var bar = ActionBar.FromEntries([high, low], Data, "dk", DkKnows, out var discarded);

        Assert.Equal(new ActionBarDiscard(high, ActionBarDiscardReason.DuplicateRef), Assert.Single(discarded));
        Assert.Equal([low], bar.ToEntries());
    }

    [Fact]
    public void FromEntries_RepeatedSlot_KeepsTheFirst()
    {
        var first = new ActionBarEntry(4, ActionBarSlotKind.Item, "tonico-de-cicatriz", false);
        var second = new ActionBarEntry(4, ActionBarSlotKind.Item, "infusao-de-vigilia", false);

        var bar = ActionBar.FromEntries([first, second], Data, "dk", DkKnows, out var discarded);

        Assert.Equal(new ActionBarDiscard(second, ActionBarDiscardReason.DuplicateSlot), Assert.Single(discarded));
        Assert.Equal([first], bar.ToEntries());
    }

    // DefaultFor (os testes de ordem da antiga SkillBarTests, sem o corte em 5)

    [Theory]
    [InlineData("dk", "talho-firme")]
    [InlineData("arqueiro", "flecha-certeira")]
    [InlineData("mago", "seta-de-brasa")]
    [InlineData("healer", "lampejo-do-cetro")]
    public void DefaultFor_PutsTheStartingSkillOfTheClassInSlot0(string classId, string startingSkill)
    {
        Assert.Equal(startingSkill, Data.StartingSkillOf(classId)!.Id);
        var everyOfTheClass = Data.Skills.Where(s => s.ClassId == classId).Select(s => s.Id).Reverse().ToArray();

        var bar = ActionBar.DefaultFor(Data, classId, everyOfTheClass);

        Assert.Equal(new ActionBarEntry(0, ActionBarSlotKind.Skill, startingSkill, false), bar.SlotAt(0));
        Assert.Equal(
            Data.InBarOrder(everyOfTheClass).Select(s => s.Id),
            bar.ToEntries().Select(e => e.RefId));
        Assert.Equal(Enumerable.Range(0, everyOfTheClass.Length), bar.ToEntries().Select(e => e.Slot));
    }

    [Fact]
    public void DefaultFor_StartingSkillsFirst_ThenRequiredLevel()
    {
        var bar = ActionBar.DefaultFor(Data, "dk", ["pancada-de-escudo", "talho-firme", "postura-de-muralha"]);

        Assert.Equal(["talho-firme", "postura-de-muralha", "pancada-de-escudo"], bar.ToEntries().Select(e => e.RefId));
    }

    [Fact]
    public void DefaultFor_HasNoCutAtFive_UpTo24()
    {
        // Barra de 24: as aprendidas entram todas (a antiga SkillBar cortava em 5).
        var dkSkills = Data.Skills.Where(s => s.ClassId == "dk").Select(s => s.Id).ToArray();

        Assert.Equal(dkSkills.Length, ActionBar.DefaultFor(Data, "dk", dkSkills).ToEntries().Length);
    }

    [Fact]
    public void DefaultFor_HealerStartingSkill_ComesBeforeTheHealOfTheSameLevel()
    {
        var bar = ActionBar.DefaultFor(Data, "healer", ["toque-de-alivio", "lampejo-do-cetro"]);

        Assert.Equal(["lampejo-do-cetro", "toque-de-alivio"], bar.ToEntries().Select(e => e.RefId));
    }

    [Fact]
    public void DefaultFor_SkipsUnknownIdsAndSkillsOfOtherClasses()
    {
        var bar = ActionBar.DefaultFor(Data, "dk", ["nao-existe", "seta-de-brasa", "talho-firme"]);

        Assert.Equal([new ActionBarEntry(0, ActionBarSlotKind.Skill, "talho-firme", false)], bar.ToEntries());
    }

    [Fact]
    public void ClassSkills_AreEveryOfTheClass_InRequiredLevelOrder()
    {
        var skills = Data.ClassSkills("dk");

        Assert.Equal(Data.Skills.Count(s => s.ClassId == "dk"), skills.Count);
        Assert.All(skills, s => Assert.Equal("dk", s.ClassId));
        Assert.Equal(skills.OrderBy(s => s.RequiredLevel).Select(s => s.Id), skills.Select(s => s.Id));
        Assert.Empty(Data.ClassSkills(null));
        Assert.Empty(Data.ClassSkills("guerreiro"));
    }
}
