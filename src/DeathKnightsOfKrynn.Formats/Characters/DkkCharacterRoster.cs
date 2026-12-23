using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Characters;

/// <summary>A roster file already holds a character under the stem, and the caller did not ask to replace it.</summary>
public sealed class DkkCharacterConflictException(string message) : IOException(message);

/// <summary>The names of the DKK roster files.</summary>
public static class DkkSaveFileNames
{
    /// <summary>
    /// A roster file is <c>NAME.dkk-character.json</c>. The suffix differs from CoK's <c>.cok-character.json</c> so the two games can share
    /// a directory without one listing, or replacing, the other's characters.
    /// </summary>
    public const string CharacterSuffix = ".dkk-character.json";

    public static string Character(string stem) => stem + CharacterSuffix;

    /// <summary>
    /// The stem saveload.pas:SaveChar builds from a name when none is given (saveload.pas:341): the name without its dots, then cleaned of
    /// the characters a DOS file name cannot hold, cut to eight and upper-cased.
    /// </summary>
    public static string StemFor(string name) => FileNames.SanitizeFileName(FileNames.SanitizeString(name, "."));
}

/// <summary>
/// The port's own character save, replacing saveload.pas:SaveChar, DeleteCharacterFiles and the file half of LoadChar. One JSON file holds the
/// whole character (the original's character, spell, item and effect files, which it wrote beside each other), in the shared
/// <see cref="SaveEnvelope"/> with <see cref="DeathKnightsCharacterFileCodec"/>.
/// </summary>
// PORT DEFECT: saveload.pas:297-370 (SaveChar), 285-295 (DeleteCharacterFiles) and LoadChar write and read the original's four binary files
// (.CHR, spells, items, effects) with a disk-space check and prompts; the port writes one JSON file, atomically, and reports a conflict
// as an exception. User decision 2026-12-22: the port does not use the DKK file format (docs/archived/dkk/port-queue.md).
// Unimplemented: the overwrite question and the "disk full" menu (screens), and LoadCharIconAnim, which builds the combat icon from the
// saved head, body and colors, a rendering step done when the character joins a fight.
public sealed class DkkCharacterRoster(string directory)
{
    private readonly DeathKnightsCharacterFileCodec codec = new();

    /// <summary>The stems of the roster files in the directory, sorted.</summary>
    public IReadOnlyList<string> Discover()
    {
        var full = SaveFiles.ValidateDirectory(directory);
        return SaveFiles.ListStems(full, DkkSaveFileNames.CharacterSuffix);
    }

    /// <summary>
    /// Saves a character under <paramref name="stem"/>, or under the stem of its name when none is given.
    /// </summary>
    /// <param name="overwrite">The player agreed to replace the file there.</param>
    /// <returns>The path written.</returns>
    /// <exception cref="DkkCharacterConflictException">A file exists and <paramref name="overwrite"/> is false.</exception>
    public string Save(DeathKnightsCharacter character, string? stem = null, bool overwrite = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        var (full, name, existing) = Resolve(stem ?? DkkSaveFileNames.StemFor(character.Identity.Name));
        if (existing is not null && !overwrite)
        {
            throw new DkkCharacterConflictException("A save file already exists for this character name.");
        }

        return SaveFiles.WriteAtomic(full, name, existing, codec.Write(character));
    }

    /// <summary>Reads a roster character.</summary>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    /// <exception cref="InvalidDataException">The file is not a valid DKK character.</exception>
    public DeathKnightsCharacter Read(string stem)
    {
        var (_, _, existing) = Resolve(stem);
        if (existing is null)
        {
            throw new FileNotFoundException($"Character save '{stem}' was not found.");
        }

        return codec.Read(SaveFiles.ReadBounded(existing, DeathKnightsCharacterFileCodec.MaximumLength));
    }

    /// <summary>
    /// Deletes a character's file, when the file holds that character (the same name and creature id), so a stem that was reused for
    /// someone else is never removed.
    /// </summary>
    /// <exception cref="IOException">The file holds a different character.</exception>
    public void Delete(DeathKnightsCharacter character, string? stem = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        var (_, _, existing) = Resolve(stem ?? DkkSaveFileNames.StemFor(character.Identity.Name));
        if (existing is null)
        {
            return;
        }

        var saved = codec.Read(SaveFiles.ReadBounded(existing, DeathKnightsCharacterFileCodec.MaximumLength));
        if (saved.Identity.Name != character.Identity.Name || saved.Identity.CreatureId != character.Identity.CreatureId)
        {
            throw new IOException("The saved character does not match the selected character.");
        }

        File.Delete(existing);
    }

    private (string Directory, string Name, string? Existing) Resolve(string stem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stem);
        if (stem.Length > 8 || !stem.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            throw new ArgumentException("A save name must contain 1-8 ASCII letters, digits, '-' or '_'.", nameof(stem));
        }

        var full = SaveFiles.ValidateDirectory(directory);
        var name = DkkSaveFileNames.Character(stem);
        return (full, name, SaveFiles.Find(full, name));
    }
}
