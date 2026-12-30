namespace ModernGoldBox.Formats;

/// <summary>Reading a whole file of a game or a save, with a limit on its size.</summary>
public static class BoundedFile
{
    /// <summary>Reads a whole file, refusing one longer than the limit or changed while read.</summary>
    /// <exception cref="InvalidDataException">The file is too long, or changed while it was read.</exception>
    public static byte[] Read(string path, long maximumLength)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var length = stream.Length;
        if (length > maximumLength)
        {
            throw new InvalidDataException($"{Path.GetFileName(path)} exceeds the {maximumLength}-byte limit.");
        }

        var data = new byte[checked((int)length)];
        stream.ReadExactly(data);
        if (stream.Length != length)
        {
            throw new InvalidDataException($"{Path.GetFileName(path)} changed while it was read.");
        }

        return data;
    }
}
