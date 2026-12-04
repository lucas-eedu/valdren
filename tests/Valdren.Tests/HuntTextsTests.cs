using Valdren.Shared.Hunting;

namespace Valdren.Tests;

/// <summary>Textos do macro de caça (#232): ligado com o raio, recusas e motivos de parada.</summary>
public class HuntTextsTests
{
    [Fact]
    public void Started_ShowsTheRadius()
    {
        Assert.Equal("Caça automática ligada (raio de 12 tiles).", HuntTexts.Started(12));
    }

    [Fact]
    public void ForStart_HasTextForEachRefusal_AndNoneWhenStarted()
    {
        Assert.Null(HuntTexts.ForStart(HuntStartResult.Started));
        Assert.Equal("Não é possível caçar em zona segura.", HuntTexts.ForStart(HuntStartResult.SafeZone));
        Assert.Equal("Você não pode caçar enquanto está morto.", HuntTexts.ForStart(HuntStartResult.Dead));
        Assert.False(string.IsNullOrWhiteSpace(HuntTexts.ForStart(HuntStartResult.NotReady)));
    }

    [Theory]
    [InlineData(HuntStopReason.Manual, "Caça automática desligada.")]
    [InlineData(HuntStopReason.Died, "Caça automática parada: você morreu.")]
    [InlineData(HuntStopReason.LeftZone, "Caça automática parada: você saiu da zona.")]
    [InlineData(HuntStopReason.OutOfArea, "Caça automática parada: você saiu da área de caça.")]
    public void ForStop_ShowsTheReason(HuntStopReason reason, string text)
    {
        Assert.Equal(text, HuntTexts.ForStop(reason));
    }

    [Fact]
    public void EveryStopReason_HasADistinctText()
    {
        var texts = Enum.GetValues<HuntStopReason>().Select(HuntTexts.ForStop).ToList();

        Assert.Equal(texts.Count, texts.Distinct().Count());
    }
}
