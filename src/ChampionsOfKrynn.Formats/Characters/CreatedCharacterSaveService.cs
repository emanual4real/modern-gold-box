using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Characters;

/// <summary>Saves and deletes roster characters (<c>NAME.cok-character.json</c>).</summary>
public sealed class CreatedCharacterSaveService(string directory)
{
    private readonly KrynnCharacterFileCodec codec = new();
    private readonly KrynnCharacterSaveMapper mapper = new();

    public string Save(Character character, string stem, bool overwrite = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        var (fullDirectory, name, existing) = Resolve(stem);
        if (existing is not null && !overwrite)
        {
            throw new CharacterSaveConflictException(
                "A save file already exists for this character name.");
        }

        return SaveFiles.WriteAtomic(
            fullDirectory,
            name,
            existing,
            codec.Write(mapper.ToSave(character)));
    }

    public void Delete(Character character, string stem)
    {
        ArgumentNullException.ThrowIfNull(character);
        var (_, _, existing) = Resolve(stem);
        if (existing is null)
        {
            return;
        }

        var saved = codec.Read(
            SaveFiles.ReadBounded(existing, KrynnCharacterFileCodec.MaximumLength));
        if (saved.Identity.Name != character.Identity.Name ||
            saved.Identity.CreatureId != character.Identity.CreatureId ||
            (saved.Identity.Npc >= 0x80) != (character.Identity.Npc >= 0x80))
        {
            throw new IOException(
                "The saved character does not match the selected character.");
        }

        File.Delete(existing);
    }

    private (string Directory, string Name, string? Existing) Resolve(string stem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stem);
        if (stem.Length > 8 ||
            !stem.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            throw new ArgumentException(
                "A save name must contain 1-8 ASCII letters, digits, '-' or '_'.",
                nameof(stem));
        }

        var fullDirectory = SaveFiles.ValidateDirectory(directory);
        var name = KrynnSaveFileNames.Character(stem);
        return (fullDirectory, name, SaveFiles.Find(fullDirectory, name));
    }
}
