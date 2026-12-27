using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

public sealed class TextWindowFlowTests
{
    [Fact]
    public void SecondCallContinuesFromTheFirstCallsCursor()
    {
        // postcbt.pas:LootMenu, lines 499-502: the notice clears the
        // window 1,17-38,22; the question does not, so DisplayMessageWindow
        // (textrend.pas:356-363) goes on at the column the notice left.
        var cursor = new TextWindowCursor();

        var notice = TextWindowFlow.Flow(
            "There is still treasure left.  ", 1, 17, 38, 22, true, cursor);
        Assert.Equal(32, cursor.Column);
        Assert.Equal(17, cursor.Row);
        var question = TextWindowFlow.Flow(
            "Do you want to go back and claim your treasure?",
            1, 17, 38, 22, false, cursor);

        Assert.Equal(
            [new TextWindowRun(1, 17, "There is still treasure left.  ")],
            notice);
        Assert.Equal(
            [
                new TextWindowRun(32, 17, "Do you "),
                new TextWindowRun(1, 18, "want to go back and claim your "),
                new TextWindowRun(1, 19, "treasure?"),
            ],
            question);
    }

    [Fact]
    public void ClearingCallStartsAtTheWindowTopLeft()
    {
        // postcbt.pas:687-690: the cursor is set to 2,6, but clearFirst
        // (textrend.pas:360-363) moves it to 2,5. The window is 36 wide.
        var cursor = new TextWindowCursor { Column = 2, Row = 6 };

        var runs = TextWindowFlow.Flow(
            "The monsters rejoice for the party has been destroyed",
            2, 5, 37, 22, true, cursor);

        Assert.Equal(
            [
                new TextWindowRun(2, 5, "The monsters rejoice for the party "),
                new TextWindowRun(2, 6, "has been destroyed"),
            ],
            runs);
    }

    [Fact]
    public void WordEndingOnTheRightColumnBeforeASpaceWraps()
    {
        // textrend.pas:385-391: the width test counts the word's trailing
        // space, and the inner "= lrCol" branch (lines 386-389) sits under
        // "> lrCol", so it never runs: "efgh" would end on column 9 but
        // moves to the next row.
        var cursor = new TextWindowCursor();

        var runs = TextWindowFlow.Flow("abcd efgh ij", 1, 1, 9, 5, true, cursor);

        Assert.Equal(
            [
                new TextWindowRun(1, 1, "abcd "),
                new TextWindowRun(1, 2, "efgh ij"),
            ],
            runs);
    }

    // textrend.pas:395-401: text past the bottom row waits for a key, then goes on from the top of the cleared window.
    [Fact]
    public void TextPastTheBottomStartsAClearedPage()
    {
        var cursor = new TextWindowCursor();

        var pages = TextWindowFlow.FlowPages("abcd efgh ij", 1, 1, 6, 2, true, cursor);

        Assert.Equal([false, true], pages.Select(page => page.ClearBefore));
        Assert.Equal([new TextWindowRun(1, 1, "abcd "), new TextWindowRun(1, 2, "efgh ")], pages[0].Runs);
        Assert.Equal([new TextWindowRun(1, 1, "ij")], pages[1].Runs);
        Assert.Equal((3, 1), (cursor.Column, cursor.Row));
    }
}
