using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Console;

public sealed class TextReaderWriterTerminal : ITextTerminal
{
    private readonly TextReader input;
    private readonly TextWriter output;

    public TextReaderWriterTerminal(
        TextReader input,
        TextWriter output)
    {
        this.input =
            input ?? throw new ArgumentNullException(nameof(input));
        this.output =
            output ?? throw new ArgumentNullException(nameof(output));
    }

    public string? ReadLine() => input.ReadLine();

    public void Write(string text) =>
        output.Write(text);

    public void WriteLine(string? text = null) =>
        output.WriteLine(text);
}
