using ChampionsOfKrynn.Formats.Characters;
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
public sealed class DkkPartyRoster(string directory) : IPartyRoster
{
    private readonly DkkCharacterRoster roster = new(directory);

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
                foreach (var stem in SaveFiles.ListStems(full, KrynnSaveFileNames.CharacterSuffix))
                {
                    var imported = new PartyFileLoader().Load(Path.Combine(full, KrynnSaveFileNames.Character(stem)));
                    foreach (var member in imported.Members)
                    {
                        entries.Add(new RosterEntry(member.Character.Identity.Name, member.Character));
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

    public void Save(DeathKnightsCharacter character)
    {
        Directory.CreateDirectory(directory);
        roster.Save(character, overwrite: true);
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
