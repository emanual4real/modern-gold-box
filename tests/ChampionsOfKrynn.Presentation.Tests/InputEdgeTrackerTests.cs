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

    [Fact]
    public void InjectedInputIsPressedUntilTheNextUpdate()
    {
        var tracker = new InputEdgeTracker<string>();
        tracker.Update(["A"]);

        tracker.Inject("B");

        Assert.True(tracker.IsPressed("A"));
        Assert.True(tracker.IsPressed("B"));
        // Held state is untouched: B was never held, so the next update
        // neither reports it pressed nor released.
        tracker.Update(["A"]);
        Assert.False(tracker.IsPressed("B"));
        Assert.False(tracker.IsReleased("B"));
    }
}
