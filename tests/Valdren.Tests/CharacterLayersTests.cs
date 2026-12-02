using Valdren.Shared.Appearance;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// Boneco em camadas sem Godot: montagem a partir da aparência, ordem das
/// camadas por direção, regra de direção, quadro por animação e animação de
/// ataque por arma.
/// </summary>
public class CharacterLayersTests
{
    /// <summary>Set do DK com escudo e capa, na ordem de <see cref="EquipmentSlot"/>.</summary>
    private static readonly string[] KnightAppearance =
    [
        "espada-de-desbravador",
        "escudo-de-tabuas",
        "",
        "gibao-de-tharn",
        "calcas-de-lavrador",
        "",
        "botas-de-couro-cru",
        "capa-de-viagem",
    ];

    private static readonly LpcSheet Walk64 = new("x/walk.png", 64, 9, 4);
    private static readonly LpcSheet Hurt64 = new("x/hurt.png", 64, 6, 1);
    private static readonly LpcSheet Slash64 = new("x/slash.png", 64, 6, 4);
    private static readonly LpcSheet Slash128 = new("x/attack_slash/fg.png", 128, 6, 4);

    private static string[] Empty() => [.. Enumerable.Repeat(string.Empty, 8)];

    private static GameData DataWith(params ItemData[] items) => new([], [], items: items);

    private static ItemData Equip(string id, EquipmentSlot slot, ItemVisual? visual) =>
        new(id, id, ItemType.Equipment, false, 1, new EquipmentData(slot, ["dk"], 1, false, new ItemBonuses(), visual));

    // Montagem

    [Theory]
    [InlineData(SpriteFacing.Up)]
    [InlineData(SpriteFacing.Left)]
    [InlineData(SpriteFacing.Down)]
    [InlineData(SpriteFacing.Right)]
    public void EmptyAppearance_DrawsOnlyTheBase(SpriteFacing facing)
    {
        var composition = CharacterLayers.Compose(Empty(), TestGameData.Real);

        Assert.Equal([LayerSlot.Body, LayerSlot.Head, LayerSlot.Hair], composition.For(facing).Select(l => l.Slot));
        Assert.Equal(
            [LpcPieces.DefaultBody, LpcPieces.DefaultHead, LpcPieces.DefaultHair],
            composition.For(facing).Select(l => l.PieceId));
        Assert.All(composition.Layers, l => Assert.Null(l.Modulate));
        Assert.Null(composition.Weapon);
    }

    [Theory]
    [InlineData(SpriteFacing.Up)]
    [InlineData(SpriteFacing.Left)]
    [InlineData(SpriteFacing.Down)]
    [InlineData(SpriteFacing.Right)]
    public void FullSet_IsDrawnBackToFront(SpriteFacing facing)
    {
        var composition = CharacterLayers.Compose(KnightAppearance, TestGameData.Real);

        Assert.Equal(
            [
                LayerSlot.CapeBack,
                LayerSlot.WeaponBack,
                LayerSlot.ShieldBack,
                LayerSlot.Body,
                LayerSlot.Legs,
                LayerSlot.Feet,
                LayerSlot.Torso,
                LayerSlot.Head,
                LayerSlot.Hair,
                LayerSlot.CapeFront,
                LayerSlot.ShieldFront,
                LayerSlot.WeaponFront,
            ],
            composition.For(facing).Select(l => l.Slot));
    }

    [Fact]
    public void BackParts_ComeBeforeTheBody_AndFrontPartsAfter()
    {
        var layers = CharacterLayers.Compose(KnightAppearance, TestGameData.Real).For(SpriteFacing.Down).ToList();
        var body = layers.FindIndex(l => l.Slot == LayerSlot.Body);

        foreach (var back in new[] { LayerSlot.CapeBack, LayerSlot.WeaponBack, LayerSlot.ShieldBack })
        {
            Assert.True(layers.FindIndex(l => l.Slot == back) < body, back.ToString());
        }

        foreach (var front in new[] { LayerSlot.CapeFront, LayerSlot.ShieldFront, LayerSlot.WeaponFront })
        {
            Assert.True(layers.FindIndex(l => l.Slot == front) > body, front.ToString());
        }
    }

