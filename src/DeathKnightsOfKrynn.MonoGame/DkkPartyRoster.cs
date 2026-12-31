using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Formats.Characters;
using DeathKnightsOfKrynn.Formats.Import;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.MonoGame;

/// <summary>
/// The characters in the save directory (saveload.pas:LoadCharlist, SaveChar, DeleteCharacterFiles): Death Knights of Krynn's own
/// files, and the Champions of Krynn characters the port saved, which are imported as the original's "Champions" source imports them.
/// </summary>
public sealed class DkkPartyRoster(string directory, IReadOnlyList<IForeignPartyImporter>? foreignImporters = null) : IPartyRoster
{
    private readonly DkkCharacterRoster roster = new(directory);

    // PORT DEFECT: saveload.pas:LoadCharlist (135) leaves a saved non-player character (npc > $7F) out of the list; here the game's own
    // saved characters are all listed.
    public IReadOnlyList<RosterEntry> List(RosterSource source)
    {
        var entries = new List<RosterEntry>();
        try
        {
            if (source == RosterSource.Death)
            {
                foreach (var stem in roster.Discover())
                {
                    var character = roster.Read(stem);
                    entries.Add(new RosterEntry(character.Identity.Name, character));
                }
            }
            else
            {
                var full = SaveFiles.ValidateDirectory(directory);
                // PORT DEFECT: the source lists the Champions characters in the one save directory; the port lists those of
                // each game its host can read.
                foreach (var importer in foreignImporters ?? [])
                {
                    foreach (var stem in SaveFiles.ListStems(full, importer.CharacterSuffix))
                    {
                        var imported = new PartyFileLoader(foreignImporters).Load(Path.Combine(full, importer.CharacterFileName(stem)));
                        foreach (var member in imported.Members)
                        {
                            entries.Add(new RosterEntry(member.Character.Identity.Name, member.Character));
                        }
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            // A folder that is not there is a roster with no one in it, as saveload.pas:LoadCharlist finds no files.
            Console.Error.WriteLine($"Could not read the characters: {exception.Message}");
        }
        return entries;
    }

    public string? SaveFailure { get; private set; }

    public string? Save(DeathKnightsCharacter character, bool overwrite = true)
    {
        SaveFailure = null;
        try
        {
            Directory.CreateDirectory(directory);
            roster.Save(character, overwrite: overwrite);
        }
        catch (DkkCharacterConflictException)
        {
            return DkkSaveFileNames.StemFor(character.Identity.Name);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // saveload.pas:334 (diskFullMessage): the player is told, and the character is not lost.
            Console.Error.WriteLine($"Could not save the character: {exception.Message}");
            SaveFailure = "Can't save the character.";
        }
        return null;
    }

    public void Delete(DeathKnightsCharacter character)
    {
        try
        {
            roster.Delete(character);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not delete the character: {exception.Message}");
        }
    }
}
