using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Console;

public sealed class TextWriterOutput : ITextOutput
{
    private readonly TextWriter output;

    public TextWriterOutput(TextWriter output)
    {
        this.output =
            output ?? throw new ArgumentNullException(nameof(output));
    }

    public void Write(string text) => output.Write(text);

    public void WriteLine(string? text = null) =>
        output.WriteLine(text);
}
