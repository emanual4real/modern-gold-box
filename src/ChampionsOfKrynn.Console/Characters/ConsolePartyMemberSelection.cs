using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Console.Characters;

public static class ConsolePartyMemberSelection
{
    public static Character? Read(
        Party party,
        TextReader input,
        TextWriter output,
        string title,
        string prompt,
        Character? defaultSelection = null) =>
        Read(
            party,
            new TextReaderWriterTerminal(input, output),
            title,
            prompt,
            defaultSelection);

    public static Character? Read(
        Party party,
        ITextTerminal terminal,
        string title,
        string prompt,
        Character? defaultSelection = null)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(terminal);
        if (party.Members.Count == 0) return null;

        terminal.WriteLine(title);
        for (var index = 0; index < party.Members.Count; index++)
        {
            terminal.WriteLine($"  {index + 1}: {party.Members[index].Identity.Name}");
        }

        while (true)
        {
            terminal.Write(prompt);
            var response = terminal.ReadLine();
            if (response is null) return null;
            if (string.IsNullOrWhiteSpace(response) &&
                defaultSelection is not null)
            {
                return defaultSelection;
            }
            if (string.IsNullOrWhiteSpace(response)) return null;
            if (response.Trim() == "0") return null;
            if (int.TryParse(response.Trim(), out var selected) &&
                selected >= 1 && selected <= party.Members.Count)
            {
                return party.Members[selected - 1];
            }

            terminal.WriteLine("Choose a party member.");
        }
    }
}
