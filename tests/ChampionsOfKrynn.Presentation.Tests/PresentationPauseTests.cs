using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class PresentationPauseTests
{
    [Fact]
    public void CompletesAfterConfiguredDuration()
    {
        var pause = new PresentationPause();

        pause.Start(0.9);

        Assert.True(pause.IsWaiting);
        Assert.False(pause.Advance(0.4));
        Assert.True(pause.Advance(0.5));
        Assert.False(pause.IsWaiting);
    }

    [Fact]
    public void CancelMakesPauseComplete()
    {
        var pause = new PresentationPause();
        pause.Start(1);

        pause.Cancel();

        Assert.True(pause.Advance(0));
    }
}
