using ChampionsOfKrynn.Core.Camp;

namespace ChampionsOfKrynn.Formats.Characters;

public sealed class PartySaveWriter
{
    private readonly string[] protectedRoots;
    private readonly CharacterSaveWriter characterWriter;
    private readonly ModernPartySaveCodec codec = new();

    public PartySaveWriter(IEnumerable<string>? protectedRoots = null)
    {
        this.protectedRoots = protectedRoots?
            .Select(Path.GetFullPath)
            .Select(Path.TrimEndingDirectorySeparator)
            .ToArray() ?? [];
        characterWriter = new(this.protectedRoots);
    }

    public PartySaveFiles Write(
        CampSession session,
        string directory,
        char slot,
        bool overwrite = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (slot is < 'A' or > 'J')
        {
            throw new ArgumentOutOfRangeException(
                nameof(slot),
                "A party save slot must be between A and J.");
        }

        if (session.Party.Members.Count is < 1 or > 8)
        {
            throw new InvalidOperationException("A party save requires one to eight members.");
        }

        var fullDirectory = Path.GetFullPath(directory);
        if (protectedRoots.Any(root => IsWithin(fullDirectory, root)))
        {
            throw new IOException(
                "Saving inside a protected source or original-content directory is not allowed.");
        }

        var memberReferences = session.Party.Members
            .Select((member, index) => new PartySaveMemberReference(
                $"CHRDAT{slot}{index + 1}",
                member.Identity.Id.Value))
            .ToArray();
        var manifestPath = Path.Combine(fullDirectory, $"SAVGAM{slot}.COK");
        var paths = memberReferences
            .Select(reference => Path.Combine(fullDirectory, reference.FileStem))
            .SelectMany(stem => new[] { stem + ".who", stem + ".stf", stem + ".sfx", stem + ".cok" })
            .Append(manifestPath)
            .ToArray();
        if (!overwrite && paths.Any(File.Exists))
        {
            throw new IOException("One or more party save files already exist; overwriting was not requested.");
        }

        var selectedId = session.Party.Current?.Identity.Id.Value
            ?? throw new InvalidOperationException("A party save requires a selected character.");
        var state = new ModernPartySaveState(
            ModernPartySaveCodec.CurrentVersion,
            slot,
            selectedId,
            memberReferences);
        var payload = codec.Write(state);
        Directory.CreateDirectory(fullDirectory);

        var characterFiles = new List<CharacterSaveFiles>();
        try
        {
            foreach (var reference in memberReferences)
            {
                session.Party.Select(new(reference.CharacterId));
                characterFiles.Add(characterWriter.Write(
                    session,
                    Path.Combine(fullDirectory, reference.FileStem),
                    overwrite));
            }
        }
        finally
        {
            session.Party.Select(new(selectedId));
        }

        using var manifest = new FileStream(
            manifestPath,
            overwrite ? FileMode.Create : FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None);
        manifest.Write(payload);
        return new(manifestPath, characterFiles);
    }

    private static bool IsWithin(string path, string directory)
    {
        var relative = Path.GetRelativePath(directory, path);
        return relative == "." ||
            relative != ".." &&
            !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
    }
}
