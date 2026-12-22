using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

public sealed class MessagePromptTests
{
    private static CanvasText Text() => new(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());

    private static bool RowHasText(IndexedCanvas canvas, int row)
    {
        for (var x = 0; x < 320; x++)
        {
            if (canvas[x, row * 8] != 0)
            {
                return true;
            }
        }
        return false;
    }

    // textrend.pas:ReadString (389-422): typed characters, Backspace, and the reply in upper case on Enter.
    [Fact]
    public void AStringIsTypedCorrectedAndReturnedInUpperCase()
    {
        var canvas = new IndexedCanvas(320, 200);
        var prompt = new StringPrompt(Text());
        prompt.Begin(canvas, "Name: ", 13, 0, 8);

        Assert.True(RowHasText(canvas, 24));
        Assert.Null(prompt.PressKey(canvas, 'a', false));
        Assert.Null(prompt.PressKey(canvas, 'b', false));
        Assert.Null(prompt.PressKey(canvas, '\b', false));
        Assert.Null(prompt.PressKey(canvas, 'c', false));
        Assert.Equal("AC", prompt.PressKey(canvas, '\r', false));
        Assert.False(RowHasText(canvas, 24));
    }

    // textrend.pas:400: no more than maxLen characters.
    [Fact]
    public void TheLengthIsLimited()
    {
        var canvas = new IndexedCanvas(320, 200);
        var prompt = new StringPrompt(Text());
        prompt.Begin(canvas, "? ", 13, 0, 2);

        foreach (var key in "abcd")
        {
            prompt.PressKey(canvas, key, false);
        }

        Assert.Equal("AB", prompt.PressKey(canvas, '\r', false));
    }

    // textrend.pas:413-419: Escape ends the line like Enter and keeps what was typed (a source defect, kept).
    [Fact]
    public void EscapeReturnsWhatWasTyped()
    {
        var canvas = new IndexedCanvas(320, 200);
        var prompt = new StringPrompt(Text());
        prompt.Begin(canvas, "? ", 13, 0, 5);
        prompt.PressKey(canvas, 'x', false);

        Assert.Equal("X", prompt.PressKey(canvas, '\u001b', false));
    }

    // textrend.pas:424-437: asks again until the reply is a number; 65536 is allowed and wraps in the Word.
    [Fact]
    public void ANumberIsAskedForAgainUntilItIsValid()
    {
        var canvas = new IndexedCanvas(320, 200);
        var prompt = new NumberPrompt(Text());
        prompt.Begin(canvas, "How many? ", 13, 0);

        prompt.PressKey(canvas, 'x', false);
        Assert.Null(prompt.PressKey(canvas, '\r', false));
        Assert.True(prompt.IsOpen);
        prompt.PressKey(canvas, '4', false);
        prompt.PressKey(canvas, '2', false);

        Assert.Equal((ushort)42, prompt.PressKey(canvas, '\r', false));
    }

    [Theory]
    [InlineData("12", 12L)]
    [InlineData("  7", 7L)]
    [InlineData("$1F", 31L)]
    [InlineData("65536", 65536L)]
    [InlineData("65537", null)]
    [InlineData("-1", null)]
    [InlineData("", null)]
    [InlineData("1x", null)]
    public void NumbersAreReadAsValReadsThem(string reply, long? expected) =>
        Assert.Equal(expected, NumberPrompt.Parse(reply));

    // textrend.pas:480-486: PrintAndPause shows the message for textDelay * 100 ms, then clears the row.
    [Fact]
    public void PrintAndPauseClearsTheRowAfterTheDelay()
    {
        var canvas = new IndexedCanvas(320, 200);
        var pause = new MessagePause(Text());

        pause.PrintAndPause(canvas, "not here", 14, 0);

        Assert.True(RowHasText(canvas, 24));
        Assert.False(pause.Advance(canvas, 399));
        Assert.True(RowHasText(canvas, 24));
        Assert.True(pause.Advance(canvas, 1));
        Assert.False(RowHasText(canvas, 24));
        Assert.False(pause.IsWaiting);
    }

    // textrend.pas:439-447: DisplayAndPause leaves the message and waits for a key.
    [Fact]
    public void DisplayAndPauseWaitsForAKeyAndLeavesTheMessage()
    {
        var canvas = new IndexedCanvas(320, 200);
        var pause = new MessagePause(Text());

        pause.DisplayAndPause(canvas, 14, 0, "Press");
        Assert.True(pause.IsWaiting);
        pause.PressKey();

        Assert.False(pause.IsWaiting);
        Assert.True(RowHasText(canvas, 24));
    }

    // textrend.pas:488-491: PauseOnly waits and draws nothing.
    [Fact]
    public void PauseOnlyDrawsNothing()
    {
        var canvas = new IndexedCanvas(320, 200);
        var pause = new MessagePause(Text());

        pause.PauseOnly();

        Assert.True(pause.IsWaiting);
        Assert.True(pause.Advance(canvas, 400));
        Assert.False(RowHasText(canvas, 24));
    }
}
