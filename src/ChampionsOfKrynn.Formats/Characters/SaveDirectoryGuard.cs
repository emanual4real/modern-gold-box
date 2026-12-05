namespace ChampionsOfKrynn.Formats.Characters;

internal static class SaveDirectoryGuard
{
    public static string Validate(string directory)
    {
        var fullDirectory = Path.GetFullPath(directory);
        for (var current = new DirectoryInfo(fullDirectory); current is not null; current = current.Parent)
        {
            if (current.Name.Equals("archive", StringComparison.OrdinalIgnoreCase) ||
                current.Name.Equals("origin source", StringComparison.OrdinalIgnoreCase) ||
                current.Name.Equals("original content", StringComparison.OrdinalIgnoreCase) ||
                current.Exists && current.LinkTarget is not null)
            {
                throw new IOException("Character save operations through a symbolic link or inside a protected directory are not allowed.");
            }
        }

        return fullDirectory;
    }
}
