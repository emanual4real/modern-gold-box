using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// menucore.pas:YesNoMenu on the shared horizontal menu (DKK 995-1005).
public sealed class YesNoPromptTests
{
    private const string Question = "Overwrite HERO? ";

    private static (YesNoPrompt Prompt, IndexedCanvas Canvas) Open(int defaultChoice = 1)
    {
        var canvas = new IndexedCanvas(320, 200);
        var prompt = new YesNoPrompt(new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        prompt.Open(canvas, Question, defaultChoice);
        return (prompt, canvas);
    }

    [Theory]
    [InlineData('Y', true)]
    [InlineData('N', false)]
    [InlineData('y', true)]
    public void AnInitialEndsTheMenu(char key, bool expected)
    {
        var (prompt, canvas) = Open();

        Assert.Equal(expected, prompt.PressKey(canvas, key, false));
        Assert.False(prompt.IsOpen);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(0, true)]
    public void EnterChoosesTheDefault(int defaultChoice, bool expected)
    {
        var (prompt, canvas) = Open(defaultChoice);

        Assert.Equal(expected, prompt.PressKey(canvas, '\r', false));
    }

    [Fact]
    public void LeftMovesToYesAndEnterChoosesIt()
    {
        var (prompt, canvas) = Open(1);

        Assert.Null(prompt.PressKey(canvas, (char)75, true));
        Assert.True(prompt.PressKey(canvas, '\r', false));
    }

    // menucore.pas:YesNoMenu loops on any other extended key, Escape included.
    [Theory]
    [InlineData(27)]
    [InlineData(72)]
    public void EscapeAndOtherExtendedKeysAskAgain(int scanCode)
    {
        var (prompt, canvas) = Open();

        Assert.Null(prompt.PressKey(canvas, (char)scanCode, true));
        Assert.True(prompt.IsOpen);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(4, false)]
    public void AClickOnAWordChoosesIt(int offset, bool expected)
    {
        var (prompt, canvas) = Open(1);

        Assert.Equal(expected, prompt.PressClick(canvas, Question.Length + offset, 24));
    }
}
