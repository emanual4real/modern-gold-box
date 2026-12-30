namespace ModernGoldBox.Formats;

/// <summary>
/// The saved characters of one game: <see cref="CharacterFiles"/> with the game's codec, and the rules for replacing and
/// deleting a file.
/// </summary>
/// <param name="stem">The file stem of a character, from its name.</param>
/// <param name="same">Whether two records are the same character, so a reused stem is not deleted for someone else.</param>
public sealed class CharacterRoster<T>(
    CharacterFiles files, Func<T, byte[]> write, Func<byte[], T> read, Func<T, string> stem, Func<T, T, bool> same)
    where T : class
{
    /// <summary>The stems of the files, sorted.</summary>
    public IReadOnlyList<string> Stems() => files.List();

    /// <summary>The character saved under a stem, or null when there is none.</summary>
    /// <exception cref="InvalidDataException">The file is not a character of the game.</exception>
    public T? Read(string fileStem) => files.Read(fileStem) is { } data ? read(data) : null;

    /// <summary>The characters that can be read, with their stems; a file that cannot is left out.</summary>
    public IReadOnlyList<(string Stem, T Character)> Readable()
    {
        var found = new List<(string, T)>();
        foreach (var fileStem in files.List().Where(CharacterFileStem.IsValid))
        {
            try
            {
                if (Read(fileStem) is { } character)
                {
                    found.Add((fileStem, character));
                }
            }
            catch (InvalidDataException)
            {
            }
        }
        return found;
    }

    /// <summary>
    /// Saves a character under <paramref name="fileStem"/>, or the stem of its name. Returns the path written, or null,
    /// having written nothing, when there is a file and <paramref name="overwrite"/> is false.
    /// </summary>
    public string? Save(T character, bool overwrite, string? fileStem = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        var target = fileStem ?? stem(character);
        return !overwrite && files.Exists(target) ? null : files.Write(target, write(character));
    }

    /// <summary>Removes the character's file.</summary>
    /// <exception cref="IOException">The file holds a different character.</exception>
    public void Delete(T character, string? fileStem = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        var target = fileStem ?? stem(character);
        if (Read(target) is not { } saved)
        {
            return;
        }
        if (!same(saved, character))
        {
            throw new IOException("The saved character does not match the selected character.");
        }
        files.Delete(target);
    }
}
