using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class DisplayOptionsTests
{
    [Fact]
    public void TogglesDisplayModes()
    {
        var options = new DisplayOptions();

        options.ToggleIntegerScaling();
        options.ToggleFullscreen();

        Assert.False(options.IntegerScaling);
        Assert.True(options.Fullscreen);
    }
}
