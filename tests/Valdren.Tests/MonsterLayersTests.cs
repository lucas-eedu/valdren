using Valdren.Shared.Appearance;
using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Montagem do boneco em camadas dos monstros (<see cref="MonsterLayers.Compose"/>, #271):
/// corpo e cabeça do catálogo, peças na ordem do arquivo, sem cabelo, com
/// tipos repetidos, e reserva no círculo com corpo ou cabeça inválidos.
/// </summary>
public class MonsterLayersTests
{
    private static MonsterAppearance RaiderAppearance() => MonsterAppearance.Layered(
        "aparencia/corpo/male/light",
        "aparencia/cabeca/male/light",
        [
            new NpcAppearancePiece("feet/boots/basic/male", null),
            new NpcAppearancePiece("legs/pantaloons/male", null),
            new NpcAppearancePiece("torso/clothes/longsleeve/longsleeve/male", "#6a5a3a"),
            new NpcAppearancePiece("torso/armour/leather/male", null),
            new NpcAppearancePiece("hat/cloth/bandana/adult", "#8a2a2a"),
            new NpcAppearancePiece("weapon/sword/dagger", null),
        ],
        CharacterAnimation.Slash);

    [Fact]
    public void Raider_HasBodyHeadAndThePiecesInFileOrder_WithModulate()
    {
        var composition = Assert.IsType<CharacterComposition>(MonsterLayers.Compose(RaiderAppearance()));

        Assert.Equal(
            [
                "aparencia/corpo/male/light",
                "aparencia/cabeca/male/light",
                "feet/boots/basic/male",
                "legs/pantaloons/male",
                "torso/clothes/longsleeve/longsleeve/male",
                "torso/armour/leather/male",
                "hat/cloth/bandana/adult",
                "weapon/sword/dagger",
                "weapon/sword/dagger",
            ],
            composition.Layers.Select(l => l.PieceId));
        Assert.Equal("#6a5a3a", composition.Layers.Single(l => l.PieceId == "torso/clothes/longsleeve/longsleeve/male").Modulate);
        Assert.Equal("#8a2a2a", composition.Layers.Single(l => l.PieceId == "hat/cloth/bandana/adult").Modulate);
        Assert.Null(composition.Layers.Single(l => l.PieceId == "torso/armour/leather/male").Modulate);
        Assert.All(composition.Layers.Where(l => l.Slot is LayerSlot.Body or LayerSlot.Head), l => Assert.Null(l.Modulate));
    }

    [Fact]
    public void Composition_HasNoHair()
    {
        var composition = MonsterLayers.Compose(RaiderAppearance())!;

        Assert.DoesNotContain(composition.Layers, l => l.Slot == LayerSlot.Hair);
    }

    [Fact]
    public void TwoTorsoPieces_KeepTheFileOrderInEveryFacing()
    {
        var composition = MonsterLayers.Compose(RaiderAppearance())!;

        foreach (var facing in Enum.GetValues<SpriteFacing>())
        {
            var torsos = composition.For(facing).Where(l => l.Slot == LayerSlot.Torso).Select(l => l.PieceId);
            Assert.Equal(["torso/clothes/longsleeve/longsleeve/male", "torso/armour/leather/male"], torsos);
        }
    }

    [Fact]
    public void WeaponPiece_IsTheCompositionWeapon()
    {
        var composition = MonsterLayers.Compose(RaiderAppearance())!;

        Assert.Equal("weapon/sword/dagger", composition.Weapon?.Id);
        Assert.Equal(WeaponKind.Sword, composition.Weapon?.Weapon);
    }

    [Fact]
    public void WithoutWeapon_TheCompositionHasNoWeapon()
    {
        var appearance = MonsterAppearance.Layered(
            "body/bodies/zombie", "head/heads/zombie/adult", [new NpcAppearancePiece("legs/pantaloons/male", null)], CharacterAnimation.Slash);

        Assert.Null(MonsterLayers.Compose(appearance)!.Weapon);
    }

    [Fact]
    public void InvalidPieces_AreIgnored()
    {
        var appearance = MonsterAppearance.Layered(
            "body/bodies/skeleton",
            "head/heads/skeleton/adult",
            [
                new NpcAppearancePiece("torso/robe/purple", null),
                new NpcAppearancePiece("body/bodies/zombie", null),
                new NpcAppearancePiece("head/heads/zombie/adult", null),
                new NpcAppearancePiece("aparencia/cabelo/plain/black", null),
                null!,
                new NpcAppearancePiece("torso/chainmail/male", null),
            ],
            CharacterAnimation.Slash);

        var composition = MonsterLayers.Compose(appearance)!;

        Assert.Equal(
            ["body/bodies/skeleton", "head/heads/skeleton/adult", "torso/chainmail/male"],
            composition.Layers.Select(l => l.PieceId));
    }

    [Theory]
    [InlineData("body/bodies/troll", "head/heads/skeleton/adult")]
    [InlineData("head/heads/skeleton/adult", "head/heads/skeleton/adult")]
    [InlineData("body/bodies/skeleton", "head/heads/troll")]
    [InlineData("body/bodies/skeleton", "body/bodies/zombie")]
    public void InvalidBodyOrHead_GivesNull(string body, string head)
    {
        var appearance = MonsterAppearance.Layered(body, head, [], CharacterAnimation.Slash);

        Assert.Null(MonsterLayers.Compose(appearance));
    }

    [Fact]
    public void CreatureAppearance_GivesNull()
    {
        Assert.Null(MonsterLayers.Compose(MonsterAppearance.OfCreature(CreatureSheets.Rabbit)));
    }

    [Fact]
    public void Look_IsTheDefaultLook()
    {
        Assert.Equal(CharacterLookDefaults.Look, MonsterLayers.Compose(RaiderAppearance())!.Look);
    }
}
