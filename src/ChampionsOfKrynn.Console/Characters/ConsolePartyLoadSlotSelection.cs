using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Console.Characters;

public static class ConsolePartyLoadSlotSelection
{
    public static char? Read(
        IReadOnlyList<char> slots,
        TextReader input,
        TextWriter output,
        string cancelDestination) =>
        Read(
            slots,
            new TextReaderWriterTerminal(input, output),
            cancelDestination);

    public static char? Read(
        IReadOnlyList<char> slots,
        ITextTerminal terminal,
        string cancelDestination)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(terminal);
        if (slots.Count == 0) return null;

        terminal.WriteLine("Saved games:");
        for (var index = 0; index < slots.Count; index++)
            terminal.WriteLine($"  {index + 1}: {slots[index]}");

        while (true)
        {
            terminal.Write($"Load number or slot letter, or Enter for {cancelDestination}: ");
            var response = terminal.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(response)) return null;
            if (int.TryParse(response, out var selected) && selected >= 1 && selected <= slots.Count)
                return slots[selected - 1];
            if (response.Length == 1 && slots.Contains(char.ToUpperInvariant(response[0])))
                return char.ToUpperInvariant(response[0]);
            terminal.WriteLine("Choose a listed saved game.");
        }
    }
}
