using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

public sealed class MessageWindowTests
{
    // Every glyph is a solid block, so a cell shows whether a character was put in it.
    private static CanvasText Text() => new(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());

    private static bool Filled(IndexedCanvas canvas, int column, int row) => canvas[column * 8, row * 8] != 0;

    // textrend.pas:323: a character, then a pause; the page grows as the time passes.
    [Fact]
    public void ADelayRevealsAPageACharacterAtATime()
    {
        var canvas = new IndexedCanvas(320, 200);
        var window = new MessageWindow(Text()) { CharacterDelayMilliseconds = 10 };

        window.Print(canvas, 0, 0, 9, 3, 15, 0, true, "abc");

        Assert.True(window.IsRevealing);
        Assert.False(Filled(canvas, 0, 0));
        window.Advance(canvas, 25);
        Assert.True(Filled(canvas, 1, 0));
        Assert.False(Filled(canvas, 2, 0));
        window.Advance(canvas, 5);
        Assert.True(Filled(canvas, 2, 0));
        Assert.False(window.IsRevealing);
    }

    // textrend.pas:DisplayMessageWindow (308-387): a word that does not fit the line starts the next one.
    [Fact]
    public void AWordThatDoesNotFitWrapsToTheNextRow()
    {
        var canvas = new IndexedCanvas(320, 200);
        var window = new MessageWindow(Text());

        window.Print(canvas, 0, 0, 9, 3, 15, 0, true, "hello world");

        Assert.True(Filled(canvas, 4, 0));
        Assert.False(Filled(canvas, 6, 0));
        Assert.True(Filled(canvas, 0, 1));
        Assert.True(Filled(canvas, 4, 1));
        Assert.False(Filled(canvas, 5, 1));
        Assert.Equal((5, 1), (window.Column, window.Row));
        Assert.False(window.IsWaiting);
    }

    // textrend.pas:343-352: past the bottom the window asks for a key, is cleared, and the text goes on from its top.
    [Fact]
    public void TextPastTheBottomWaitsForAKeyAndContinuesInACleanWindow()
    {
        var canvas = new IndexedCanvas(320, 200);
        var window = new MessageWindow(Text());

        window.Print(canvas, 0, 0, 5, 1, 15, 0, true, "aaaaa bbbbb ccccc");

        Assert.True(window.IsWaiting);
        Assert.True(Filled(canvas, 0, 0));
        Assert.True(Filled(canvas, 0, 1));
        // The prompt on the message row, in light magenta (13).
        Assert.Equal(13, canvas[0, 24 * 8 + 0]);

        window.Continue(canvas);

        Assert.False(window.IsWaiting);
        Assert.True(Filled(canvas, 0, 0));
        Assert.False(Filled(canvas, 0, 1));
    }

    // textrend.pas:366-370: when the line ends at the right edge the cursor goes to the next row.
    [Fact]
    public void TheCursorWrapsWhenTheTextEndsAtTheRightEdge()
    {
        var canvas = new IndexedCanvas(320, 200);
        var window = new MessageWindow(Text());

        window.Print(canvas, 2, 2, 6, 5, 15, 0, true, "abcde");

        Assert.Equal((2, 3), (window.Column, window.Row));
    }

    [Fact]
    public void TheCursorOutsideTheWindowStartsAtItsCorner()
    {
        var canvas = new IndexedCanvas(320, 200);
        var window = new MessageWindow(Text()) { Column = 30, Row = 20 };

        window.Print(canvas, 2, 2, 8, 5, 15, 0, false, "ab");

        Assert.True(Filled(canvas, 2, 2));
        Assert.Equal((4, 2), (window.Column, window.Row));
    }
}
