using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Presentation.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.MainMenu;

public sealed class ConsoleMainMenu
{
    public void Run(
        GameLoopSession session,
        Party party,
        IRandom random,
        TextReader input,
        TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        while (session.Phase != GameLoopPhase.Ended)
        {
            if (session.Phase == GameLoopPhase.CharacterGeneration)
            {
                if (party.Members.Count >= Party.MaximumMembers)
                {
                    output.WriteLine("The party is full.");
                    session.ReturnToMainMenu();
                    continue;
                }

                var id = 1;
                while (party.Members.Any(member => member.Identity.Id.Value == id))
                {
                    id = checked(id + 1);
                }

                var character = new ConsoleCharacterCreation().Create(
                    new(id), random, input, output);
                if (character is not null)
                {
                    var failure = PartyAdditionPolicy.Check(party, character);
                    if (failure == PartyAdditionFailure.None)
                    {
                        party.Add(character);
                        party.Select(character.Identity.Id);
                        output.WriteLine($"{character.Identity.Name} joined the party. Not saved.");
                    }
                    else
                    {
                        output.WriteLine($"Character could not join the party: {failure}.");
                    }
                }
                session.ReturnToMainMenu();
                continue;
            }

            if (session.Phase != GameLoopPhase.MainMenu)
            {
                throw new InvalidOperationException(
                    $"The main menu cannot run during {session.Phase}.");
            }

            output.WriteLine("Main Menu");
            if (party.Members.Count > 0)
            {
                output.WriteLine($"Party: {string.Join(", ", party.Members.Select(member => member.Identity.Name))}");
            }
            output.WriteLine("1. Create New Character");
            output.WriteLine("2. Exit to DOS");
            output.Write("> ");

            switch (input.ReadLine()?.Trim())
            {
                case "1":
                    session.BeginCharacterCreation();
                    break;
                case "2":
                    if (party.Members.Count > 0 && !ConfirmExit(input, output))
                    {
                        break;
                    }
                    session.Quit();
                    break;
                case null:
                    if (party.Members.Count > 0)
                    {
                        output.WriteLine("Input ended; unsaved characters will be lost.");
                    }
                    session.Quit();
                    break;
                default:
                    output.WriteLine("Invalid selection.");
                    output.WriteLine();
                    break;
            }
        }

    }

    private static bool ConfirmExit(TextReader input, TextWriter output)
    {
        while (true)
        {
            output.Write("Characters are not saved. Exit anyway? (y/n): ");
            var answer = input.ReadLine()?.Trim();
            if (answer is null || answer.Equals("n", StringComparison.OrdinalIgnoreCase))
                return false;
            if (answer.Equals("y", StringComparison.OrdinalIgnoreCase))
                return true;
            output.WriteLine("Enter y or n.");
        }
    }
}
