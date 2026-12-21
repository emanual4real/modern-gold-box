namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>Reads the archive of the current disk.</summary>
public sealed class DiskArchives(
    GameDisk disk,
    Func<string, ReadOnlyMemory<byte>> read)
{
    private readonly Dictionary<string, ReadOnlyMemory<byte>> cache = [];

    /// <summary>
    /// The bytes of the current disk's copy of a disk 1 archive
    /// (GEO1.DAX gives GEO2.DAX on disk 2). Any other file name, such as an
    /// explicitly chosen disk 2 archive, is always read as named. A missing
    /// file is a <see cref="KeyNotFoundException"/>, like a missing entry.
    /// </summary>
    public Func<ReadOnlyMemory<byte>> Follow(string diskOnePath)
    {
        var stem = Path.GetFileNameWithoutExtension(diskOnePath);
        if (!stem.EndsWith('1'))
        {
            return () => Cached(diskOnePath);
        }

        return () => Cached(Path.Combine(
            Path.GetDirectoryName(diskOnePath) ?? string.Empty,
            $"{stem[..^1]}{disk.Number}{Path.GetExtension(diskOnePath)}"));
    }

    private ReadOnlyMemory<byte> Cached(string path)
    {
        if (cache.TryGetValue(path, out var bytes))
        {
            return bytes;
        }

        try
        {
            return cache[path] = read(path);
        }
        catch (FileNotFoundException exception)
        {
            throw new KeyNotFoundException(
                $"Game archive {Path.GetFileName(path)} was not found.",
                exception);
        }
    }
}
