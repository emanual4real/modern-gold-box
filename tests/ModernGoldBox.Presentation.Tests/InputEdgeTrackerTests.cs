using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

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

    [Fact]
    public void AHeldKeyRepeatsAfterTheDelayAndThenAtTheInterval()
    {
        var tracker = new InputEdgeTracker<string>(key => key != "shift");
        var presses = new List<int>();
        for (var update = 0; update <= 40; update++)
        {
            tracker.Update(["a", "shift"]);
            if (tracker.IsPressed("a"))
            {
                presses.Add(update);
            }
        }

        Assert.Equal([0, 30, 34, 38], presses);
    }

    [Fact]
    public void AKeyTakenAsSeenDoesNotRepeat()
    {
        var tracker = new InputEdgeTracker<string>(_ => true);
        tracker.Update(["a"]);
        tracker.Reset(["a"]);
        for (var update = 0; update < 100; update++)
        {
            tracker.Update(["a"]);
            Assert.False(tracker.IsPressed("a"));
        }
    }
}