    [Fact]
    public void LayerOrder_IsTheSameInTheFourDirections_WithEverySlotOnce()
    {
        var up = LayerOrder.For(SpriteFacing.Up);
        Assert.Equal(Enum.GetValues<LayerSlot>().Length, up.Distinct().Count());
        Assert.Equal(Enum.GetValues<LayerSlot>().Length, up.Count);
        foreach (var facing in Enum.GetValues<SpriteFacing>())
        {
            Assert.Equal(up, LayerOrder.For(facing));
        }

        Assert.True(LayerOrder.IndexOf(SpriteFacing.Down, LayerSlot.Legs) < LayerOrder.IndexOf(SpriteFacing.Down, LayerSlot.Feet));
    }

    [Fact]
    public void Modulate_ComesFromTheItemVisual()
    {
        var composition = CharacterLayers.Compose(KnightAppearance, TestGameData.Real);

        Assert.All(composition.Layers.Where(l => l.PieceId == "shield/crusader"), l => Assert.Equal("#a07848", l.Modulate));
        Assert.All(composition.Layers.Where(l => l.PieceId == "cape/solid"), l => Assert.Equal("#5a6a48", l.Modulate));
        Assert.All(composition.Layers.Where(l => l.PieceId == "weapon/sword/arming"), l => Assert.Null(l.Modulate));
        Assert.All(composition.Layers.Where(l => l.Slot is LayerSlot.Body or LayerSlot.Head or LayerSlot.Hair), l => Assert.Null(l.Modulate));
    }

    [Fact]
    public void SamePiece_CanHaveDifferentColors()
    {
        var staff = Empty();
        staff[0] = "cajado-de-aprendiz";
        var scepter = Empty();
        scepter[0] = "cetro-do-templo";

        var a = CharacterLayers.Compose(staff, TestGameData.Real);
        var b = CharacterLayers.Compose(scepter, TestGameData.Real);

        Assert.Same(a.Weapon, b.Weapon);
        Assert.All(a.Layers.Where(l => l.PieceId == "weapon/magic/simple"), l => Assert.Null(l.Modulate));
        Assert.All(b.Layers.Where(l => l.PieceId == "weapon/magic/simple"), l => Assert.Equal("#e0c070", l.Modulate));
    }

    [Fact]
    public void UnknownIdQuestItemAndItemWithoutVisual_DrawNothing()
    {
        var data = DataWith(
            Equip("espada-sem-visual", EquipmentSlot.MainHand, null),
            new ItemData("carta", "Carta", ItemType.Quest, false, 1));
        string[] ids = ["espada-sem-visual", "carta", "nao-existe", "", "", "", "", ""];

        var composition = CharacterLayers.Compose(ids, data);

        Assert.Equal(3, composition.Layers.Count);
        Assert.Null(composition.Weapon);
    }

    [Fact]
    public void PieceOfAnotherKind_IsNotDrawnInTheSlot()
    {
        var data = DataWith(Equip("capa-na-mao", EquipmentSlot.MainHand, new ItemVisual("cape/solid")));
        string[] ids = ["capa-na-mao", "", "", "", "", "", "", ""];

        Assert.Equal(3, CharacterLayers.Compose(ids, data).Layers.Count);
    }

    [Fact]
    public void ItemInTheWrongPosition_IsNotDrawnThere()
    {
        // O escudo no espaço da mão principal não é arma: não desenha.
        string[] ids = ["escudo-de-tabuas", "", "", "", "", "", "", ""];

        Assert.Equal(3, CharacterLayers.Compose(ids, TestGameData.Real).Layers.Count);
    }

    [Fact]
    public void ShortLongOrMissingList_DoesNotThrow()
    {
        Assert.Equal(3, CharacterLayers.Compose(null, TestGameData.Real).Layers.Count);
        Assert.Equal(3, CharacterLayers.Compose([], TestGameData.Real).Layers.Count);
        Assert.Equal(3, CharacterLayers.Compose(Empty(), null).Layers.Count);

        var shortList = CharacterLayers.Compose(["espada-de-desbravador"], TestGameData.Real);
        Assert.Equal("weapon/sword/arming", shortList.Weapon?.Id);

        var longList = CharacterLayers.Compose([.. KnightAppearance, "gibao-de-tharn", "capa-de-viagem"], TestGameData.Real);
        Assert.Equal(
            CharacterLayers.Compose(KnightAppearance, TestGameData.Real).Layers.Select(l => l.Slot),
            longList.Layers.Select(l => l.Slot));
    }

