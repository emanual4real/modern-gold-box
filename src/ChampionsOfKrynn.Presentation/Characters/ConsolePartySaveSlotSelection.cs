namespace ChampionsOfKrynn.Presentation.Characters;

public static class ConsolePartySaveSlotSelection
{
    public static char? Read(TextReader input, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        while (true)
        {
            output.Write("Save slot A-J, or Enter to cancel: ");
            var response = input.ReadLine();
            if (response is null || string.IsNullOrWhiteSpace(response))
                return null;

            var normalized = response.Trim().ToUpperInvariant();
            if (normalized.Length == 1 && normalized[0] is >= 'A' and <= 'J')
                return normalized[0];

            output.WriteLine("Choose a save slot from A through J.");
        }
    }
}
