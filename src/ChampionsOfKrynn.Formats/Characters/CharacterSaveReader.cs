using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Characters;

/// <summary>Reads the roster characters of a save directory (<c>NAME.cok-character.json</c>).</summary>
public sealed class CharacterSaveReader
{
    private readonly KrynnCharacterFileCodec codec = new();
    private readonly KrynnCharacterSaveMapper mapper = new();

    public IReadOnlyList<string> Discover(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        return SaveFiles.ListStems(
            Path.GetFullPath(directory),
            KrynnSaveFileNames.CharacterSuffix);
    }

    public Character Read(
        string directory,
        string fileStem,
        CharacterId id,
        Func<int, Core.Items.ItemId> itemIdFactory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileStem);
        ArgumentNullException.ThrowIfNull(itemIdFactory);
        if (!string.Equals(Path.GetFileName(fileStem), fileStem, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "A save file stem cannot contain directory components.",
                nameof(fileStem));
        }

        var fullDirectory = Path.GetFullPath(directory);
        var name = KrynnSaveFileNames.Character(fileStem);
        var path = SaveFiles.Find(fullDirectory, name) ??
            throw new FileNotFoundException(
                $"Character save '{fileStem}' was not found.",
                Path.Combine(fullDirectory, name));
        var save = codec.Read(
            SaveFiles.ReadBounded(path, KrynnCharacterFileCodec.MaximumLength));
        return mapper.ToDomain(save, id, itemIdFactory);
    }
}