    [Fact]
    public void Bow_HasTheArrowInFront()
    {
        string[] ids = ["arco-de-freixo", "", "", "", "", "", "", ""];
        var layers = CharacterLayers.Compose(ids, TestGameData.Real).For(SpriteFacing.Right);

        Assert.Equal(
            [LayerSlot.WeaponBack, LayerSlot.Body, LayerSlot.Head, LayerSlot.Hair, LayerSlot.WeaponFront, LayerSlot.WeaponFront],
            layers.Select(l => l.Slot));
        Assert.Null(layers[0].Layer.SheetFor(LpcAnimation.Walk));
        Assert.NotNull(layers[0].Layer.SheetFor(LpcAnimation.Shoot));
    }

    // Direção

    [Theory]
    [InlineData(Direction.North, SpriteFacing.Up)]
    [InlineData(Direction.South, SpriteFacing.Down)]
    [InlineData(Direction.East, SpriteFacing.Right)]
    [InlineData(Direction.West, SpriteFacing.Left)]
    [InlineData(Direction.NorthEast, SpriteFacing.Right)]
    [InlineData(Direction.SouthEast, SpriteFacing.Right)]
    [InlineData(Direction.NorthWest, SpriteFacing.Left)]
    [InlineData(Direction.SouthWest, SpriteFacing.Left)]
    public void EightDirections_MapToFour_DiagonalGoesHorizontal(Direction direction, SpriteFacing expected)
    {
        Assert.Equal(expected, SpriteFacingRules.FromDirection(direction, SpriteFacing.Up));
    }

    [Theory]
    [InlineData(SpriteFacing.Up)]
    [InlineData(SpriteFacing.Right)]
    public void NoDirectionOrZeroDelta_KeepsTheCurrentFacing(SpriteFacing current)
    {
        Assert.Equal(current, SpriteFacingRules.FromDirection(Direction.None, current));
        Assert.Equal(current, SpriteFacingRules.FromDelta(0, 0, current));
    }

    [Theory]
    [InlineData(3, 1, SpriteFacing.Right)]
    [InlineData(-3, 2, SpriteFacing.Left)]
    [InlineData(2, -2, SpriteFacing.Right)]
    [InlineData(-2, -2, SpriteFacing.Left)]
    [InlineData(1, -3, SpriteFacing.Up)]
    [InlineData(-1, 5, SpriteFacing.Down)]
    [InlineData(0, 1, SpriteFacing.Down)]
    [InlineData(0.5, -0.25, SpriteFacing.Right)]
    public void Delta_PicksTheFacing(double dx, double dy, SpriteFacing expected)
    {
        Assert.Equal(expected, SpriteFacingRules.FromDelta(dx, dy, SpriteFacing.Down));
    }

    // Quadro

    [Theory]
    [InlineData(SpriteFacing.Up, 0)]
    [InlineData(SpriteFacing.Left, 1)]
    [InlineData(SpriteFacing.Down, 2)]
    [InlineData(SpriteFacing.Right, 3)]
    public void Idle_IsFrameZeroOfWalk_InTheRowOfTheFacing(SpriteFacing facing, int row)
    {
        foreach (var elapsed in new[] { 0.0, 150.0, 5000.0 })
        {
            Assert.Equal(
                new AnimationFrame(0, row, 0, row * 64, 64, 0),
                CharacterAnimator.FrameFor(CharacterAnimation.Idle, facing, elapsed, Walk64));
        }
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(99, 1)]
    [InlineData(100, 2)]
    [InlineData(799, 8)]
    [InlineData(800, 1)]
    [InlineData(1650, 1 + 16 % 8)]
    [InlineData(-50, 1)]
    public void Walk_LoopsFramesOneToEight(double elapsed, int column)
    {
        var frame = CharacterAnimator.FrameFor(CharacterAnimation.Walk, SpriteFacing.Left, elapsed, Walk64);

        Assert.Equal(column, frame.Column);
        Assert.Equal(1, frame.Row);
        Assert.Equal(column * 64, frame.SourceX);
    }

