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
        => Read(
            directory,
            fileStem,
            ".who",
            id,
            itemIdFactory);

    public Character ReadLegacySavedGameCharacter(
        string directory,
        string fileStem,
        CharacterId id,
        Func<int, Core.Items.ItemId> itemIdFactory) =>
        Read(
            directory,
            fileStem,
            ".sav",
            id,
            itemIdFactory);

    private Character Read(
        string directory,
        string fileStem,
        string characterExtension,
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
        var characterPath = FindFile(
            fullDirectory,
            fileStem,
            characterExtension);
        if (characterPath is null)
        {
            throw new FileNotFoundException(
                $"Character save '{fileStem}' was not found.",
                Path.Combine(
                    fullDirectory,
                    fileStem + characterExtension));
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
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var length = stream.Length;
        if (length != expectedLength)
        {
            throw new InvalidDataException(
                $"{Path.GetFileName(path)} must be exactly {expectedLength} bytes; found {length}.");
        }

        var data = new byte[expectedLength];
        stream.ReadExactly(data);
        if (stream.Length != length)
            throw new InvalidDataException($"{Path.GetFileName(path)} changed while it was read.");
        return data;
    }

    private static byte[] ReadOptionalCollection(string? path)
    {
        if (path is null)
        {
            return [];
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var length = stream.Length;
        if (length > MaximumCollectionLength)
        {
            throw new InvalidDataException(
                $"{Path.GetFileName(path)} exceeds the {MaximumCollectionLength}-byte save limit.");
        }

        var data = new byte[checked((int)length)];
        stream.ReadExactly(data);
        if (stream.Length != length)
            throw new InvalidDataException($"{Path.GetFileName(path)} changed while it was read.");
        return data;
    }

    private static string? FindFile(string directory, string stem, string extension)
    {
        if (!Directory.Exists(directory))
        {
            return null;
        }

        var expectedName = stem + extension;
        var canonical = Path.Combine(directory, expectedName);
        if (File.Exists(canonical))
        {
            return canonical;
        }
        var matches = Directory.EnumerateFiles(directory)
            .Where(path => string.Equals(Path.GetFileName(path), expectedName, StringComparison.OrdinalIgnoreCase))
            .Take(2)
            .ToArray();
        if (matches.Length > 1)
            throw new InvalidDataException($"Multiple files match {expectedName}.");
        return matches.SingleOrDefault();
    }
}
