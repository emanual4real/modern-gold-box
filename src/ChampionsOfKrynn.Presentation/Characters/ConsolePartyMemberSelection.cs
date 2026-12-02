using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Presentation.Characters;

public static class ConsolePartyMemberSelection
{
    public static Character? Read(Party party, TextReader input, TextWriter output, string title, string prompt)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        if (party.Members.Count == 0) return null;

        output.WriteLine(title);
        for (var index = 0; index < party.Members.Count; index++)
        {
            output.WriteLine($"  {index + 1}: {party.Members[index].Identity.Name}");
        }

        while (true)
        {
            output.Write(prompt);
            var response = input.ReadLine();
            if (response is null || string.IsNullOrWhiteSpace(response)) return null;
            if (int.TryParse(response.Trim(), out var selected) &&
                selected >= 1 && selected <= party.Members.Count)
            {
                return party.Members[selected - 1];
            }

            output.WriteLine("Choose a party member.");
        }
    }
}
