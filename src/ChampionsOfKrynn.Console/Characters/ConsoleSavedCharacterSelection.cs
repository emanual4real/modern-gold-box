using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Console.Characters;

public static class ConsoleSavedCharacterSelection
{
    public static string? Read(
        IReadOnlyList<string> fileStems,
        TextReader input,
        TextWriter output,
        string cancelDescription) =>
        Read(
            fileStems,
            new TextReaderWriterTerminal(input, output),
            cancelDescription);

    public static string? Read(
        IReadOnlyList<string> fileStems,
        ITextTerminal terminal,
        string cancelDescription)
    {
        ArgumentNullException.ThrowIfNull(fileStems);
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentException.ThrowIfNullOrWhiteSpace(cancelDescription);
        if (fileStems.Count == 0) return null;

        terminal.WriteLine("Saved characters:");
        for (var index = 0; index < fileStems.Count; index++)
        {
            terminal.WriteLine($"  {index + 1}: {fileStems[index]}");
        }

        while (true)
        {
            terminal.Write($"Load number, or Enter for {cancelDescription}: ");
            var response = terminal.ReadLine();
            if (response is null || string.IsNullOrWhiteSpace(response)) return null;
            if (int.TryParse(response.Trim(), out var selected) &&
                selected >= 1 && selected <= fileStems.Count)
            {
                return fileStems[selected - 1];
            }

            terminal.WriteLine("Choose a listed save.");
        }
    }
}
