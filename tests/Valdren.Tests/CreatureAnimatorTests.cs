using Valdren.Shared.Appearance;

namespace Valdren.Tests;

/// <summary>
/// Quadro das criaturas por tempo e direção (<see cref="CreatureAnimator"/>, #271):
/// andar em laço, ataque e morte parando no último quadro, espelho, pés e
/// animação sem faixa.
/// </summary>
public class CreatureAnimatorTests
{
    private const int Walk = CharacterAnimations.WalkFrameMs;
    private const int Attack = CharacterAnimations.AttackFrameMs;
    private const int Hurt = CharacterAnimations.HurtFrameMs;

    /// <summary>
    /// Folha de teste: andar de 4 quadros de 40×50 em y 0 (direita espelhada),
    /// ataque de 3 quadros em y 50 (de costas, 5 quadros), morte de 2 em y 100,
    /// sem parado à esquerda.
    /// </summary>
    private static CreatureSheet TestSheet()
    {
        var strips = new Dictionary<(CreatureAnimation, SpriteFacing), CreatureStrip>();
        foreach (var facing in Enum.GetValues<SpriteFacing>())
        {
            var flip = facing == SpriteFacing.Right;
            strips[(CreatureAnimation.Walk, facing)] = new CreatureStrip("teste.png", 10, 0, 40, 50, 4, flip, 12, 45);
            strips[(CreatureAnimation.Attack, facing)] =
                new CreatureStrip("teste.png", 0, 50, 40, 50, facing == SpriteFacing.Up ? 5 : 3, flip, 12, 45);
            strips[(CreatureAnimation.Die, facing)] = new CreatureStrip("teste.png", 0, 100, 40, 50, 2, flip, 12, 45);
            if (facing != SpriteFacing.Left)
            {
                strips[(CreatureAnimation.Idle, facing)] = new CreatureStrip("parado.png", 0, 0, 40, 50, 1, flip, 12, 45);
            }
        }

        return new CreatureSheet("teste", strips, 30);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(Walk - 1, 0)]
    [InlineData(Walk, 1)]
    [InlineData((3 * Walk) + 5, 3)]
    [InlineData(4 * Walk, 0)]
    [InlineData((6 * Walk) + 1, 2)]
    [InlineData(-50, 0)]
    public void Walk_LoopsOverAllFrames(double elapsed, int column)
    {
        var frame = CreatureAnimator.FrameFor(TestSheet(), CreatureAnimation.Walk, SpriteFacing.Down, elapsed)!.Value;

        Assert.Equal(column, frame.Column);
        Assert.Equal(10 + (column * 40), frame.SourceX);
        Assert.Equal(0, frame.SourceY);
        Assert.Equal(40, frame.Width);
        Assert.Equal(50, frame.Height);
        Assert.Equal("teste.png", frame.Path);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(Attack, 1)]
    [InlineData(2 * Attack, 2)]
    [InlineData(10 * Attack, 2)]
    public void Attack_PlaysOnceAndStopsOnTheLastFrame(double elapsed, int column)
    {
        var frame = CreatureAnimator.FrameFor(TestSheet(), CreatureAnimation.Attack, SpriteFacing.Down, elapsed)!.Value;

        Assert.Equal(column, frame.Column);
        Assert.Equal(50, frame.SourceY);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(Hurt, 1)]
    [InlineData(100 * Hurt, 1)]
    public void Die_PlaysOnceAndStopsOnTheLastFrame(double elapsed, int column)
    {
        var frame = CreatureAnimator.FrameFor(TestSheet(), CreatureAnimation.Die, SpriteFacing.Up, elapsed)!.Value;

        Assert.Equal(column, frame.Column);
        Assert.Equal(100, frame.SourceY);
    }

    [Fact]
    public void Idle_IsTheFirstFrame()
    {
        var frame = CreatureAnimator.FrameFor(TestSheet(), CreatureAnimation.Idle, SpriteFacing.Down, 12345)!.Value;

        Assert.Equal(0, frame.Column);
        Assert.Equal("parado.png", frame.Path);
    }

    [Fact]
    public void Feet_AreAtTheOriginOfTheNode()
    {
        var frame = CreatureAnimator.FrameFor(TestSheet(), CreatureAnimation.Walk, SpriteFacing.Down, 0)!.Value;

        Assert.False(frame.FlipH);
        Assert.Equal(-12, frame.OffsetX);
        Assert.Equal(-45, frame.OffsetY);
    }

