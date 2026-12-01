using ModernGoldBox.Engine;

namespace ModernGoldBox.Engine.Tests;

public sealed class GridPathfinderTests
{
    [Fact]
    public void FindsLeastCostPathAroundBlockedCell()
    {
        var start = new GridPoint(0, 0);
        var destination = new GridPoint(2, 0);

        var path = GridPathfinder.Find(
            start,
            destination,
            (_, point) => point is { X: >= 0 and <= 2, Y: >= 0 and <= 2 }
                ? point == new GridPoint(1, 0) ? null : 1
                : null);

        Assert.True(path.ReachedDestination);
        Assert.Equal(2, path.Cost);
        Assert.Contains(new GridPoint(1, 1), path.Points);
    }

    [Fact]
    public void PrefersLowerWeightedRoute()
    {
        var path = GridPathfinder.Find(
            new(0, 0),
            new(2, 0),
            (_, point) => point is { X: >= 0 and <= 2, Y: >= 0 and <= 1 }
                ? point.X == 1 && point.Y == 0 ? 8 : 1
                : null);

        Assert.Equal(2, path.Cost);
        Assert.Contains(new GridPoint(1, 1), path.Points);
    }

    [Fact]
    public void DestinationMayBeOccupied()
    {
        var path = GridPathfinder.Find(
            new(0, 0),
            new(2, 0),
            (_, point) => point is { X: >= 0 and <= 2, Y: >= 0 and <= 1 } ? 1 : null,
            point => point == new GridPoint(2, 0));

        Assert.True(path.ReachedDestination);
    }

    [Fact]
    public void ReturnsNoPathWhenDestinationIsUnreachable()
    {
        var path = GridPathfinder.Find(
            new(0, 0),
            new(2, 0),
            (_, _) => null);

        Assert.False(path.ReachedDestination);
        Assert.Empty(path.Points);
    }
}
