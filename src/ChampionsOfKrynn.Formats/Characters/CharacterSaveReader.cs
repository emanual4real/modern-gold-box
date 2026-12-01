using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Magic;

namespace ChampionsOfKrynn.Formats.Characters;

public sealed class CharacterSaveReader
{
    private const long MaximumCollectionLength = 1024 * 1024;

    private readonly CharacterSaveMapper mapper = new();
    private readonly CharacterRecordCodec characterCodec = new();
    private readonly ItemCollectionCodec itemCodec = new();
    private readonly EffectCollectionCodec effectCodec = new();
    private readonly ModernCharacterSaveCodec modernCodec = new();

    public IReadOnlyList<string> Discover(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Directory.Exists(directory))
        {
            return [];
        }

        return Directory.EnumerateFiles(directory)
            .Where(path => string.Equals(Path.GetExtension(path), ".who", StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFileNameWithoutExtension)
            .Where(stem => stem is not null)
            .Select(stem => stem!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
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
            throw new ArgumentException("A save file stem cannot contain directory components.", nameof(fileStem));
        }

        var fullDirectory = Path.GetFullPath(directory);
        var characterPath = FindFile(fullDirectory, fileStem, ".who");
        if (characterPath is null)
        {
            throw new FileNotFoundException(
                $"Character save '{fileStem}' was not found.",
                Path.Combine(fullDirectory, fileStem + ".who"));
        }

        var characterBytes = ReadExact(characterPath, CharacterRecordCodec.SerializedLength);
        var itemBytes = ReadOptionalCollection(FindFile(fullDirectory, fileStem, ".stf"));
        var effectBytes = ReadOptionalCollection(FindFile(fullDirectory, fileStem, ".sfx"));
        return mapper.ToDomain(
            characterCodec.Read(characterBytes),
            itemCodec.Read(itemBytes),
            effectCodec.Read(effectBytes),
            id,
            itemIdFactory);
    }

    public ModernCharacterSaveState? ReadModernState(string directory, string fileStem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileStem);
        if (!string.Equals(Path.GetFileName(fileStem), fileStem, StringComparison.Ordinal))
        {
            throw new ArgumentException("A save file stem cannot contain directory components.", nameof(fileStem));
        }

        var path = FindFile(Path.GetFullPath(directory), fileStem, ".cok");
        return path is null ? null : modernCodec.Read(ReadOptionalCollection(path));
    }

    private static byte[] ReadExact(string path, int expectedLength)
    {
        var length = new FileInfo(path).Length;
        if (length != expectedLength)
        {
            throw new InvalidDataException(
                $"{Path.GetFileName(path)} must be exactly {expectedLength} bytes; found {length}.");
        }

        return File.ReadAllBytes(path);
    }

    private static byte[] ReadOptionalCollection(string? path)
    {
        if (path is null)
        {
            return [];
        }

        var length = new FileInfo(path).Length;
        if (length > MaximumCollectionLength)
        {
            throw new InvalidDataException(
                $"{Path.GetFileName(path)} exceeds the {MaximumCollectionLength}-byte save limit.");
        }

        return File.ReadAllBytes(path);
    }

    private static string? FindFile(string directory, string stem, string extension)
    {
        if (!Directory.Exists(directory))
        {
            return null;
        }

        var expectedName = stem + extension;
        return Directory.EnumerateFiles(directory)
            .FirstOrDefault(path =>
                string.Equals(Path.GetFileName(path), expectedName, StringComparison.OrdinalIgnoreCase));
    }
}
