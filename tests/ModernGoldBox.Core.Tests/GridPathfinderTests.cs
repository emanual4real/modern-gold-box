using ModernGoldBox.Engine;

namespace ModernGoldBox.Engine.Tests;

public sealed class GridPathfinderTests
{
    [Fact]
    public void IconFootprintUsesSourceTileOffsets()
    {
        var one = GridIconFootprint.GetTiles(
            new(10, 10),
            1);
        var vertical = GridIconFootprint.GetTiles(
            new(10, 10),
            2);
        var square = GridIconFootprint.GetTiles(
            new(10, 10),
            4);

        Assert.Single(one);
        Assert.Equal(2, vertical.Count);
        Assert.Contains(new(10, 11), vertical);
        Assert.Equal(4, square.Count);
        Assert.Contains(new(11, 11), square);
    }

    [Fact]
    public void TargetListFindsNearestAndFiltersDirection()
    {
        var targets = new[]
        {
            new GridTargetCandidate<string>("east", new(15, 10), 1),
            new GridTargetCandidate<string>("south", new(10, 15), 1),
        };

        var entries = GridTargetListBuilder.Build<string>(
            new(10, 10),
            1,
            10,
            GridDirection.East,
            targets,
            _ => 0,
            1);

        Assert.Single(entries);
        Assert.Equal("east", entries[0].Target);
        Assert.Equal(GridDirection.East, entries[0].Direction);
    }

    [Theory]
    [InlineData(GridDirection.North, 10, 5)]
    [InlineData(GridDirection.NorthEast, 15, 5)]
    [InlineData(GridDirection.East, 15, 10)]
    [InlineData(GridDirection.SouthEast, 15, 15)]
    [InlineData(GridDirection.South, 10, 15)]
    [InlineData(GridDirection.SouthWest, 5, 15)]
    [InlineData(GridDirection.West, 5, 10)]
    [InlineData(GridDirection.NorthWest, 5, 5)]
    public void DirectionConeIncludesMatchingQuadrant(
        GridDirection direction,
        int x,
        int y)
    {
        Assert.True(GridDirectionPolicy.IsToward(
            new(10, 10),
            new(x, y),
            direction));
    }

    [Fact]
    public void CenterAndAnyDirectionsAlwaysMatchInBounds()
    {
        var target = new GridPoint(49, 24);

        Assert.True(GridDirectionPolicy.IsToward(
            new(0, 0),
            target,
            GridDirection.Center));
        Assert.True(GridDirectionPolicy.IsToward(
            new(0, 0),
            target,
            GridDirection.Any));
    }

    [Fact]
    public void DirectionRejectsOutOfArenaPoints()
    {
        Assert.False(GridDirectionPolicy.IsToward(
            new(0, 0),
            new(50, 0),
            GridDirection.East));
    }

    [Fact]
    public void SouthWestConeMatchesPascalFormulaAcrossArena()
    {
        var start = new GridPoint(10, 10);
        var next = new GridPoint(9, 11);

        for (var x = 0; x < 50; x++)
        {
            for (var y = 0; y < 25; y++)
            {
                var target = new GridPoint(x, y);
                var expected = target == start ||
                    target == next ||
                    x <= next.X &&
                    y >= next.X - x + next.Y ||
                    x <= next.X + next.Y - y &&
                    y >= next.Y;

                Assert.Equal(
                    expected,
                    GridDirectionPolicy.IsToward(
                        start,
                        target,
                        GridDirection.SouthWest));
            }
        }
    }

    [Fact]
    public void TargetListUsesPascalExchangeSortForDistanceAndTie()
    {
        var entries = GridTargetListBuilder.Build(
            new(10, 10),
            1,
            10,
            GridDirection.Any,
            new GridTargetCandidate<string>[]
            {
                new("south", new(10, 11), 1),
                new("east", new(11, 10), 1),
                new("north", new(10, 9), 1),
                new("northwest", new(9, 9), 1),
            },
            _ => 0,
            1);

        Assert.Equal(
            ["north", "east", "south", "northwest"],
            entries.Select(entry => entry.Target).ToArray());
    }

    [Fact]
    public void TargetListSelectsNearestPairAcrossIconFootprints()
    {
        var entries = GridTargetListBuilder.Build(
            new(10, 10),
            4,
            2,
            GridDirection.Any,
            new GridTargetCandidate<string>[]
            {
                new("target", new(13, 10), 2),
                new("empty", new(12, 10), 0),
            },
            _ => 0,
            1);

        var entry = Assert.Single(entries);
        Assert.Equal("target", entry.Target);
        Assert.Equal(4, entry.DoubledDistance);
        Assert.Equal(GridDirection.East, entry.Direction);
    }

    [Fact]
    public void LineWalkUsesDoubledCardinalAndDiagonalDistance()
    {
        var cardinal = GridLineWalker.Walk(new(0, 0), new(3, 0), 3, 1, _ => 0);
        var diagonal = GridLineWalker.Walk(new(0, 0), new(2, 2), 3, 1, _ => 0);

        Assert.True(cardinal.Reached);
        Assert.Equal(6, cardinal.DoubledDistance);
        Assert.True(diagonal.Reached);
        Assert.Equal(6, diagonal.DoubledDistance);
    }

    [Fact]
    public void LineWalkStopsAtBlockingTerrainAboveStartClearance()
    {
        var result = GridLineWalker.Walk(
            new(0, 0),
            new(4, 0),
            4,
            1,
            point => point.X == 2 ? 2 : 0);

        Assert.False(result.Reached);
        Assert.Equal(new GridPoint(2, 0), result.StoppedAt);
        Assert.Equal(4, result.DoubledDistance);
    }

    [Fact]
    public void LineWalkRejectsDistancePastRangeThreshold()
    {
        var result = GridLineWalker.Walk(
            new(0, 0),
            new(3, 0),
            1,
            1,
            _ => 0);

        Assert.False(result.Reached);
        Assert.Equal(new GridPoint(2, 0), result.StoppedAt);
        Assert.Equal(4, result.DoubledDistance);
    }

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
