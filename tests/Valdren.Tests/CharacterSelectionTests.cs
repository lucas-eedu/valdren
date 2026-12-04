using Valdren.Shared;
using Valdren.Shared.Appearance;
using Valdren.Shared.Interface;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// Regras puras da tela de seleção de personagem: vagas
/// (<see cref="CharacterSlots"/>), seleção inicial
/// (<see cref="CharacterSelection"/>), confirmação de apagar
/// (<see cref="DeleteConfirmation"/>), chave do último personagem
/// (<see cref="LastCharacterKey"/>) e selo da classe (<see cref="ClassBadges"/>).
/// </summary>
public class CharacterSelectionTests
{
    private static CharacterSummary Summary(string name, string classId = "dk") =>
        new(name, classId, 1, "vila-de-tharn", [], CharacterLookDefaults.Look);

    // ---- CharacterSlots ----

    [Fact]
    public void Slots_EmptyAccount_GivesOnlyFreeSlots()
    {
        var slots = CharacterSlots.Build([], CharacterNameRules.MaxCharactersPerAccount);

        Assert.Equal(4, slots.Count);
        Assert.All(slots, slot => Assert.True(slot.IsEmpty));
    }

    [Fact]
    public void Slots_NullList_GivesOnlyFreeSlots()
    {
        var slots = CharacterSlots.Build(null, 4);

        Assert.Equal(4, slots.Count);
        Assert.All(slots, slot => Assert.Null(slot.Character));
    }

    [Fact]
    public void Slots_KeepOrderAndFillWithFreeSlots()
    {
        var slots = CharacterSlots.Build([Summary("Ana"), Summary("Bia")], 4);

        Assert.Equal(4, slots.Count);
        Assert.Equal("Ana", slots[0].Character!.Name);
        Assert.Equal("Bia", slots[1].Character!.Name);
        Assert.True(slots[2].IsEmpty);
        Assert.True(slots[3].IsEmpty);
    }

    [Fact]
    public void Slots_IgnoreNullCharacters()
    {
        var slots = CharacterSlots.Build([null, Summary("Ana"), null], 4);

        Assert.Equal(4, slots.Count);
        Assert.Equal("Ana", slots[0].Character!.Name);
        Assert.Equal(3, slots.Count(slot => slot.IsEmpty));
    }

    [Fact]
    public void Slots_FullAccount_HasNoFreeSlot()
    {
        var slots = CharacterSlots.Build([Summary("Ana"), Summary("Bia"), Summary("Caio"), Summary("Davi")], 4);

        Assert.Equal(4, slots.Count);
        Assert.All(slots, slot => Assert.False(slot.IsEmpty));
    }

    [Fact]
    public void Slots_MoreThanCapacity_KeepsEveryCharacter()
    {
        var slots = CharacterSlots.Build(
            [Summary("Ana"), Summary("Bia"), Summary("Caio"), Summary("Davi"), Summary("Eva")], 4);

        Assert.Equal(5, slots.Count);
        Assert.Equal("Eva", slots[4].Character!.Name);
    }

    // ---- CharacterSelection ----

    [Fact]
    public void Initial_EmptyList_IsMinusOne()
    {
        Assert.Equal(-1, CharacterSelection.InitialIndex([], "Ana", "Bia"));
        Assert.Equal(-1, CharacterSelection.InitialIndex(null, null, null));
    }

    [Fact]
    public void Initial_RequestedWinsOverLastUsed()
    {
        var list = new CharacterSummary?[] { Summary("Ana"), Summary("Bia"), Summary("Caio") };

        Assert.Equal(2, CharacterSelection.InitialIndex(list, "Caio", "Bia"));
    }

    [Fact]
    public void Initial_WithoutRequested_UsesLastUsed()
    {
        var list = new CharacterSummary?[] { Summary("Ana"), Summary("Bia") };

        Assert.Equal(1, CharacterSelection.InitialIndex(list, null, "Bia"));
        Assert.Equal(1, CharacterSelection.InitialIndex(list, "Sumido", "Bia"));
    }

    [Fact]
    public void Initial_NeitherInList_IsFirst()
    {
        var list = new CharacterSummary?[] { Summary("Ana"), Summary("Bia") };

        Assert.Equal(0, CharacterSelection.InitialIndex(list, "Sumido", "Outro"));
        Assert.Equal(0, CharacterSelection.InitialIndex(list, null, null));
        Assert.Equal(0, CharacterSelection.InitialIndex(list, string.Empty, string.Empty));
    }

