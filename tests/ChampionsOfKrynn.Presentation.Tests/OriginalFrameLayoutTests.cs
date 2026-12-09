using ChampionsOfKrynn.Presentation.Frames;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class OriginalFrameLayoutTests
{
    [Theory]
    [InlineData(7, 1)]
    [InlineData(8, 10)]
    [InlineData(9, 2)]
    [InlineData(19, 6)]
    [InlineData(30, 14)]
    [InlineData(31, 2)]
    public void WindowTopTilesMatchPascalTable(
        int column,
        int expected)
    {
        Assert.Equal(
            expected,
            OriginalFrameLayout.WindowTopTile(column));
    }

    [Theory]
    [InlineData(8, 12, 2, 1, 3)]
    [InlineData(19, 8, 2, 2, 3)]
    [InlineData(30, 17, 2, 2, 3)]
    public void WindowJunctionTilesUseCurrentWorldPhases(
        int column,
        int expected,
        int first,
        int second,
        int third)
    {
        Assert.Equal(
            expected,
            OriginalFrameLayout.WindowTopTile(
                column,
                first,
                second,
                third));
    }

    [Fact]
    public void WindowFrameContainsEveryJunctionPhase()
    {
        var highestTile = Enumerable.Range(0, 4)
            .SelectMany(phase => new[]
            {
                OriginalFrameLayout.WindowTopTile(
                    8,
                    phase,
                    0,
                    0),
                OriginalFrameLayout.WindowTopTile(
                    19,
                    0,
                    phase,
                    0),
                OriginalFrameLayout.WindowTopTile(
                    30,
                    0,
                    0,
                    phase),
            })
            .Max();

        Assert.Equal(
            OriginalFrameLayout.WindowFrameTileCount - 1,
            highestTile);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 3)]
    [InlineData(14, 4)]
    [InlineData(15, 4)]
    [InlineData(16, 4)]
    [InlineData(17, 4)]
    [InlineData(22, 5)]
    [InlineData(23, 0)]
    public void WindowSideTilesMatchPlainLayout(
        int row,
        int expected)
    {
        Assert.Equal(
            expected,
            OriginalFrameLayout.WindowSideTile(row));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 3)]
    [InlineData(8, 4)]
    [InlineData(13, 5)]
    [InlineData(14, 0)]
    public void InsetTilesMatchSourceTable(
        int row,
        int expected)
    {
        Assert.Equal(
            expected,
            OriginalFrameLayout.InsetLeftTile(row));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 3)]
    [InlineData(15, 4)]
    [InlineData(21, 5)]
    [InlineData(22, 0)]
    public void CombatSideTilesMatchSourceTable(
        int row,
        int expected)
    {
        Assert.Equal(
            expected,
            OriginalFrameLayout.CombatSideTile(row));
    }

    [Theory]
    [InlineData(8, 0)]
    [InlineData(9, 3)]
    [InlineData(15, 5)]
    [InlineData(17, 3)]
    [InlineData(19, 5)]
    [InlineData(20, 0)]
    [InlineData(22, 5)]
    public void SheetSideTilesMatchSourceTable(
        int row,
        int expected)
    {
        Assert.Equal(
            expected,
            OriginalFrameLayout.SheetSideTile(row));
    }

    [Theory]
    [InlineData(9, 3)]
    [InlineData(14, 4)]
    [InlineData(15, 5)]
    [InlineData(16, 0)]
    [InlineData(17, 3)]
    [InlineData(19, 5)]
    public void SheetDividerTilesMatchSourceTable(
        int row,
        int expected)
    {
        Assert.Equal(
            expected,
            OriginalFrameLayout.SheetDividerTile(row));
    }
}
