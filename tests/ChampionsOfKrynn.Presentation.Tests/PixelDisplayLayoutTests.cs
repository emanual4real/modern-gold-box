using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class PixelDisplayLayoutTests
{
    [Fact]
    public void UsesLargestIntegerScaleAndCenters()
    {
        var layout = new PixelDisplayLayout();

        Assert.Equal(
            (120, 100, 960, 600),
            layout.Fit(320, 200, 1200, 800));
    }

    [Fact]
    public void FitsDisplaysSmallerThanNativeResolution()
    {
        var layout = new PixelDisplayLayout();

        Assert.Equal(
            (0, 20, 160, 100),
            layout.Fit(320, 200, 160, 140));
    }
}
