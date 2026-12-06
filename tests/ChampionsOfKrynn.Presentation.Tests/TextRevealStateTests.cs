using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class TextRevealStateTests
{
    [Fact]
    public void RevealsAtFractionalConfiguredRate()
    {
        var reveal = new TextRevealState(2.5);
        reveal.SetText("abcdef");

        reveal.Advance(0.2);
        Assert.Equal(string.Empty, reveal.VisibleText);
        reveal.Advance(0.2);
        Assert.Equal("a", reveal.VisibleText);
        reveal.Advance(2);
        Assert.Equal("abcdef", reveal.VisibleText);
        Assert.True(reveal.Complete);
    }

    [Fact]
    public void NewTextRestartsRevealAndCanBeSkipped()
    {
        var reveal = new TextRevealState(10);
        reveal.SetText("old");
        reveal.Advance(0.2);
        Assert.Equal("ol", reveal.VisibleText);

        reveal.SetText("new text");
        Assert.Equal(string.Empty, reveal.VisibleText);
        reveal.CompleteImmediately();
        Assert.Equal("new text", reveal.VisibleText);
    }
}
