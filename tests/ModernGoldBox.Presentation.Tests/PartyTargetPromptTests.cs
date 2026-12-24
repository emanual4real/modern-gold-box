using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

// DKK charhlp.pas:1685-1713, viewchar.pas:682-703: Down and Up move the highlight, Escape gives up, Enter chooses.
public sealed class PartyTargetPromptTests
{
    private static (PartyTargetPrompt Prompt, IndexedCanvas Canvas) Open()
    {
        var canvas = new IndexedCanvas(320, 200);
        var prompt = new PartyTargetPrompt(new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        prompt.Open(canvas, "Trade with Whom?");
        return (prompt, canvas);
    }

    [Fact]
    public void EnterChoosesTheHighlightedMember()
    {
        var (prompt, canvas) = Open();
        Assert.Equal(PartyTargetAnswer.Select, prompt.PressKey(canvas, '\r', false));
    }

    [Fact]
    public void EscapeGivesTheChoiceUp()
    {
        var (prompt, canvas) = Open();
        Assert.Equal(PartyTargetAnswer.Cancel, prompt.PressKey(canvas, (char)27, true));
    }

    [Fact]
    public void DownAndUpMoveAndTheMenuStaysOpen()
    {
        var (prompt, canvas) = Open();
        Assert.Equal(PartyTargetAnswer.Next, prompt.PressKey(canvas, (char)80, true));
        Assert.True(prompt.IsOpen);
        Assert.Equal(PartyTargetAnswer.Previous, prompt.PressKey(canvas, (char)72, true));
        Assert.True(prompt.IsOpen);
    }
}
