using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// menucore.pas:MenuHorizontal on the shared horizontal menu: the party save slots and the Knight promotion words.
public sealed class WordsPromptTests
{
    private const string Query = "Save Which Game: ";

    private static (WordsPrompt Prompt, IndexedCanvas Canvas) Open(int current = 0)
    {
        var canvas = new IndexedCanvas(320, 200);
        var prompt = new WordsPrompt(new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        prompt.Open(canvas, Query, ["A", "B", "C", "D"], current);
        return (prompt, canvas);
    }

    [Fact]
    public void ALetterChoosesItsSlot()
    {
        var (prompt, canvas) = Open();

        var answer = prompt.PressKey(canvas, 'C', false);

        Assert.Equal(2, answer.Chosen);
        Assert.False(prompt.IsOpen);
    }

    [Fact]
    public void EnterChoosesTheHighlightedSlot()
    {
        var (prompt, canvas) = Open(3);

        Assert.Equal(3, prompt.PressKey(canvas, '\r', false).Chosen);
    }

    [Fact]
    public void RightMovesAndEnterChoosesTheNext()
    {
        var (prompt, canvas) = Open();

        Assert.False(prompt.PressKey(canvas, (char)77, true).Ended);
        Assert.Equal(1, prompt.PressKey(canvas, '\r', false).Chosen);
    }

    [Fact]
    public void EscapeCancels()
    {
        var (prompt, canvas) = Open();

        Assert.True(prompt.PressKey(canvas, (char)27, true).Cancelled);
    }

    [Fact]
    public void UpDoesNothingAndTheMenuStaysOpen()
    {
        var (prompt, canvas) = Open();

        Assert.False(prompt.PressKey(canvas, (char)72, true).Ended);
        Assert.True(prompt.IsOpen);
    }

    [Fact]
    public void AClickOnAWordChoosesIt()
    {
        var (prompt, canvas) = Open();

        // Words are one letter apart by a space: A at Query.Length, B two columns on.
        Assert.Equal(1, prompt.PressClick(canvas, Query.Length + 2, 24).Chosen);
    }
}
