using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Presentation.Camp;
using ChampionsOfKrynn.Presentation.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.MainMenu;

public sealed class ConsoleMainMenu(
    Func<CampSession, char, bool, string> saveParty,
    Func<IReadOnlyList<char>> discoverPartySaves,
    Func<char, CampSession> loadPartySave,
    Func<BaseItemCatalog>? loadItemCatalog = null)
{
    private readonly Func<CampSession, char, bool, string> saveParty =
        saveParty ?? throw new ArgumentNullException(nameof(saveParty));
    private readonly Func<IReadOnlyList<char>> discoverPartySaves =
        discoverPartySaves ?? throw new ArgumentNullException(nameof(discoverPartySaves));
    private readonly Func<char, CampSession> loadPartySave =
        loadPartySave ?? throw new ArgumentNullException(nameof(loadPartySave));

    private static readonly (string Label, MenuAction Action)[] EmptyPartyOptions =
    [
        ("Create New Character", MenuAction.Create),
        ("Add Character to Party", MenuAction.Add),
        ("Load Saved Game", MenuAction.Load),
        ("Initialize Mouse/Joystick", MenuAction.Unavailable),
        ("Exit to DOS", MenuAction.Exit),
    ];

    private static readonly (string Label, MenuAction Action)[] PartyOptions =
    [
        ("Create New Character", MenuAction.Create),
        ("Drop Character", MenuAction.Drop),
        ("Modify Character", MenuAction.Modify),
        ("View Character", MenuAction.View),
        ("Add Character to Party", MenuAction.Add),
        ("Remove Character from Party", MenuAction.Remove),
        ("Save Current Game", MenuAction.Save),
        ("Begin Adventuring", MenuAction.Unavailable),
        ("Exit to DOS", MenuAction.Exit),
    ];

    private static readonly (string Label, MenuAction Action)[] TrainingPartyOptions =
    [
        ("Create New Character", MenuAction.Create),
        ("Drop Character", MenuAction.Drop),
        ("Modify Character", MenuAction.Modify),
        ("Train Character", MenuAction.Train),
        ("Knight Change Classes", MenuAction.KnightPromotion),
        ("View Character", MenuAction.View),
        ("Add Character to Party", MenuAction.Add),
        ("Remove Character from Party", MenuAction.Remove),
        ("Save Current Game", MenuAction.Save),
        ("Begin Adventuring", MenuAction.Unavailable),
        ("Exit to DOS", MenuAction.Exit),
    ];

    public CampSession Run(
        GameLoopSession session,
        Party party,
        IRandom random,
        TextReader input,
        TextWriter output,
        Func<Character, string, bool, string> saveCharacter,
        Action<Character, string> deleteCharacter,
        Func<IReadOnlyList<string>> discoverCharacters,
        Func<Party, string, PartyAdditionFailure> addCharacter)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(saveCharacter);
        ArgumentNullException.ThrowIfNull(deleteCharacter);
        ArgumentNullException.ThrowIfNull(discoverCharacters);
        ArgumentNullException.ThrowIfNull(addCharacter);

        var campSession = new CampSession(party);
        while (session.Phase != GameLoopPhase.Ended)
        {
            if (session.Phase == GameLoopPhase.CharacterGeneration)
            {
                var id = 1;
                while (party.Members.Any(member => member.Identity.Id.Value == id))
                {
                    id = checked(id + 1);
                }

                var character = new ConsoleCharacterCreation().Create(
                    new(id), random, input, output);
                if (character is not null && SaveCharacter(character, output, saveCharacter))
                {
                    var failure = party.Members.Count >= Party.MaximumMembers
                        ? PartyAdditionFailure.PartyLimit
                        : PartyAdditionPolicy.Check(party, character);
                    if (failure == PartyAdditionFailure.None)
                    {
                        party.Add(character);
                        party.Select(character.Identity.Id);
                        output.WriteLine($"{character.Identity.Name} joined the party.");
                    }
                    else
                    {
                        output.WriteLine($"Character was saved but could not join the party: {failure}.");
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
            // chargen.pas:147-148: both training entries follow the training mask.
            var options = party.Members.Count == 0
                ? EmptyPartyOptions
                : session.TrainingMask > 0 ? TrainingPartyOptions : PartyOptions;
            for (var index = 0; index < options.Length; index++)
            {
                output.WriteLine($"{index + 1}. {options[index].Label}");
            }
            output.Write("> ");

            var selection = input.ReadLine()?.Trim();
            if (selection is null)
            {
                session.Quit();
                continue;
            }
            if (!int.TryParse(selection, out var selected) || selected < 1 || selected > options.Length)
            {
                output.WriteLine("Invalid selection.");
                output.WriteLine();
                continue;
            }

            var option = options[selected - 1];
            switch (option.Action)
            {
                case MenuAction.Create:
                    session.BeginCharacterCreation();
                    break;
                case MenuAction.Add:
                    AddCharacters(party, input, output, discoverCharacters, addCharacter);
                    break;
                case MenuAction.Remove:
                    RemoveCharacter(party, input, output, saveCharacter, deleteCharacter);
                    break;
                case MenuAction.Drop:
                    var character = ConsolePartyMemberSelection.Read(
                        party, input, output, "Drop which character?", "Character number, or Enter to cancel: ");
                    if (character is not null)
                        DropCharacter(party, character, input, output, deleteCharacter);
                    break;
                case MenuAction.Modify:
                    var modifiedCharacter = ConsolePartyMemberSelection.Read(
                        party, input, output, "Modify which character?", "Character number, or Enter to cancel: ");
                    if (modifiedCharacter is not null)
                    {
                        party.Select(modifiedCharacter.Identity.Id);
                        new ConsoleCharacterModification(loadItemCatalog).Run(
                            modifiedCharacter, input, output);
                    }
                    break;
                case MenuAction.Train:
                    var trainee = ConsolePartyMemberSelection.Read(
                        party, input, output, "Train which character?", "Character number, or Enter to cancel: ");
                    if (trainee is not null)
                    {
                        party.Select(trainee.Identity.Id);
                        // chargen.pas:1707: only the mask's low byte selects classes.
                        new ConsoleCharacterTraining().Run(
                            trainee, unchecked((byte)session.TrainingMask), random, input, output);
                    }
                    break;
                case MenuAction.KnightPromotion:
                    var petitioner = ConsolePartyMemberSelection.Read(
                        party, input, output, "Change which knight?", "Character number, or Enter to cancel: ");
                    if (petitioner is not null)
                    {
                        party.Select(petitioner.Identity.Id);
                        new ConsoleKnightPromotion().Run(petitioner, input, output);
                    }
                    break;
                case MenuAction.View:
                    var viewedCharacter = ConsolePartyMemberSelection.Read(
                        party, input, output, "View which character?", "Character number, or Enter to cancel: ");
                    if (viewedCharacter is not null)
                    {
                        party.Select(viewedCharacter.Identity.Id);
                        var equipmentStatsRecalculated = false;
                        while (true)
                        {
                            new ConsoleCampPresentation(input, output).WriteCharacter(viewedCharacter);
                            output.WriteLine("AC and THAC0 shown above are base values.");
                            if (equipmentStatsRecalculated)
                                ConsoleCharacterItems.WriteEquipmentEstimate(viewedCharacter, output);
                            output.Write("I for items, or Enter to return to the main menu: ");
                            var viewAction = input.ReadLine()?.Trim();
                            if (string.IsNullOrEmpty(viewAction)) break;
                            if (viewAction.Equals("I", StringComparison.OrdinalIgnoreCase))
                                equipmentStatsRecalculated = new ConsoleCharacterItems(loadItemCatalog).Run(viewedCharacter, input, output);
                            else
                                output.WriteLine("Choose I or Enter. Spell and money actions are not yet available.");
                        }
                    }
                    break;
                case MenuAction.Save:
                    SaveCurrentGame(campSession, input, output);
                    break;
                case MenuAction.Load:
                    var loaded = LoadSavedGame(input, output);
                    if (loaded is not null)
                    {
                        campSession = loaded;
                        party = loaded.Party;
                    }
                    break;
                case MenuAction.Unavailable:
                    output.WriteLine($"{option.Label} is not yet available.");
                    break;
                case MenuAction.Exit:
                    if (party.Members.Count > 0 && !ConfirmExit(input, output))
                    {
                        break;
                    }
                    session.Quit();
                    break;
                default:
                    throw new InvalidOperationException($"Unknown main menu action {option.Action}.");
            }
        }
        return campSession;
    }

    private enum MenuAction
    {
        Create,
        Add,
        Remove,
        Drop,
        Modify,
        Train,
        KnightPromotion,
        View,
        Save,
        Load,
        Unavailable,
        Exit,
    }

    private CampSession? LoadSavedGame(TextReader input, TextWriter output)
    {
        try
        {
            var slots = discoverPartySaves();
            if (slots.Count == 0)
            {
                output.WriteLine("No saved games found.");
                return null;
            }

            var slot = ConsolePartyLoadSlotSelection.Read(slots, input, output, "the main menu");
            if (slot is null) return null;
            var loaded = loadPartySave(slot.Value)
                ?? throw new InvalidOperationException("The selected save returned no session.");
            if (loaded.Party.Members.Count == 0 || loaded.Party.Current is null)
                throw new InvalidDataException("The selected save contains no selected party member.");
            output.WriteLine($"Loaded party save {slot}.");
            return loaded;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException or FormatException or
                System.Text.Json.JsonException or ArgumentException or InvalidOperationException or OverflowException)
        {
            output.WriteLine($"Load failed: {exception.Message}");
            return null;
        }
    }

    private void SaveCurrentGame(CampSession campSession, TextReader input, TextWriter output)
    {
        var slot = ConsolePartySaveSlotSelection.Read(input, output);
        if (slot is null) return;
        try
        {
            string path;
            try
            {
                path = saveParty(campSession, slot.Value, false);
            }
            catch (PartySaveConflictException)
            {
                if (!Confirm(input, output, $"Overwrite saved game {slot}? (y/n): "))
                {
                    output.WriteLine("Save canceled.");
                    return;
                }
                path = saveParty(campSession, slot.Value, true);
            }
            output.WriteLine($"Saved party to {path}.");
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException or
                ArgumentException or InvalidOperationException or OverflowException)
        {
            output.WriteLine($"Save failed: {exception.Message}");
        }
    }

    private static void RemoveCharacter(
        Party party,
        TextReader input,
        TextWriter output,
        Func<Character, string, bool, string> saveCharacter,
        Action<Character, string> deleteCharacter)
    {
        var character = ConsolePartyMemberSelection.Read(
            party, input, output, "Remove which character?", "Character number, or Enter to cancel: ");
        if (character is null) return;
        if (character.Identity.Npc >= 0x80)
        {
            DropCharacter(party, character, input, output, deleteCharacter);
            return;
        }

        var stem = ConsoleCharacterCreation.SaveFileStem(character.Identity.Name);
        if (stem.Length == 0)
        {
            output.WriteLine("Cannot save this character: its name has no valid filename characters.");
            return;
        }

        var originalName = character.Identity.Name;
        try
        {
            while (true)
            {
                try
                {
                    saveCharacter(character, stem, false);
                    break;
                }
                catch (CharacterSaveConflictException)
                {
                    if (Confirm(input, output, $"Overwrite existing {stem} character save? (y/n): "))
                    {
                        saveCharacter(character, stem, true);
                        break;
                    }

                    var newName = ReadNewSaveName(input, output);
                    if (newName is null)
                    {
                        character.Identity.Rename(originalName);
                        output.WriteLine("Removal canceled; character remains in the party.");
                        return;
                    }

                    character.Identity.Rename(newName);
                    stem = newName;
                }
            }
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException or FormatException or ArgumentException or OverflowException)
        {
            character.Identity.Rename(originalName);
            output.WriteLine($"Save failed; character remains in the party: {exception.Message}");
            return;
        }

        RemoveFromParty(party, character);
        output.WriteLine($"{character.Identity.Name} was saved and removed from the party.");
    }

    private static void DropCharacter(
        Party party, Character character, TextReader input, TextWriter output,
        Action<Character, string> deleteCharacter)
    {
        var stem = ConsoleCharacterCreation.SaveFileStem(character.Identity.Name);
        if (stem.Length == 0)
        {
            output.WriteLine("Cannot drop this character: its name has no valid filename characters.");
            return;
        }
        if (!Confirm(input, output, $"Drop {character.Identity.Name} forever? (y/n): ") ||
            !Confirm(input, output, "Are you sure? (y/n): "))
        {
            output.WriteLine("Drop canceled; character remains in the party.");
            return;
        }
        try
        {
            deleteCharacter(character, stem);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException or FormatException or ArgumentException)
        {
            output.WriteLine($"Drop failed; character remains in the party: {exception.Message}");
            output.WriteLine("Some character save files may already have been deleted.");
            return;
        }

        RemoveFromParty(party, character);
        output.WriteLine(character.InPlay
            ? $"{character.Identity.Name} bids you farewell."
            : $"You dump {character.Identity.Name} out back.");
        output.WriteLine($"{character.Identity.Name} was dropped from the party.");
    }

    private static void RemoveFromParty(Party party, Character character)
    {
        party.Select(character.Identity.Id);
        if (!party.RemoveCurrentCreature())
        {
            throw new InvalidOperationException("The selected character could not be removed.");
        }
    }

    private static string? ReadNewSaveName(TextReader input, TextWriter output)
    {
        while (true)
        {
            output.Write("New file name (1-8 ASCII letters, digits, '-' or '_'): ");
            var name = input.ReadLine()?.Trim();
            if (name is null) return null;
            if (name.Length is >= 1 and <= 8 &&
                name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            {
                return name;
            }

            output.WriteLine("Enter 1-8 ASCII letters, digits, '-' or '_'.");
        }
    }

    private static void AddCharacters(
        Party party,
        TextReader input,
        TextWriter output,
        Func<IReadOnlyList<string>> discoverCharacters,
        Func<Party, string, PartyAdditionFailure> addCharacter)
    {
        IReadOnlyList<string> saves;
        try
        {
            saves = discoverCharacters();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            output.WriteLine($"Could not list saved characters: {exception.Message}");
            return;
        }

        if (saves.Count == 0)
        {
            output.WriteLine("No saved characters found.");
            return;
        }

        while (true)
        {
            var stem = ConsoleSavedCharacterSelection.Read(saves, input, output, "the main menu");
            if (stem is null) return;
            PartyAdditionFailure failure;
            try
            {
                failure = addCharacter(party, stem);
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or InvalidDataException or FormatException or ArgumentException)
            {
                output.WriteLine($"Could not load {stem}: {exception.Message}");
                continue;
            }

            if (failure == PartyAdditionFailure.None)
            {
                var current = party.Current ?? throw new InvalidOperationException(
                    "Adding a character succeeded without selecting one.");
                output.WriteLine($"{current.Identity.Name} joined the party.");
            }
            else
            {
                output.WriteLine($"Character could not join the party: {failure}.");
            }
        }
    }

    private static bool SaveCharacter(
        Character character,
        TextWriter output,
        Func<Character, string, bool, string> saveCharacter)
    {
        string path;
        try
        {
            path = saveCharacter(character, ConsoleCharacterCreation.SaveFileStem(character.Identity.Name), false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            output.WriteLine($"Save failed: {exception.Message}");
            output.WriteLine("The character was not added to the party.");
            output.WriteLine("Some save files may have been created; check the save directory before retrying.");
            return false;
        }

        output.WriteLine($"Saved {character.Identity.Name} to {path}.");
        return true;
    }

    private static bool ConfirmExit(TextReader input, TextWriter output) =>
        Confirm(input, output, "Exit to DOS? (y/n): ");

    private static bool Confirm(TextReader input, TextWriter output, string prompt)
    {
        while (true)
        {
            output.Write(prompt);
            var answer = input.ReadLine()?.Trim();
            if (answer is null || answer.Equals("n", StringComparison.OrdinalIgnoreCase))
                return false;
            if (answer.Equals("y", StringComparison.OrdinalIgnoreCase))
                return true;
            output.WriteLine("Enter y or n.");
        }
    }
}
