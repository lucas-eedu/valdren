using Valdren.Shared.Dialogs;

namespace Valdren.Tests;

/// <summary>Uma escolha de diálogo por vez até a resposta (<see cref="DialogReplyGate"/>).</summary>
public class DialogReplyGateTests
{
    [Fact]
    public void Timeout_IsOneSecond()
    {
        Assert.Equal(1000UL, DialogReplyGate.ReplyTimeoutMs);
    }

    [Fact]
    public void New_IsNotWaiting()
    {
        var gate = new DialogReplyGate();

        Assert.False(gate.IsWaiting(0));
        Assert.True(gate.TryBegin(0));
    }

    [Fact]
    public void TwoQuickChoices_OnlyTheFirstPasses()
    {
        var gate = new DialogReplyGate();

        Assert.True(gate.TryBegin(5000));
        Assert.True(gate.IsWaiting(5010));
        Assert.False(gate.TryBegin(5050));
        Assert.False(gate.TryBegin(5999));
    }

    [Fact]
    public void Release_LetsTheNextChoicePass()
    {
        var gate = new DialogReplyGate();
        Assert.True(gate.TryBegin(5000));

        gate.Release();

        Assert.False(gate.IsWaiting(5010));
        Assert.True(gate.TryBegin(5010));
    }

    [Fact]
    public void AfterTheTimeout_ReleasesByItself()
    {
        var gate = new DialogReplyGate();
        Assert.True(gate.TryBegin(5000));

        Assert.True(gate.IsWaiting(5000 + DialogReplyGate.ReplyTimeoutMs - 1));
        Assert.False(gate.IsWaiting(5000 + DialogReplyGate.ReplyTimeoutMs));
        Assert.True(gate.TryBegin(5000 + DialogReplyGate.ReplyTimeoutMs));
    }

    [Fact]
    public void FailedTry_DoesNotExtendTheWait()
    {
        var gate = new DialogReplyGate();
        Assert.True(gate.TryBegin(5000));
        Assert.False(gate.TryBegin(5900));

        Assert.True(gate.TryBegin(6000));
    }

    [Fact]
    public void Release_WithoutWaiting_IsHarmless()
    {
        var gate = new DialogReplyGate();

        gate.Release();

        Assert.True(gate.TryBegin(0));
    }
}
