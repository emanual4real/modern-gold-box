using ChampionsOfKrynn.Console;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class TextReaderWriterTerminalTests
{
    [Fact]
    public void AdaptsReaderAndWriterWithoutOwningGameRules()
    {
        var output = new StringWriter();
        var terminal = new TextReaderWriterTerminal(
            new StringReader("answer"),
            output);

        terminal.Write("prompt: ");
        var answer = terminal.ReadLine();
        terminal.WriteLine("done");

        Assert.Equal("answer", answer);
        Assert.Equal(
            "prompt: done" + Environment.NewLine,
            output.ToString());
    }
}
