using Valdren.Shared;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

public class RejectReasonTextsTests
{
    [Fact]
    public void EveryReason_HasExplicitNonEmptyText()
    {
        foreach (var reason in Enum.GetValues<RejectReason>())
        {
            Assert.True(RejectReasonTexts.TryGet(reason, out var text), $"Sem texto para {reason}.");
            Assert.False(string.IsNullOrWhiteSpace(text), $"Texto vazio para {reason}.");
            Assert.Equal(text, RejectReasonTexts.For(reason));
        }
    }

    [Fact]
    public void ValueOutsideEnum_FallsBackToUnknownText()
    {
        var outside = (RejectReason)250;

        Assert.False(RejectReasonTexts.TryGet(outside, out _));
        Assert.Equal(RejectReasonTexts.For(RejectReason.Unknown), RejectReasonTexts.For(outside));
    }

    [Fact]
    public void Texts_AreDistinct()
    {
        var texts = Enum.GetValues<RejectReason>().Select(RejectReasonTexts.For).ToList();

        Assert.Equal(texts.Count, texts.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Unknown_KeepsTheCurrentText()
    {
        Assert.Equal("O servidor recusou a entrada.", RejectReasonTexts.For(RejectReason.Unknown));
    }
}
