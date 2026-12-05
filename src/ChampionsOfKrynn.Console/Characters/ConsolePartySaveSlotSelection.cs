using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Console.Characters;

public static class ConsolePartySaveSlotSelection
{
    public static char? Read(
        TextReader input,
        TextWriter output) =>
        Read(new TextReaderWriterTerminal(input, output));

    public static char? Read(ITextTerminal terminal)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        while (true)
        {
            terminal.Write("Save slot A-J, or Enter to cancel: ");
            var response = terminal.ReadLine();
            if (response is null || string.IsNullOrWhiteSpace(response))
                return null;

            var normalized = response.Trim().ToUpperInvariant();
            if (normalized.Length == 1 && normalized[0] is >= 'A' and <= 'J')
                return normalized[0];

            terminal.WriteLine("Choose a save slot from A through J.");
        }
    }
}
