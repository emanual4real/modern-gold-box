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
