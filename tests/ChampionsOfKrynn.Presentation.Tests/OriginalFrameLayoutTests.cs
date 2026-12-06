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
}