    [Fact]
    public void FlipH_IsKept_AndTheFeetColumnIsMirrored()
    {
        var frame = CreatureAnimator.FrameFor(TestSheet(), CreatureAnimation.Walk, SpriteFacing.Right, 0)!.Value;

        Assert.True(frame.FlipH);
        Assert.Equal(-(40 - 12), frame.OffsetX);
        Assert.Equal(-45, frame.OffsetY);
    }

    [Theory]
    [InlineData(SpriteFacing.Down, 32, 64, -16, -62)]
    [InlineData(SpriteFacing.Up, 32, 64, -16, -60)]
    [InlineData(SpriteFacing.Right, 64, 32, -32, -31)]
    [InlineData(SpriteFacing.Left, 64, 32, -32, -31)]
    public void RealWolf_FeetComeFromTheStripOfTheCurrentFrame(
        SpriteFacing facing, int width, int height, int offsetX, int offsetY)
    {
        Assert.True(CreatureSheets.TryGet("lobo-1", out var wolf));

        var frame = CreatureAnimator.FrameFor(wolf, CreatureAnimation.Walk, facing, 0)!.Value;

        Assert.Equal(width, frame.Width);
        Assert.Equal(height, frame.Height);
        Assert.Equal(offsetX, frame.OffsetX);
        Assert.Equal(offsetY, frame.OffsetY);
    }

    [Fact]
    public void Feet_ComeFromTheStripOfEachAnimation()
    {
        var strips = new Dictionary<(CreatureAnimation, SpriteFacing), CreatureStrip>
        {
            [(CreatureAnimation.Walk, SpriteFacing.Down)] = new("teste.png", 0, 0, 40, 50, 2, false, 10, 40),
            [(CreatureAnimation.Attack, SpriteFacing.Down)] = new("teste.png", 0, 50, 60, 80, 2, false, 25, 70),
        };
        var sheet = new CreatureSheet("pes", strips, 30);

        var walk = CreatureAnimator.FrameFor(sheet, CreatureAnimation.Walk, SpriteFacing.Down, 0)!.Value;
        var attack = CreatureAnimator.FrameFor(sheet, CreatureAnimation.Attack, SpriteFacing.Down, 0)!.Value;

        Assert.Equal((-10, -40), (walk.OffsetX, walk.OffsetY));
        Assert.Equal((-25, -70), (attack.OffsetX, attack.OffsetY));
    }

    [Fact]
    public void AnimationWithoutStrip_GivesNull()
    {
        Assert.Null(CreatureAnimator.FrameFor(TestSheet(), CreatureAnimation.Idle, SpriteFacing.Left, 0));
        Assert.True(CreatureSheets.TryGet(CreatureSheets.Rabbit, out var rabbit));
        Assert.Null(CreatureAnimator.FrameFor(rabbit, CreatureAnimation.Die, SpriteFacing.Down, 0));
    }

    [Fact]
    public void IsFinished_OnlyTheAttackEnds_AfterTheLongestFacing()
    {
        var sheet = TestSheet();

        Assert.False(CreatureAnimator.IsFinished(CreatureAnimation.Attack, (5 * Attack) - 1, sheet));
        Assert.True(CreatureAnimator.IsFinished(CreatureAnimation.Attack, 5 * Attack, sheet));
        Assert.False(CreatureAnimator.IsFinished(CreatureAnimation.Walk, 1_000_000, sheet));
        Assert.False(CreatureAnimator.IsFinished(CreatureAnimation.Idle, 1_000_000, sheet));
        Assert.False(CreatureAnimator.IsFinished(CreatureAnimation.Die, 1_000_000, sheet));
    }

    [Fact]
    public void IsFinished_AttackThatTheCreatureDoesNotHave_IsAlreadyFinished()
    {
        var sheet = new CreatureSheet("vazio", new Dictionary<(CreatureAnimation, SpriteFacing), CreatureStrip>(), 10);

        Assert.True(CreatureAnimator.IsFinished(CreatureAnimation.Attack, 0, sheet));
    }

    [Fact]
    public void RealGolem_AttackFrameIsTallerAndAnchoredByTheBase()
    {
        Assert.True(CreatureSheets.TryGet(CreatureSheets.Golem, out var golem));

        var frame = CreatureAnimator.FrameFor(golem, CreatureAnimation.Attack, SpriteFacing.Down, 0)!.Value;

        Assert.Equal(96, frame.Height);
        Assert.Equal(192, frame.SourceY);
        Assert.Equal(-32, frame.OffsetX);
        Assert.True(frame.OffsetY < -64, "os pés ficam perto da base do quadro alto");
    }
}
