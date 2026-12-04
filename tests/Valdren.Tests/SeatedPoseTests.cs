using Valdren.Shared.Appearance;
using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Pose sentada do dono da loja (#272): a folha <c>sit</c>, o quadro fixo, a
/// animação de repouso, quais peças têm a folha e quais camadas aparecem com
/// o boneco sentado.
/// </summary>
public class SeatedPoseTests
{
    /// <summary>As 21 roupas com <c>sit.png</c> (#258).</summary>
    private static readonly string[] ClothingWithSit =
    [
        "torso/armour/leather/male",
        "torso/armour/leather/female",
        "legs/pantaloons/male",
        "legs/pantaloons/thin",
        "feet/boots/basic/male",
        "feet/boots/basic/thin",
        "hat/helmet/kettle/adult",
        "arms/hands/gloves/male",
        "arms/hands/gloves/thin",
        "torso/chainmail/male",
        "torso/chainmail/female",
        "torso/armour/plate/male",
        "torso/armour/plate/female",
        "legs/armour/plate/male",
        "legs/armour/plate/thin",
        "feet/armour/plate/male",
        "feet/armour/plate/thin",
        "arms/armour/plate/male",
        "arms/armour/plate/thin",
        "hat/helmet/greathelm/male",
        "hat/helmet/greathelm/female",
    ];

    /// <summary>Peças dos monstros, que não têm <c>sit.png</c>.</summary>
    private static readonly string[] MonsterPieces =
    [
        "body/bodies/skeleton",
        "body/bodies/zombie",
        "head/heads/skeleton/adult",
        "head/heads/zombie/adult",
        "hat/cloth/bandana/adult",
        "hat/cloth/hood/adult",
        "torso/clothes/longsleeve/longsleeve/male",
    ];

    private static readonly LpcSheet Sit64 = new("x/sit.png", 64, 3, 4);

    // Folha e animação

    [Fact]
    public void SitSheet_HasThreeFramesAndFourRows()
    {
        Assert.Equal("sit", CharacterAnimations.SheetName(LpcAnimation.Sit));
        Assert.Equal(3, CharacterAnimations.StandardFrames(LpcAnimation.Sit));
        Assert.Equal(4, CharacterAnimations.StandardRows(LpcAnimation.Sit));
        Assert.Equal(LpcAnimation.Sit, CharacterAnimations.SheetFor(CharacterAnimation.Sit));
    }

    [Fact]
    public void All_KeepsTheSixSheets_WithoutSit()
    {
        Assert.Equal(6, CharacterAnimations.All.Count);
        Assert.DoesNotContain(LpcAnimation.Sit, CharacterAnimations.All);
    }

    [Fact]
    public void Sit_NeverFinishes()
    {
        Assert.False(CharacterAnimations.IsOneShot(CharacterAnimation.Sit));
        Assert.False(CharacterAnimations.IsAttack(CharacterAnimation.Sit));
        Assert.Null(CharacterAnimations.DurationMs(CharacterAnimation.Sit));
        Assert.False(CharacterAnimator.IsFinished(CharacterAnimation.Sit, 1_000_000));
    }

    [Theory]
    [InlineData(SpriteFacing.Up, 0)]
    [InlineData(SpriteFacing.Up, 500)]
    [InlineData(SpriteFacing.Up, 60_000)]
    [InlineData(SpriteFacing.Left, 0)]
    [InlineData(SpriteFacing.Left, 500)]
    [InlineData(SpriteFacing.Left, 60_000)]
    [InlineData(SpriteFacing.Down, 0)]
    [InlineData(SpriteFacing.Down, 500)]
    [InlineData(SpriteFacing.Down, 60_000)]
    [InlineData(SpriteFacing.Right, 0)]
    [InlineData(SpriteFacing.Right, 500)]
    [InlineData(SpriteFacing.Right, 60_000)]
    public void Sit_IsAFixedFrameInTheFacingRow(SpriteFacing facing, double elapsedMs)
    {
        var frame = CharacterAnimator.FrameFor(CharacterAnimation.Sit, facing, elapsedMs, Sit64);

        Assert.Equal(CharacterAnimations.SitFrame, frame.Column);
        Assert.Equal(0, frame.Column);
        Assert.Equal((int)facing, frame.Row);
        Assert.Equal(0, frame.SourceX);
        Assert.Equal((int)facing * 64, frame.SourceY);
        Assert.Equal(64, frame.Size);
    }

    [Theory]
    [InlineData(true, false, CharacterAnimation.Walk)]
    [InlineData(true, true, CharacterAnimation.Walk)]
    [InlineData(false, true, CharacterAnimation.Sit)]
    [InlineData(false, false, CharacterAnimation.Idle)]
    public void Resting_WalkBeatsSit_SitBeatsIdle(bool moving, bool seated, CharacterAnimation expected) =>
        Assert.Equal(expected, CharacterAnimations.Resting(moving, seated));

    // Catálogo

    [Fact]
    public void SitSheet_OnlyInTheAppearanceAndTheListedClothing()
    {
        var withSit = LpcPieces.All
            .Where(p => p.Layers.Any(l => l.SheetFor(LpcAnimation.Sit) is not null))
            .Select(p => p.Id)
            .ToHashSet(StringComparer.Ordinal);
        var appearance = LpcPieces.All
            .Where(p => p.Id.StartsWith(AppearancePaths.Root + "/", StringComparison.Ordinal))
            .Select(p => p.Id)
            .ToArray();

        Assert.Equal(52, appearance.Length);
        Assert.Equal(73, withSit.Count);
        Assert.True(withSit.SetEquals([.. appearance, .. ClothingWithSit]));
        Assert.DoesNotContain(
            LpcPieces.All,
            p => (p.Kind is LpcPieceKind.Cape or LpcPieceKind.Shield or LpcPieceKind.Weapon) && withSit.Contains(p.Id));
        Assert.All(MonsterPieces, id => Assert.DoesNotContain(id, withSit));
    }

    [Fact]
    public void EverySitSheet_IsTheStandardSheetOfThePiece()
    {
        var count = 0;
        foreach (var piece in LpcPieces.All)
        {
            foreach (var layer in piece.Layers)
            {
                if (layer.SheetFor(LpcAnimation.Sit) is not { } sheet)
                {
                    continue;
                }

                count++;
                Assert.Equal($"{piece.Id}/sit.png", sheet.Path);
                Assert.Equal(64, sheet.FrameSize);
                Assert.Equal(3, sheet.Frames);
                Assert.Equal(4, sheet.Rows);
            }
        }

        Assert.Equal(73, count);
    }

    // Camadas visíveis sentado

    /// <summary>Id real de <c>data/items.json</c> cujo <c>visual.piece</c> é a peça, no espaço dado.</summary>
    private static string ItemWithPiece(string piece, EquipmentSlot slot) =>
        TestGameData.Real.Items
            .First(i => i.Equipment is { Visual: { } visual } equipment
                && equipment.Slot == slot
                && visual.Piece == piece)
            .Id;

    private static string[] EquippedAppearance()
    {
        var ids = Enumerable.Repeat(string.Empty, CharacterLayers.SlotCount).ToArray();
        ids[(int)EquipmentSlot.Cloak] = ItemWithPiece("cape/solid", EquipmentSlot.Cloak);
        ids[(int)EquipmentSlot.OffHand] = ItemWithPiece("shield/crusader", EquipmentSlot.OffHand);
        ids[(int)EquipmentSlot.MainHand] = ItemWithPiece("weapon/sword/arming", EquipmentSlot.MainHand);
        ids[(int)EquipmentSlot.Chest] = ItemWithPiece("torso/armour/leather/male", EquipmentSlot.Chest);
        return ids;
    }

    [Fact]
    public void Seated_HidesCapeShieldAndWeapon_KeepsBodyHeadHairAndTorso()
    {
        var composition = CharacterLayers.Compose(EquippedAppearance(), TestGameData.Real);

        var seated = composition.Visible(SpriteFacing.Down, CharacterAnimation.Sit).Select(l => l.Slot).ToArray();
        Assert.Contains(LayerSlot.Body, seated);
        Assert.Contains(LayerSlot.Head, seated);
        Assert.Contains(LayerSlot.Hair, seated);
        Assert.Contains(LayerSlot.Torso, seated);
        Assert.DoesNotContain(LayerSlot.CapeBack, seated);
        Assert.DoesNotContain(LayerSlot.CapeFront, seated);
        Assert.DoesNotContain(LayerSlot.ShieldBack, seated);
        Assert.DoesNotContain(LayerSlot.ShieldFront, seated);
        Assert.DoesNotContain(LayerSlot.WeaponBack, seated);
        Assert.DoesNotContain(LayerSlot.WeaponFront, seated);

        var idle = composition.Visible(SpriteFacing.Down, CharacterAnimation.Idle).Select(l => l.Slot).ToArray();
        Assert.Contains(LayerSlot.CapeBack, idle);
        Assert.Contains(LayerSlot.CapeFront, idle);
        Assert.Contains(LayerSlot.ShieldBack, idle);
        Assert.Contains(LayerSlot.ShieldFront, idle);
    }

    [Fact]
    public void Visible_KeepsTheDrawingOrder()
    {
        var composition = CharacterLayers.Compose(EquippedAppearance(), TestGameData.Real);

        foreach (var facing in Enum.GetValues<SpriteFacing>())
        {
            var seated = composition.Visible(facing, CharacterAnimation.Sit);
            Assert.Equal(composition.For(facing).Where(l => seated.Contains(l)), seated);
        }
    }

    [Fact]
    public void Seated_FemaleBody_KeepsTheFemaleTorso()
    {
        var femaleId = TestGameData.Real.Appearance
            .Single(a => a.Option == AppearanceOption.Gender && a.Lpc == "female")
            .Id;
        var look = CharacterLookDefaults.Look with { GenderId = femaleId };

        var composition = CharacterLayers.Compose(EquippedAppearance(), look, TestGameData.Real);

        var torso = Assert.Single(
            composition.Visible(SpriteFacing.Down, CharacterAnimation.Sit), l => l.Slot == LayerSlot.Torso);
        Assert.Equal("torso/armour/leather/female", torso.PieceId);
        Assert.EndsWith("/female", torso.PieceId, StringComparison.Ordinal);
    }

    [Fact]
    public void SkeletonMonster_HasNothingToDrawSeated()
    {
        // Por isso o EntityAvatar.SetSeated só age em jogador: o monstro sumiria.
        var appearance = MonsterAppearance.Layered(
            "body/bodies/skeleton", "head/heads/skeleton/adult", [], CharacterAnimation.Slash);
        var composition = Assert.IsType<CharacterComposition>(MonsterLayers.Compose(appearance));

        Assert.Empty(composition.Visible(SpriteFacing.Down, CharacterAnimation.Sit));
        Assert.NotEmpty(composition.Visible(SpriteFacing.Down, CharacterAnimation.Idle));
    }
}
