using Valdren.Shared;

namespace Valdren.Tests;

public class CharacterClassInfoTests
{
    [Fact]
    public void EveryClass_HasNameRoleAndWeapon()
    {
        foreach (var classId in CharacterClasses.All)
        {
            Assert.True(CharacterClassInfo.TryGet(classId, out var info), $"Sem textos para {classId}.");
            Assert.False(string.IsNullOrWhiteSpace(info.DisplayName), $"Nome vazio para {classId}.");
            Assert.False(string.IsNullOrWhiteSpace(info.Role), $"Papel vazio para {classId}.");
            Assert.False(string.IsNullOrWhiteSpace(info.Weapon), $"Arma vazia para {classId}.");
            Assert.Equal(info.DisplayName, CharacterClassInfo.DisplayNameOf(classId));
        }
    }

    [Theory]
    [InlineData("assassino")]
    [InlineData("DK")]
    [InlineData("")]
    public void UnknownClass_ReturnsFalseAndOwnId(string classId)
    {
        Assert.False(CharacterClassInfo.TryGet(classId, out _));
        Assert.Equal(classId, CharacterClassInfo.DisplayNameOf(classId));
    }

    [Fact]
    public void NullClass_ReturnsFalse()
    {
        Assert.False(CharacterClassInfo.TryGet(null, out _));
    }
}
