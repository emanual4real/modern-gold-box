using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Console;

public sealed class ConsoleTextScreen(
    TextWriter output) : ITextScreen
{
    private readonly TextWriter output =
        output ?? throw new ArgumentNullException(nameof(output));

    public void Clear()
    {
    }

    public void ClearArea(
        int left,
        int top,
        int width,
        int height)
    {
    }

    public void Write(
        int column,
        int row,
        byte foreground,
        byte background,
        string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        output.Write(text);
    }
}
