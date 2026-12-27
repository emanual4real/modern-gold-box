namespace ModernGoldBox.Formats;

/// <summary>The stem of a character file made from a character's name.</summary>
public static class CharacterFileStem
{
    public const int Longest = 8;

    /// <summary>The ASCII letters, digits, '-' and '_' of the name, at most eight, in upper case; empty when it has none.</summary>
    public static string Create(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return new string(name.Where(IsAllowed).Take(Longest).ToArray()).ToUpperInvariant();
    }

    public static bool IsValid(string stem) =>
        !string.IsNullOrEmpty(stem) && stem.Length <= Longest && stem.All(IsAllowed);

    private static bool IsAllowed(char character) =>
        char.IsAsciiLetterOrDigit(character) || character is '-' or '_';
}

/// <summary>
/// The character files of one game in a directory: one file per character, <c>STEM</c> and the game's suffix, written
/// atomically (<see cref="SaveFiles"/>). The game encodes and decodes the bytes.
/// </summary>
public sealed class CharacterFiles(string directory, string suffix, int maximumLength)
{
    /// <summary>The stems of the files, sorted.</summary>
    public IReadOnlyList<string> List() => SaveFiles.ListStems(SaveFiles.ValidateDirectory(directory), suffix);

    public bool Exists(string stem) => Resolve(stem).Existing is not null;

    /// <summary>The file's bytes, or null when there is none.</summary>
    public byte[]? Read(string stem) =>
        Resolve(stem).Existing is { } path ? SaveFiles.ReadBounded(path, maximumLength) : null;

    /// <summary>Writes the file, replacing one already there.</summary>
    /// <returns>The path written.</returns>
    public string Write(string stem, byte[] data)
    {
        var (full, name, existing) = Resolve(stem);
        return SaveFiles.WriteAtomic(full, name, existing, data);
    }

    public void Delete(string stem)
    {
        if (Resolve(stem).Existing is { } path)
        {
            File.Delete(path);
        }
    }

    private (string Directory, string Name, string? Existing) Resolve(string stem)
    {
        if (!CharacterFileStem.IsValid(stem))
        {
            throw new ArgumentException("A save name must contain 1-8 ASCII letters, digits, '-' or '_'.", nameof(stem));
        }

        var full = SaveFiles.ValidateDirectory(directory);
        var name = stem + suffix;
        return (full, name, SaveFiles.Find(full, name));
    }
}
