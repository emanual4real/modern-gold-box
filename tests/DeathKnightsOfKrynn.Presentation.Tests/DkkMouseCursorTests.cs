using DeathKnightsOfKrynn.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

// gdconsts.pas:2394-2399 cursorMaskEga, set by gameinit.pas:69-74 with the hot spot at 0,0: a white arrow with a black edge.
public sealed class DkkMouseCursorTests
{
    private static string Row(int row) =>
        new(Enumerable.Range(0, 16).Select(column =>
            !DkkMouseCursor.Arrow.Covers(column, row) ? '.'
            : DkkMouseCursor.Arrow.Apply(column, row, 7, 15) == 15 ? 'W' : 'B').ToArray());

    [Fact]
    public void TheArrowIsWhiteWithABlackEdgeAndItsTipAtTheHotSpot()
    {
        Assert.Equal((0, 0), (DkkMouseCursor.Arrow.HotX, DkkMouseCursor.Arrow.HotY));
        Assert.Equal("BB..............", Row(0));
        Assert.Equal("BWB.............", Row(1));
        Assert.Equal("BWWWWWWWB.......", Row(7));
        Assert.Equal("BWWWWWBBBB......", Row(9));
        Assert.Equal("......BBB.......", Row(15)); // the foot of the tail
    }
}
