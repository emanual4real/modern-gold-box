namespace ChampionsOfKrynn.Presentation.Characters;

public static class ConsolePartyLoadSlotSelection
{
    public static char? Read(IReadOnlyList<char> slots, TextReader input, TextWriter output, string cancelDestination)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        if (slots.Count == 0) return null;

        output.WriteLine("Saved games:");
        for (var index = 0; index < slots.Count; index++)
            output.WriteLine($"  {index + 1}: {slots[index]}");

        while (true)
        {
            output.Write($"Load number or slot letter, or Enter for {cancelDestination}: ");
            var response = input.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(response)) return null;
            if (int.TryParse(response, out var selected) && selected >= 1 && selected <= slots.Count)
                return slots[selected - 1];
            if (response.Length == 1 && slots.Contains(char.ToUpperInvariant(response[0])))
                return char.ToUpperInvariant(response[0]);
            output.WriteLine("Choose a listed saved game.");
        }
    }
}
