namespace ModernGoldBox.Presentation.Tests;

// cursorMaskEga (CoK gdconsts.pas:1115-1120, DKK 2394-2399), set by gameinit.pas with the hot spot at 0,0: a white arrow with a black edge.
public sealed class ArrowCursorTests
{
    private static string Row(int row) =>
        new(Enumerable.Range(0, 16).Select(column =>
            !ArrowCursor.Mask.Covers(column, row) ? '.'
            : ArrowCursor.Mask.Apply(column, row, 7, 15) == 15 ? 'W' : 'B').ToArray());

    [Fact]
    public void TheArrowIsWhiteWithABlackEdgeAndItsTipAtTheHotSpot()
    {
        Assert.Equal((0, 0), (ArrowCursor.Mask.HotX, ArrowCursor.Mask.HotY));
        Assert.Equal("BB..............", Row(0));
        Assert.Equal("BWB.............", Row(1));
        Assert.Equal("BWWWWWWWB.......", Row(7));
        Assert.Equal("BWWWWWBBBB......", Row(9));
        Assert.Equal("......BBB.......", Row(15)); // the foot of the tail
    }
}
