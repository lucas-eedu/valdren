using Valdren.Shared.Audio;

namespace Valdren.Tests;

/// <summary>
/// Limite de cópias do mesmo som e variação de tom (#273):
/// <see cref="SoundVoiceLimiter"/> e <see cref="SoundPitch"/>.
/// </summary>
public class SoundVoiceLimiterTests
{
    [Fact]
    public void MaxCopies_Is4()
    {
        Assert.Equal(4, SoundVoiceLimiter.MaxCopies);
    }

    [Fact]
    public void TryStart_AllowsUpTo4CopiesOfTheSameEvent()
    {
        var limiter = new SoundVoiceLimiter();

        for (var i = 0; i < 4; i++)
        {
            Assert.True(limiter.TryStart(SoundEvents.Step));
        }

        Assert.False(limiter.TryStart(SoundEvents.Step));
        Assert.Equal(4, limiter.Active(SoundEvents.Step));
    }

    [Fact]
    public void Finished_FreesACopy()
    {
        var limiter = new SoundVoiceLimiter();
        for (var i = 0; i < 4; i++)
        {
            limiter.TryStart(SoundEvents.Step);
        }

        limiter.Finished(SoundEvents.Step);

        Assert.Equal(3, limiter.Active(SoundEvents.Step));
        Assert.True(limiter.TryStart(SoundEvents.Step));
    }

    [Fact]
    public void Count_IsSeparatePerEvent()
    {
        var limiter = new SoundVoiceLimiter();
        for (var i = 0; i < 4; i++)
        {
            limiter.TryStart(SoundEvents.Step);
        }

        Assert.True(limiter.TryStart(SoundEvents.Loot));
        Assert.Equal(1, limiter.Active(SoundEvents.Loot));
    }

    [Fact]
    public void ExtraFinished_DoesNotGoNegative()
    {
        var limiter = new SoundVoiceLimiter();
        limiter.TryStart(SoundEvents.Step);

        limiter.Finished(SoundEvents.Step);
        limiter.Finished(SoundEvents.Step);
        limiter.Finished(SoundEvents.Loot);

        Assert.Equal(0, limiter.Active(SoundEvents.Step));
        Assert.Equal(0, limiter.Active(SoundEvents.Loot));
        for (var i = 0; i < 4; i++)
        {
            Assert.True(limiter.TryStart(SoundEvents.Step));
        }

        Assert.False(limiter.TryStart(SoundEvents.Step));
    }

    [Theory]
    [InlineData(0, 0.95)]
    [InlineData(0.5, 1.0)]
    [InlineData(1, 1.05)]
    [InlineData(-3, 0.95)]
    [InlineData(7, 1.05)]
    public void Pitch_VariesBetween095And105(double u, double expected)
    {
        Assert.Equal(0.05, SoundPitch.MaxVariation);
        Assert.Equal(expected, SoundPitch.FromUnit(u), 9);
    }
}
