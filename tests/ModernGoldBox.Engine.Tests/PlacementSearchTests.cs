using Xunit;

namespace ModernGoldBox.Engine.Tests;

// Expectations come from combatst.pas:QuadFullyOff and FindPlacement of both games (CoK 549-715, DKK 510-672)
// and their tables in gdconsts.pas.
public sealed class PlacementSearchTests
{
    private static PlacementTeam Team(int team, int direction, int rows, Func<GridDirection, bool>? open = null) =>
        new(team, direction, 0, 0, rows, open ?? (_ => true));

    [Theory]
    [InlineData(-1, 3, false)]
    [InlineData(4, 6, false)]
    [InlineData(-1, 6, true)]
    [InlineData(11, -1, true)]
    [InlineData(5, 3, false)]
    public void ASquareIsFullyOffOnlyWhenOffOnBothAxes(int x, int y, bool expected) =>
        Assert.Equal(expected, PlacementSearch.QuadFullyOff(x, y));

    [Fact]
    public void TheSearchStartsAtTheRingsStartSquareAndZigzagsEast()
    {
        var seen = new List<(int X, int Y, int Ring)>();

        PlacementSearch.Find(Team(0, 0, 6), (x, y, _, _, ring) =>
        {
            seen.Add((x, y, ring));
            return seen.Count == 3;
        });

        // Direction 0, ring 0 starts in quadrant 0 at (5, 3), then steps east and back along the leg.
        Assert.Equal((5, 3, 0), seen[0]);
        Assert.Equal((6, 3, 0), seen[1]);
        Assert.Equal(3, seen.Count);
    }

    [Fact]
    public void WithEveryDirectionOpenAFailingSearchTriesAllFourRingsThenGivesUp()
    {
        var rings = new HashSet<int>();

        var placed = PlacementSearch.Find(Team(1, 0, 6), (_, _, _, _, ring) =>
        {
            rings.Add(ring);
            return false;
        });

        Assert.False(placed);
        Assert.Equal([0, 1, 2, 3], rings.Order());
    }

    [Fact]
    public void WithEveryDirectionWalledOffTheSearchNeverLeavesRingZero()
    {
        var rings = new HashSet<int>();

        var placed = PlacementSearch.Find(Team(1, 0, 6, _ => false), (_, _, _, _, ring) =>
        {
            rings.Add(ring);
            return false;
        });

        Assert.False(placed);
        Assert.Equal([0], rings);
    }

    [Fact]
    public void ANewRingTakesTheAnchorOfItsDirection()
    {
        var bases = new List<(int X, int Y, int Ring)>();

        PlacementSearch.Find(Team(1, 0, 6), (_, _, baseX, baseY, ring) =>
        {
            if (bases.All(b => b.Ring != ring))
            {
                bases.Add((baseX, baseY, ring));
            }
            return false;
        });

        // Direction 0's rings move south, west and east (ringDirectionTable row 0).
        Assert.Equal((0, 0, 0), bases[0]);
        Assert.Equal((0, 1, 1), bases[1]);
        Assert.Equal((-1, 0, 2), bases[2]);
        Assert.Equal((1, 0, 3), bases[3]);
    }

    [Fact]
    public void TheDiagonalPartyTeamStepsBackTwiceWhenAPassageIsOpen()
    {
        // Team 0 with an odd direction doubles its first step back (the extra legOffset).
        var firstOfSecondLeg = StartOfSecondLeg(open: true);
        var firstOfSecondLegWalled = StartOfSecondLeg(open: false);

        Assert.NotEqual(firstOfSecondLeg, firstOfSecondLegWalled);
    }

    private static (int X, int Y) StartOfSecondLeg(bool open)
    {
        var seen = new List<(int X, int Y)>();
        // One row: the first leg ends after its first step.
        PlacementSearch.Find(Team(0, 1, 1, _ => open), (x, y, _, _, _) =>
        {
            seen.Add((x, y));
            return seen.Count == 2;
        });
        return seen[1];
    }
}
