using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

public sealed class TextWindowLayoutTests
{
    [Fact]
    public void WrapsAtSourceWordBoundaries()
    {
        // "enters, then " is one column too wide: textrend.pas:385 counts the trailing space of "then".
        var layout = new TextWindowLayout();

        Assert.Equal(
            ["Your party", "enters,", "then waits."],
            layout.Wrap(
                "Your party enters, then waits.",
                12));
    }

    [Fact]
    public void KeepsBreakCharactersJoinedToTheFollowingText()
    {
        // textrend.pas:382-389 ends a token after a break character,
        // and PrintCharInWindow (lines 347-354) prints source
        // characters verbatim, so no space is inserted.
        var layout = new TextWindowLayout();

        Assert.Equal(
            ["YOU HAVE 2,100 STEEL PIECES."],
            layout.Wrap(
                "YOU HAVE 2,100 STEEL PIECES.",
                38));
    }

    // textrend.pas:385-389 counts a word's trailing space in the width test, and the fallback for a word that only just fits never runs, so
    // a word ending on the right column before a space goes to the next line.
    [Fact]
    public void WordEndingOnTheRightColumnBeforeASpaceWraps()
    {
        var layout = new TextWindowLayout();

        Assert.Equal(["abcd", "efgh ij"], layout.Wrap("abcd efgh ij", 9));
        Assert.Equal(["abcd efgh"], layout.Wrap("abcd efgh", 9));
    }

    [Fact]
    public void SplitsWordsWiderThanWindow()
    {
        var layout = new TextWindowLayout();

        Assert.Equal(
            ["abcdef", "ghij"],
            layout.Wrap(
                "abcdefghij",
                6));
    }
}
