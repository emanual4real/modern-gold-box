using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

public sealed class TextWindowPagerTests
{
    [Fact]
    public void PagesWrappedTextAndAdvancesInOrder()
    {
        var pager = new TextWindowPager(4, 2);

        Assert.True(
            pager.Write(
                "one two three four five"));
        Assert.Equal(
            "one\ntwo",
            pager.CurrentPage);

        Assert.True(pager.Advance());
        Assert.Equal(
            "thre\ne",
            pager.CurrentPage);

        Assert.True(pager.Advance());
        Assert.Equal(
            "four\nfive",
            pager.CurrentPage);
        Assert.False(pager.Advance());
    }

    [Fact]
    public void ClearAndNewLineFollowSourceCursorBehavior()
    {
        var pager = new TextWindowPager(12, 2);

        pager.Write("first");
        pager.NewLine();
        pager.Write("second");
        Assert.Equal(
            "first\nsecond",
            pager.CurrentPage);

        pager.Write(
            " replacement",
            clearFirst: true);
        // textrend.pas:377-404 prints the source's own leading space.
        Assert.Equal(
            " replacement",
            pager.CurrentPage);
    }

    [Fact]
    public void NewLineAfterAFullRowLeavesAnEmptyRow()
    {
        // eclvm.pas:EclPrintReturn, lines 1602-1613, after
        // textrend.pas:DisplayMessageWindow has wrapped the full row.
        var pager = new TextWindowPager(9, 4);

        pager.Write("full row.", true);
        pager.NewLine();
        pager.Write("next");

        Assert.Equal("full row.\n\nnext", pager.CurrentPage);
    }

    [Fact]
    public void AMessageWhoseFirstWordDoesNotFitStartsANewRow()
    {
        // textrend.pas:DisplayMessageWindow, lines 372-394: ECL2 57 prints
        // "...MAY PURCHASE" and then "EQUIPMENT ..." with no space.
        var pager = new TextWindowPager(38, 6);

        pager.Write("FIND SHOPS WHERE YOU MAY PURCHASE", true);
        pager.Write("EQUIPMENT TO AID IN YOUR ADVENTURE.");

        Assert.Equal(
            "FIND SHOPS WHERE YOU MAY PURCHASE\n" +
            "EQUIPMENT TO AID IN YOUR ADVENTURE.",
            pager.CurrentPage);
    }

    [Fact]
    public void AMessageWhoseFirstWordFitsContinuesTheRow()
    {
        var pager = new TextWindowPager(38, 6);

        pager.Write("ABC", true);
        pager.Write("DEF GHI");

        Assert.Equal("ABCDEF GHI", pager.CurrentPage);
    }
}
