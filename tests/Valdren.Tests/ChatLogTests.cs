using Valdren.Shared.Chat;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// Histórico do chat (<see cref="ChatLog"/>) e a linha de cada mensagem
/// recebida (<see cref="ChatLine.FromMessage"/>).
/// </summary>
public class ChatLogTests
{
    [Fact]
    public void Capacity_Is100()
    {
        Assert.Equal(100, ChatLog.Capacity);
    }

    [Fact]
    public void Lines_KeepTheArrivalOrder()
    {
        var log = new ChatLog();
        log.Add(ChatLine.Notice("um"));
        log.Add(ChatLine.Notice("dois"));
        log.Add(ChatLine.Notice("três"));

        Assert.Equal(["um", "dois", "três"], log.Lines.Select(line => line.Text));
    }

    [Fact]
    public void AboveTheCapacity_TheOldestLeavesFirst()
    {
        var log = new ChatLog();
        for (var i = 1; i <= ChatLog.Capacity; i++)
        {
            log.Add(ChatLine.Notice(i.ToString()));
        }

        Assert.Equal(ChatLog.Capacity, log.Count);
        Assert.Equal("1", log.Lines[0].Text);

        log.Add(ChatLine.Notice("101"));

        Assert.Equal(ChatLog.Capacity, log.Count);
        Assert.Equal("2", log.Lines[0].Text);
        Assert.Equal("101", log.Lines[^1].Text);
    }

    [Fact]
    public void Clear_RemovesEverything_AndChangesTheVersion()
    {
        var log = new ChatLog();
        log.Add(ChatLine.Notice("um"));
        var before = log.Version;

        log.Clear();

        Assert.Empty(log.Lines);
        Assert.NotEqual(before, log.Version);
    }

    [Fact]
    public void Add_ChangesTheVersion()
    {
        var log = new ChatLog();
        var before = log.Version;

        log.Add(ChatLine.Notice("um"));

        Assert.NotEqual(before, log.Version);
    }

    [Fact]
    public void FromMessage_Local()
    {
        var line = ChatLine.FromMessage(new ChatMessageReceived(ChatChannel.Local, false, 7, "Aria", "olá"));

        Assert.Equal(new ChatLine(ChatLineKind.Local, "Aria", "olá"), line);
    }

    [Fact]
    public void FromMessage_Party()
    {
        var line = ChatLine.FromMessage(new ChatMessageReceived(ChatChannel.Party, false, 7, "Aria", "vamos"));

        Assert.Equal(new ChatLine(ChatLineKind.Party, "Aria", "vamos"), line);
    }

    [Fact]
    public void FromMessage_System()
    {
        var line = ChatLine.FromMessage(new ChatMessageReceived(ChatChannel.Party, true, 0, string.Empty, "Aria entrou no grupo."));

        Assert.Equal(new ChatLine(ChatLineKind.System, string.Empty, "Aria entrou no grupo."), line);
    }

    [Fact]
    public void FromMessage_UnknownChannel_IsLocal()
    {
        var unknown = ChatLine.FromMessage(new ChatMessageReceived(ChatChannel.Unknown, false, 7, "Aria", "a"));
        var outside = ChatLine.FromMessage(new ChatMessageReceived((ChatChannel)99, false, 7, "Aria", "b"));

        Assert.Equal(ChatLineKind.Local, unknown.Kind);
        Assert.Equal(ChatLineKind.Local, outside.Kind);
    }
}
