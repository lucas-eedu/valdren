using Valdren.Shared.Dialogs;

namespace Valdren.Tests;

/// <summary>O que a tecla F faz (<see cref="InteractKey.Resolve"/>).</summary>
public class InteractKeyTests
{
    // Em jogo, vivo, sem digitar, sem carregamento e sem diálogo, sem alvo e sem NPC por perto.
    private static readonly InteractKeyContext Base = new(
        InGame: true,
        Typing: false,
        Loading: false,
        Alive: true,
        DialogVisible: false,
        VisibleChoices: 0,
        AwaitingReply: false,
        TargetInRange: null,
        NearestNpc: null);

    [Fact]
    public void NearNpcWithoutTarget_TalksToTheNearest()
    {
        var result = InteractKey.Resolve(Base with { NearestNpc = 12 });

        Assert.Equal(new InteractKeyResult(InteractKeyAction.Interact, 12), result);
    }

    [Fact]
    public void TargetInRange_WinsOverTheNearestNpc()
    {
        var result = InteractKey.Resolve(Base with { TargetInRange = 40, NearestNpc = 12 });

        Assert.Equal(new InteractKeyResult(InteractKeyAction.Interact, 40), result);
    }

    [Fact]
    public void NoNpcNearAndNoTarget_DoesNothing()
    {
        Assert.Equal(InteractKeyResult.None, InteractKey.Resolve(Base));
    }

    [Fact]
    public void DialogVisible_ChoosesTheFirstOption()
    {
        var result = InteractKey.Resolve(Base with { DialogVisible = true, VisibleChoices = 3 });

        Assert.Equal(InteractKeyAction.ChooseFirst, result.Action);
    }

    [Fact]
    public void DialogVisible_NeverOpensAnotherConversation()
    {
        var withChoices = Base with
        {
            DialogVisible = true, VisibleChoices = 2, TargetInRange = 40, NearestNpc = 12,
        };
        Assert.Equal(InteractKeyAction.ChooseFirst, InteractKey.Resolve(withChoices).Action);

        Assert.Equal(InteractKeyResult.None, InteractKey.Resolve(withChoices with { VisibleChoices = 0 }));
        Assert.Equal(InteractKeyResult.None, InteractKey.Resolve(withChoices with { AwaitingReply = true }));
    }

    [Fact]
    public void DialogVisibleWithoutChoices_DoesNothing()
    {
        Assert.Equal(InteractKeyResult.None, InteractKey.Resolve(Base with { DialogVisible = true }));
    }

    [Fact]
    public void AwaitingReply_DoesNothing()
    {
        var result = InteractKey.Resolve(Base with { DialogVisible = true, VisibleChoices = 3, AwaitingReply = true });

        Assert.Equal(InteractKeyResult.None, result);
    }

    [Fact]
    public void TypingInTheChat_DoesNothing()
    {
        var near = Base with { NearestNpc = 12, TargetInRange = 40 };
        Assert.Equal(InteractKeyResult.None, InteractKey.Resolve(near with { Typing = true }));
        Assert.Equal(
            InteractKeyResult.None,
            InteractKey.Resolve(near with { Typing = true, DialogVisible = true, VisibleChoices = 2 }));
    }

    [Fact]
    public void Loading_DoesNothing()
    {
        Assert.Equal(InteractKeyResult.None, InteractKey.Resolve(Base with { NearestNpc = 12, Loading = true }));
    }

    [Fact]
    public void Dead_DoesNothing()
    {
        Assert.Equal(InteractKeyResult.None, InteractKey.Resolve(Base with { NearestNpc = 12, Alive = false }));
        Assert.Equal(
            InteractKeyResult.None,
            InteractKey.Resolve(Base with { DialogVisible = true, VisibleChoices = 1, Alive = false }));
    }

    [Fact]
    public void OutOfGame_DoesNothing()
    {
        Assert.Equal(InteractKeyResult.None, InteractKey.Resolve(Base with { NearestNpc = 12, InGame = false }));
    }
}
