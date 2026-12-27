namespace ModernGoldBox.Formats;

/// <summary>
/// File handling shared by the JSON saves of every game. A save is one file,
/// so it is written to a temporary file in its own directory and moved into
/// place; a failed write leaves the earlier file as it was.
/// </summary>
public static class SaveFiles
{
    /// <summary>
    /// Returns the full save directory, refusing one that is inside a
    /// protected directory (<c>archive</c>, <c>origin source</c>,
    /// <c>original content</c>) or reached through a symbolic link.
    /// </summary>
    public static string ValidateDirectory(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        var fullDirectory = Path.GetFullPath(directory);
        for (var current = new DirectoryInfo(fullDirectory);
             current is not null;
             current = current.Parent)
        {
            if (current.Name.Equals("archive", StringComparison.OrdinalIgnoreCase) ||
                current.Name.Equals("origin source", StringComparison.OrdinalIgnoreCase) ||
                current.Name.Equals("original content", StringComparison.OrdinalIgnoreCase) ||
                current.Exists && current.LinkTarget is not null)
            {
                throw new IOException(
                    "Save operations through a symbolic link or inside a protected directory are not allowed.");
            }
        }

        return fullDirectory;
    }

    /// <summary>
    /// Finds the file with this name, ignoring case. Returns null when there
    /// is none.
    /// </summary>
    /// <exception cref="IOException">
    /// Several files match, or the match is a directory or a symbolic link.
    /// </exception>
    public static string? Find(string directory, string name)
    {
        if (!Directory.Exists(directory))
        {
            return null;
        }

        var matches = Directory.EnumerateFileSystemEntries(directory)
            .Where(path => string.Equals(
                Path.GetFileName(path),
                name,
                StringComparison.OrdinalIgnoreCase))
            .Take(2)
            .ToArray();
        if (matches.Length > 1)
        {
            throw new IOException(
                $"Multiple files match {name}; resolve the ambiguity first.");
        }

        if (matches.Length == 0)
        {
            return null;
        }

        if (Directory.Exists(matches[0]) ||
            new FileInfo(matches[0]).LinkTarget is not null)
        {
            throw new IOException(
                $"A save file cannot be a directory or a symbolic link: {name}");
        }

        return matches[0];
    }

    /// <summary>
    /// The names of the files that end with the suffix, with it removed
    /// (<c>FRED.cok-character.json</c> gives <c>FRED</c>), ordered ignoring case.
    /// </summary>
    public static IReadOnlyList<string> ListStems(string directory, string suffix)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(suffix);
        if (!Directory.Exists(directory))
        {
            return [];
        }

        return Directory.EnumerateFiles(directory)
            .Select(Path.GetFileName)
            .Where(name => name is not null &&
                name.Length > suffix.Length &&
                name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            .Select(name => name![..^suffix.Length])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>Reads a whole file, refusing one longer than the limit or changed while read.</summary>
    public static byte[] ReadBounded(string path, int maximumLength)
    {
        using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read);
        var length = stream.Length;
        if (length > maximumLength)
        {
            throw new InvalidDataException(
                $"{Path.GetFileName(path)} exceeds the {maximumLength}-byte save limit.");
        }

        var data = new byte[checked((int)length)];
        stream.ReadExactly(data);
        if (stream.Length != length)
        {
            throw new InvalidDataException(
                $"{Path.GetFileName(path)} changed while it was read.");
        }

        return data;
    }

    /// <summary>
    /// Writes the file. With an existing path it replaces that file;
    /// otherwise it creates <paramref name="name"/> in the directory, which
    /// must not exist yet.
    /// </summary>
    /// <returns>The path written.</returns>
    public static string WriteAtomic(
        string directory,
        string name,
        string? existingPath,
        byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        Directory.CreateDirectory(directory);
        var target = existingPath ?? Path.Combine(directory, name);
        var temporary = Path.Combine(directory, $".save-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(
                       temporary,
                       FileMode.CreateNew,
                       FileAccess.Write,
                       FileShare.None))
            {
                stream.Write(data);
            }

            File.Move(temporary, target, overwrite: existingPath is not null);
            return target;
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