    [Theory]
    [InlineData(SpriteFacing.Up)]
    [InlineData(SpriteFacing.Down)]
    [InlineData(SpriteFacing.Right)]
    public void Hurt_AlwaysUsesRowZero_AndOnlyTheFirstFrames(SpriteFacing facing)
    {
        Assert.Equal(new AnimationFrame(0, 0, 0, 0, 64, 0), CharacterAnimator.FrameFor(CharacterAnimation.Hurt, facing, 0, Hurt64));
        Assert.Equal(1, CharacterAnimator.FrameFor(CharacterAnimation.Hurt, facing, 100, Hurt64).Column);
        Assert.Equal(1, CharacterAnimator.FrameFor(CharacterAnimation.Hurt, facing, 900, Hurt64).Column);
        Assert.Equal(0, CharacterAnimator.FrameFor(CharacterAnimation.Hurt, facing, 900, Hurt64).Row);
    }

    [Fact]
    public void Die_PlaysTheWholeHurt_AndStopsOnTheLastFrame()
    {
        Assert.Equal(3, CharacterAnimator.FrameFor(CharacterAnimation.Die, SpriteFacing.Left, 350, Hurt64).Column);
        Assert.Equal(5, CharacterAnimator.FrameFor(CharacterAnimation.Die, SpriteFacing.Left, 60_000, Hurt64).Column);
        Assert.Equal(0, CharacterAnimator.FrameFor(CharacterAnimation.Die, SpriteFacing.Left, 60_000, Hurt64).Row);
    }

    [Fact]
    public void Attack_PlaysOnce_AndStopsOnTheLastFrame()
    {
        Assert.Equal(0, CharacterAnimator.FrameFor(CharacterAnimation.Slash, SpriteFacing.Down, 69, Slash64).Column);
        Assert.Equal(1, CharacterAnimator.FrameFor(CharacterAnimation.Slash, SpriteFacing.Down, 70, Slash64).Column);
        Assert.Equal(5, CharacterAnimator.FrameFor(CharacterAnimation.Slash, SpriteFacing.Down, 10_000, Slash64).Column);
    }

    [Fact]
    public void OversizeFrame_IsCenteredOnTheBaseFrame()
    {
        var frame = CharacterAnimator.FrameFor(CharacterAnimation.Slash, SpriteFacing.Right, 140, Slash128);

        Assert.Equal(new AnimationFrame(2, 3, 256, 384, 128, -32), frame);
        Assert.Equal(-64, new LpcSheet("x.png", 192, 6, 4).Offset);
        Assert.Equal(0, Walk64.Offset);
    }

    [Fact]
    public void BodyAndOversizeWeapon_StayInTheSameColumn()
    {
        foreach (var elapsed in new[] { 0.0, 100.0, 250.0, 400.0 })
        {
            Assert.Equal(
                CharacterAnimator.FrameFor(CharacterAnimation.Slash, SpriteFacing.Up, elapsed, Slash64).Column,
                CharacterAnimator.FrameFor(CharacterAnimation.Slash, SpriteFacing.Up, elapsed, Slash128).Column);
        }
    }

    [Theory]
    [InlineData(CharacterAnimation.Slash, 420)]
    [InlineData(CharacterAnimation.Thrust, 560)]
    [InlineData(CharacterAnimation.Shoot, 910)]
    [InlineData(CharacterAnimation.Spellcast, 490)]
    [InlineData(CharacterAnimation.Hurt, 200)]
    public void OneShotAnimations_Finish(CharacterAnimation animation, int durationMs)
    {
        Assert.False(CharacterAnimator.IsFinished(animation, durationMs - 1));
        Assert.True(CharacterAnimator.IsFinished(animation, durationMs));
        Assert.True(CharacterAnimations.IsOneShot(animation));
    }

