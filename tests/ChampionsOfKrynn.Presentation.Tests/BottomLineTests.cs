using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// menucore.pas:ClearBottomLine (lines 437-440) and
// textrend.pas:PrintSpaces (lines 306-313).
public sealed class BottomLineTests
{
    [Fact]
    public void ClearPaintsFortyBlackSpacesFromColumnZeroOnThePromptRow()
    {
        var screen = new RecordingScreen();

        BottomLine.Clear(screen);

        var write = Assert.Single(screen.Writes);
        Assert.Equal(0, write.Column);
        Assert.Equal(24, write.Row);
        Assert.Equal(0, write.Foreground);
        Assert.Equal(0, write.Background);
        Assert.Equal(new string(' ', 40), write.Text);
    }

    private sealed class RecordingScreen : ITextScreen
    {
        public List<(int Column, int Row, byte Foreground, byte Background, string Text)> Writes { get; } = [];

        public void Clear() => throw new InvalidOperationException();

        public void ClearArea(int left, int top, int width, int height) =>
            throw new InvalidOperationException();

        public void Write(int column, int row, byte foreground, byte background, string text) =>
            Writes.Add((column, row, foreground, background, text));
    }
}
