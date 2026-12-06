using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class AnimationPlaybackTests
{
    [Fact]
    public void AdvancesAndWrapsAtFrameDurations()
    {
        var playback =
            new AnimationPlayback([10, 20]);

        playback.Advance(9);
        Assert.Equal(0, playback.Frame);
        playback.Advance(1);
        Assert.Equal(1, playback.Frame);
        playback.Advance(20);
        Assert.Equal(0, playback.Frame);
    }

    [Fact]
    public void ZeroDurationKeepsCurrentFrame()
    {
        var playback =
            new AnimationPlayback([0, 1]);

        playback.Advance(100);

        Assert.Equal(0, playback.Frame);
    }
}
