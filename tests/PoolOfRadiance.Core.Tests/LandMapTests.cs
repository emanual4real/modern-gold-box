using PoolOfRadiance.Core.Exploration;

namespace PoolOfRadiance.Core.Tests;

public sealed class LandMapTests
{
    private static ushort Zero(ushort address) => 0;

    // POOLVARS.PAS:1891, the first row of the table, and OVL27.PAS:73: the picture is one less than the square's byte.
    [Fact]
    public void ATileIsOneLessThanItsSquare()
    {
        Assert.Equal(new LandTile(false, 0), LandMap.Tile(0, 0, Zero));
        Assert.Equal(new LandTile(false, 1), LandMap.Tile(1, 0, Zero));
        Assert.Equal(new LandTile(true, 28), LandMap.Tile(28, 0, Zero));
    }

    // OVL27.PAS:77-95 and POOLVARS.PAS:1081-1091: the gated squares change with their variables.
    [Fact]
    public void GatedSquaresFollowTheVariables()
    {
        Assert.Equal(new LandTile(true, 28), LandMap.Tile(33, 23, Zero));
        Assert.Equal(new LandTile(true, 36), LandMap.Tile(32, 15, Zero));
        Assert.Equal(new LandTile(false, 1), LandMap.Tile(12, 31, Zero));
        Assert.Equal(new LandTile(true, 127), LandMap.Tile(25, 27, _ => 254));
    }

    // OVL26.PAS:ShowAreaView and DrawPartyMarker: the window stays on the grid and the marker moves off its centre at the
    // edges.
    [Theory]
    [InlineData(0, 0, 0, 0, 0, 0, 0)]
    [InlineData(1, 5, 10, 16, 8, 2, 2)]
    [InlineData(2, 15, 35, 39, 31, 2, 4)]
    public void TheWindowAndMarkerStayOnTheGrid(int page, int column, int row, int left, int top, int markX, int markY)
    {
        Assert.Equal((left, top), LandMap.Window(page, column, row));
        Assert.Equal((markX, markY), LandMap.Marker(page, column, row));
    }

    // OVL14.PAS:CheckMapCell: a step stays on its page, and an empty square (byte $4E) stops it.
    [Fact]
    public void AStepStaysOnThePage()
    {
        Assert.Equal((LandStep.Moved, 0, 0), LandMap.Step(0, 0, 0, 0, Zero));
        Assert.Equal((LandStep.Blocked, 14, 34), LandMap.Step(0, 14, 34, 4, Zero));
    }

    // OVL18.PAS:AnimateAreaDoors and POOLVARS.PAS:1003-1012: water tile 101 loses black and grey, bank tile 86 grey
    // only.
    [Fact]
    public void ACleanRiverChangesTheRiversColors()
    {
        var water = new LandTile(false, 101);
        var bank = new LandTile(false, 86);

        Assert.Equal((1, 2), (LandMap.CleanColor(water, 0), LandMap.CleanColor(water, 7)));
        Assert.Equal((0, 2), (LandMap.CleanColor(bank, 0), LandMap.CleanColor(bank, 7)));
        Assert.Equal(7, LandMap.CleanColor(new LandTile(false, 1), 7));
    }

    // OVL03.PAS:2270-2271: only on the second page, when the script asks and the river is not yet open.
    [Fact]
    public void TheRiverIsSeenClearingOnTheSecondPage()
    {
        static ushort Asked(ushort address) => (ushort)(address == 0x4AB3 ? 0xFE : 0);

        Assert.True(LandMap.RiverClears(1, Asked));
        Assert.False(LandMap.RiverClears(0, Asked));
        Assert.False(LandMap.RiverClears(1, _ => 0xFE));
    }

    [Fact]
    public void TheRiverDrivesThePartyBackUntilItsGateIsSet()
    {
        var steps =
            (from page in Enumerable.Range(0, 3)
             from column in Enumerable.Range(0, 16)
             from row in Enumerable.Range(1, 35)
             where LandMap.Step(page, column, row, 0, Zero).Result == LandStep.River
             select (page, column, row)).ToList();

        Assert.NotEmpty(steps);
        var (p, c, r) = steps[0];
        Assert.Equal((LandStep.Moved, c, r - 1), LandMap.Step(p, c, r, 0, _ => 1));
    }
}
