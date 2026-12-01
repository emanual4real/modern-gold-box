using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Magic;

namespace ChampionsOfKrynn.Formats.Characters;

public sealed class CharacterSaveWriter
{
    private readonly string[] protectedRoots;
    private readonly CharacterSaveMapper mapper = new();
    private readonly CharacterRecordCodec characterCodec = new();
    private readonly ItemCollectionCodec itemCodec = new();
    private readonly EffectCollectionCodec effectCodec = new();
    private readonly ModernCharacterSaveCodec modernCodec = new();

    public CharacterSaveWriter(IEnumerable<string>? protectedRoots = null)
    {
        this.protectedRoots = protectedRoots?
            .Select(Path.GetFullPath)
            .Select(Path.TrimEndingDirectorySeparator)
            .ToArray() ?? [];
    }

    public CharacterSaveFiles Write(Character character, string fileStem, bool overwrite = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileStem);

        var fullStem = Path.GetFullPath(fileStem);
        var directory = Path.GetDirectoryName(fullStem)
            ?? throw new ArgumentException("A save destination directory is required.", nameof(fileStem));
        if (protectedRoots.Any(root => IsWithin(fullStem, root)))
        {
            throw new IOException("Saving inside a protected source or original-content directory is not allowed.");
        }

        var files = new CharacterSaveFiles(
            fullStem + ".who",
            fullStem + ".stf",
            fullStem + ".sfx");
        if (!overwrite && files.All.Any(File.Exists))
        {
            throw new IOException("One or more save files already exist; overwriting was not requested.");
        }

        var records = mapper.ToRecords(character);
        var payloads = new[]
        {
            (files.Character, characterCodec.Write(records.Character)),
            (files.Items, itemCodec.Write(records.Items)),
            (files.Effects, effectCodec.Write(records.Effects)),
        };

        Directory.CreateDirectory(directory);
        foreach (var (path, payload) in payloads)
        {
            using var stream = new FileStream(
                path,
                overwrite ? FileMode.Create : FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None);
            stream.Write(payload);
        }

        return files;
    }

    public CharacterSaveFiles Write(CampSession session, string fileStem, bool overwrite = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Party.Current is null)
        {
            throw new InvalidOperationException("A save requires a selected character.");
        }

        var fullStem = Path.GetFullPath(fileStem);
        var modernPath = fullStem + ".cok";
        if (!overwrite && File.Exists(modernPath))
        {
            throw new IOException("The modern save sidecar already exists; overwriting was not requested.");
        }

        var state = new ModernCharacterSaveState(
            ModernCharacterSaveCodec.CurrentVersion,
            session.Clock.Snapshot(),
            session.NaturalHealingElapsedMinutes,
            session.SaveCountSinceChallenge,
            session.Party.Members.ToDictionary(
                member => (int)member.Identity.Id.Value,
                member => member.Spells.SpellPreparationElapsedMinutes));
        var modernPayload = modernCodec.Write(state);
        var legacyFiles = Write(session.Party.Current, fileStem, overwrite);
        using var stream = new FileStream(
            modernPath,
            overwrite ? FileMode.Create : FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None);
        stream.Write(modernPayload);
        return legacyFiles with { Modern = modernPath };
    }

    private static bool IsWithin(string path, string directory)
    {
        var relative = Path.GetRelativePath(directory, path);
        return relative == "." ||
            relative != ".." &&
            !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
    }
}
