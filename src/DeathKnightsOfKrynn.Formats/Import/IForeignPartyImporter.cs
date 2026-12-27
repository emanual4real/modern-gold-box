namespace DeathKnightsOfKrynn.Formats.Import;

/// <summary>
/// Reads the party and character files of another game and converts them to Death Knights of Krynn characters.
/// Death Knights of Krynn does not know any other game's formats; the host supplies one importer for each game it can read
/// (see ModernGoldBox.Import).
/// </summary>
public interface IForeignPartyImporter
{
    /// <summary>The game id in the file header, such as "champions-of-krynn".</summary>
    string GameId { get; }

    /// <summary>The file name suffix of the other game's roster character files, such as ".character.json".</summary>
    string CharacterSuffix { get; }

    /// <summary>The roster file name for a character stem.</summary>
    string CharacterFileName(string stem);

    /// <summary>Imports a slot save: its party and vault funds.</summary>
    ImportedParty ImportSave(ReadOnlySpan<byte> data);

    /// <summary>Imports one roster character file.</summary>
    ImportedCharacter ImportCharacter(ReadOnlySpan<byte> data);
}
