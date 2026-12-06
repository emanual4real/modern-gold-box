using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class InputEdgeTrackerTests
{
    [Fact]
    public void ReportsOnlyEdgesAcrossUpdates()
    {
        var tracker = new InputEdgeTracker<string>();

        tracker.Update(["A"]);
        Assert.True(tracker.IsPressed("A"));
        tracker.Update(["A"]);
        Assert.False(tracker.IsPressed("A"));
        tracker.Update([]);
        Assert.True(tracker.IsReleased("A"));
        tracker.Update([]);
        Assert.False(tracker.IsReleased("A"));
    }

    [Fact]
    public void ResetSuppressesCarriedInput()
    {
        var tracker = new InputEdgeTracker<string>();

        tracker.Reset(["Enter"]);

        Assert.False(tracker.IsPressed("Enter"));
        tracker.Update(["Enter"]);
        Assert.False(tracker.IsPressed("Enter"));
    }
}