    [Theory]
    [InlineData(CharacterAnimation.Idle)]
    [InlineData(CharacterAnimation.Walk)]
    [InlineData(CharacterAnimation.Die)]
    public void LoopingAndDeath_NeverFinish(CharacterAnimation animation)
    {
        Assert.False(CharacterAnimator.IsFinished(animation, 1_000_000));
        Assert.False(CharacterAnimations.IsOneShot(animation));
    }

    [Fact]
    public void Attacks_EndBeforeTheFastestBasicAttack()
    {
        var fastest = TestGameData.Real.Classes.Min(c => c.Level1.AttackIntervalMs);
        foreach (var animation in Enum.GetValues<CharacterAnimation>().Where(CharacterAnimations.IsAttack))
        {
            Assert.True(CharacterAnimations.DurationMs(animation) < fastest, animation.ToString());
        }
    }

    // Ataque por arma

    [Theory]
    [InlineData(WeaponKind.Sword, false, CharacterAnimation.Slash)]
    [InlineData(WeaponKind.Sword, true, CharacterAnimation.Slash)]
    [InlineData(WeaponKind.Mace, false, CharacterAnimation.Slash)]
    [InlineData(WeaponKind.Spear, false, CharacterAnimation.Thrust)]
    [InlineData(WeaponKind.Bow, false, CharacterAnimation.Shoot)]
    [InlineData(WeaponKind.Bow, true, CharacterAnimation.Shoot)]
    [InlineData(WeaponKind.Staff, false, CharacterAnimation.Thrust)]
    [InlineData(WeaponKind.Staff, true, CharacterAnimation.Spellcast)]
    [InlineData(null, false, CharacterAnimation.Slash)]
    [InlineData(null, true, CharacterAnimation.Spellcast)]
    public void AttackAnimation_DependsOnTheWeapon(WeaponKind? weapon, bool isSkill, CharacterAnimation expected)
    {
        Assert.Equal(expected, AttackAnimations.ForKind(weapon, isSkill));
    }

    [Theory]
    [InlineData("espada-de-desbravador", CharacterAnimation.Slash, CharacterAnimation.Slash)]
    [InlineData("arco-de-freixo", CharacterAnimation.Shoot, CharacterAnimation.Shoot)]
    [InlineData("cajado-de-aprendiz", CharacterAnimation.Thrust, CharacterAnimation.Spellcast)]
    [InlineData("cetro-do-templo", CharacterAnimation.Thrust, CharacterAnimation.Spellcast)]
    [InlineData("", CharacterAnimation.Slash, CharacterAnimation.Spellcast)]
    public void RealWeapons_PickTheirAttackAnimations(string itemId, CharacterAnimation basic, CharacterAnimation skill)
    {
        var ids = Empty();
        ids[0] = itemId;
        var weapon = CharacterLayers.Compose(ids, TestGameData.Real).Weapon;

        Assert.Equal(basic, AttackAnimations.For(weapon, isSkill: false));
        Assert.Equal(skill, AttackAnimations.For(weapon, isSkill: true));
        if (weapon is not null)
        {
            Assert.Equal(basic, weapon.BasicAttack);
            Assert.Equal(skill, weapon.SkillAttack);
        }
    }

    [Fact]
    public void PieceThatIsNotAWeapon_CountsAsNoWeapon()
    {
        Assert.True(LpcPieces.TryGet("shield/crusader", out var shield));
        Assert.Equal(CharacterAnimation.Slash, AttackAnimations.For(shield, isSkill: false));
        Assert.Equal(CharacterAnimation.Spellcast, AttackAnimations.For(null, isSkill: true));
    }

    [Fact]
    public void AttackAnimationsOfTheRealWeapons_HaveSheetsInTheWeapon()
    {
        foreach (var piece in LpcPieces.All.Where(p => p.Kind == LpcPieceKind.Weapon))
        {
            foreach (var animation in new[] { piece.BasicAttack, piece.SkillAttack })
            {
                var sheet = CharacterAnimations.SheetFor(animation);
                Assert.True(piece.Layers.Any(l => l.SheetFor(sheet) is not null), $"{piece.Id}: {animation}");
            }
        }
    }
}