    [Fact]
    public void Initial_IgnoresCase()
    {
        var list = new CharacterSummary?[] { Summary("Ana"), Summary("Bia") };

        Assert.Equal(1, CharacterSelection.InitialIndex(list, "BIA", null));
        Assert.Equal(1, CharacterSelection.InitialIndex(list, null, "bia"));
    }

    // ---- DeleteConfirmation ----

    [Theory]
    [InlineData("Ana", "Ana")]
    [InlineData("Ana", "ANA")]
    [InlineData("Ana", "ana")]
    public void Delete_SameNameIgnoringCase_Matches(string name, string typed)
    {
        Assert.True(DeleteConfirmation.Matches(name, typed));
    }

    [Theory]
    [InlineData("Ana", "An")]
    [InlineData("Ana", "Anaa")]
    [InlineData("Ana", " Ana")]
    [InlineData("Ana", "")]
    [InlineData("Ana", null)]
    [InlineData("", "")]
    [InlineData(null, "Ana")]
    public void Delete_DifferentOrEmpty_DoesNotMatch(string? name, string? typed)
    {
        Assert.False(DeleteConfirmation.Matches(name, typed));
    }

    // ---- LastCharacterKey ----

    [Fact]
    public void Key_JoinsHostPortAndUser()
    {
        Assert.Equal("127_0_0_1_7700_lucas", LastCharacterKey.For("127.0.0.1", 7700, "Lucas"));
    }

    [Fact]
    public void Key_IgnoresCaseOfHostAndUser()
    {
        Assert.Equal(
            LastCharacterKey.For("Servidor.Exemplo", 7700, "lucas"),
            LastCharacterKey.For("servidor.exemplo", 7700, "LUCAS"));
    }

    [Fact]
    public void Key_DiffersByPortAndHost()
    {
        var baseKey = LastCharacterKey.For("127.0.0.1", 7700, "Lucas");

        Assert.NotEqual(baseKey, LastCharacterKey.For("127.0.0.1", 7701, "Lucas"));
        Assert.NotEqual(baseKey, LastCharacterKey.For("127.0.0.2", 7700, "Lucas"));
    }

    [Fact]
    public void Key_OnlyUsesSafeCharacters()
    {
        var key = LastCharacterKey.For("::1 [v6]", 7700, "user_1");

        Assert.NotNull(key);
        Assert.All(key!, c => Assert.True(c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_', key));
    }

    [Theory]
    [InlineData("", "Lucas")]
    [InlineData("   ", "Lucas")]
    [InlineData(null, "Lucas")]
    [InlineData("127.0.0.1", "")]
    [InlineData("127.0.0.1", "ab")]
    [InlineData("127.0.0.1", "com espaço")]
    [InlineData("127.0.0.1", null)]
    public void Key_EmptyHostOrInvalidUser_IsNull(string? host, string? username)
    {
        Assert.Null(LastCharacterKey.For(host, 7700, username));
    }

    // ---- ClassBadges ----

    [Fact]
    public void Badges_HaveTheProvisionalValues()
    {
        Assert.Equal(new ClassBadge("DK", "#8B2E2E"), ClassBadges.For("dk"));
        Assert.Equal(new ClassBadge("AR", "#3E7A3A"), ClassBadges.For("arqueiro"));
        Assert.Equal(new ClassBadge("MA", "#3A4E9A"), ClassBadges.For("mago"));
        Assert.Equal(new ClassBadge("HE", "#C8A260"), ClassBadges.For("healer"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("paladino")]
    [InlineData("DK")]
    public void Badges_UnknownClass_FallsBackToGrey(string? classId)
    {
        Assert.Equal(new ClassBadge("?", "#9A9A9A"), ClassBadges.For(classId));
        Assert.False(ClassBadges.HasBadge(classId));
    }

    [Fact]
    public void Badges_EveryClassInData_HasItsOwnBadge()
    {
        var classes = TestGameData.Real.Classes;
        Assert.NotEmpty(classes);

        var abbreviations = new HashSet<string>(StringComparer.Ordinal);
        foreach (var info in classes)
        {
            Assert.True(ClassBadges.HasBadge(info.Id), info.Id);
            Assert.NotEqual(ClassBadges.Unknown, ClassBadges.For(info.Id));
            Assert.True(abbreviations.Add(ClassBadges.For(info.Id).Abbreviation), info.Id);
        }
    }
}
