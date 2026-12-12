using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class TextWindowLayoutTests
{
    [Fact]
    public void WrapsAtSourceWordBoundaries()
    {
        var layout = new TextWindowLayout();

        Assert.Equal(
            ["Your party", "enters, then", "waits."],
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
