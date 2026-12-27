using ModernGoldBox.Core.Camp;

namespace ModernGoldBox.Presentation.Tests;

// copyprot.pas:CopyProtection (CoK 50-106, DKK 33-89): a frame once, a fresh question after each wrong reply, three tries.
public sealed class JournalCheckScreenTests
{
    private readonly IndexedCanvas canvas = new(320, 200);
    private int asked;
    private int framed;

    private JournalCheckScreen Started()
    {
        var screen = new JournalCheckScreen(
            new CanvasText(new byte[CanvasText.GlyphCount * 8]),
            () => new JournalQuestion((byte)++asked, 1, 1, "WORD"),
            _ => framed++);
        screen.Start(canvas);
        return screen;
    }

    private bool? Reply(JournalCheckScreen screen, string word)
    {
        foreach (var letter in word)
        {
            Assert.Null(screen.PressKey(canvas, letter, false));
        }

        return screen.PressKey(canvas, '\r', false);
    }

    [Fact]
    public void TheRightWordPasses()
    {
        var screen = Started();
        Assert.True(Reply(screen, "word"));
        Assert.Equal(1, framed);
    }

    [Fact]
    public void ThreeWrongWordsFail()
    {
        var screen = Started();
        Assert.Null(Reply(screen, "no"));
        Assert.Null(Reply(screen, "no"));
        Assert.False(Reply(screen, "no"));
        Assert.Equal(3, asked);
        Assert.Equal(1, framed);
    }
}
