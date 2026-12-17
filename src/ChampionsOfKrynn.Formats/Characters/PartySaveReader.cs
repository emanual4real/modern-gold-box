using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.Saves;

namespace ChampionsOfKrynn.Formats.Characters;

public sealed class PartySaveReader
{
    private const int MaximumManifestLength = 16 * 1024;
    private readonly CharacterSaveReader characterReader = new();
    private readonly ModernPartySaveCodec codec = new();
    private readonly LoadedCharacterRecalculation? recalculation;

    /// <param name="recalculation">
    /// Applied to every loaded member, as saveload.pas:LoadGame loads each
    /// through LoadChar (lines 677-684), which ends with RecalcStats and
    /// RecalcClassStats (lines 511-512). Leave it null to read a save
    /// unchanged, as the developer save editor does.
    /// </param>
    public PartySaveReader(
        LoadedCharacterRecalculation? recalculation = null)
    {
        this.recalculation = recalculation;
    }

    public IReadOnlyList<char> Discover(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Directory.Exists(directory))
        {
            return [];
        }

        var legacySlots = characterReader.Discover(directory)
            .Where(stem => stem.Length == 1)
            .Select(stem => stem[0])
            .Select(char.ToUpperInvariant);
        return DiscoverModern(directory)
            .Concat(DiscoverLegacyGame(directory))
            .Concat(legacySlots)
            .Where(slot => slot is >= 'A' and <= 'J')
            .Distinct()
            .Order()
            .ToArray();
    }

    public IReadOnlyList<char> DiscoverModern(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Directory.Exists(directory))
        {
            return [];
        }

        return Directory.EnumerateFiles(directory)
            .Where(path =>
                string.Equals(
                    Path.GetExtension(path),
                    ".COK",
                    StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFileNameWithoutExtension)
            .Where(name =>
                name is { Length: 7 } &&
                name.StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase))
            .Select(name => name![6])
            .Select(char.ToUpperInvariant)
            .Where(slot => slot is >= 'A' and <= 'J')
            .Distinct()
            .Order()
            .ToArray();
    }

    public IReadOnlyList<char> DiscoverLegacyGame(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Directory.Exists(directory))
        {
            return [];
        }

        return Directory.EnumerateFiles(directory)
            .Where(path =>
                string.Equals(
                    Path.GetExtension(path),
                    ".DAT",
                    StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFileNameWithoutExtension)
            .Where(name =>
                name is { Length: 7 } &&
                name.StartsWith(
                    "SAVGAM",
                    StringComparison.OrdinalIgnoreCase))
            .Select(name => name![6])
            .Select(char.ToUpperInvariant)
            .Where(slot => slot is >= 'A' and <= 'J')
            .Distinct()
            .Order()
            .ToArray();
    }

    public CampSession Read(string directory, char slot) => Read(directory, slot, allowLegacy: true);

    public CampSession ReadModern(string directory, char slot) => Read(directory, slot, allowLegacy: false);

    private CampSession Read(string directory, char slot, bool allowLegacy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (slot is < 'A' or > 'J')
        {
            throw new ArgumentOutOfRangeException(
                nameof(slot),
                "A party save slot must be between A and J.");
        }

        var fullDirectory = Path.GetFullPath(directory);
        var manifestName = $"SAVGAM{slot}.COK";
        var canonicalManifest =
            Path.Combine(fullDirectory, manifestName);
        var matches = Directory.Exists(fullDirectory)
            ? File.Exists(canonicalManifest)
                ? [canonicalManifest]
                : Directory.EnumerateFiles(fullDirectory)
                .Where(path =>
                    string.Equals(
                        Path.GetFileName(path),
                        manifestName,
                        StringComparison.OrdinalIgnoreCase))
                .Take(2).ToArray()
            : [];
        if (matches.Length > 1)
            throw new InvalidDataException($"Multiple files match {manifestName}.");
        var manifestPath = matches.SingleOrDefault();
        if (manifestPath is null)
        {
            if (!allowLegacy)
                throw new FileNotFoundException(
                    $"Party save slot {slot} was not found.",
                    Path.Combine(fullDirectory, manifestName));
            var legacyGamePath = Path.Combine(
                fullDirectory,
                $"SAVGAM{slot}.DAT");
            if (Directory.Exists(fullDirectory) &&
                Directory.EnumerateFiles(fullDirectory)
                .Any(path =>
                    string.Equals(
                        Path.GetFileName(path),
                        Path.GetFileName(legacyGamePath),
                        StringComparison.OrdinalIgnoreCase)))
            {
                return Recalculate(new LegacyGameSaveReader().Read(
                    fullDirectory,
                    slot).Session);
            }
            var legacyStem = characterReader.Discover(fullDirectory)
                .SingleOrDefault(stem =>
                    stem.Length == 1 &&
                    char.ToUpperInvariant(stem[0]) == slot);
            if (legacyStem is null)
            {
                throw new FileNotFoundException(
                    $"Party save slot {slot} was not found.",
                    Path.Combine(fullDirectory, manifestName));
            }

            var legacyCharacter = characterReader.Read(
                fullDirectory,
                legacyStem,
                new(1),
                itemIndex => new(itemIndex + 1));
            var legacySession = new CampSession(new Party([legacyCharacter]));
            var sidecar = characterReader.ReadModernState(fullDirectory, legacyStem);
            if (sidecar is not null)
            {
                legacySession.RestoreModernState(
                    sidecar.Clock,
                    sidecar.NaturalHealingElapsedMinutes,
                    sidecar.SaveCountSinceChallenge,
                    sidecar.SpellPreparationElapsedMinutes);
            }

            return Recalculate(legacySession);
        }

        byte[] manifest;
        using (var stream = new FileStream(manifestPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var length = stream.Length;
            if (length > MaximumManifestLength)
            {
                throw new InvalidDataException(
                    $"Party save manifest exceeds the {MaximumManifestLength}-byte limit.");
            }
            manifest = new byte[checked((int)length)];
            stream.ReadExactly(manifest);
            if (stream.Length != length)
                throw new InvalidDataException("Party save manifest changed while it was read.");
        }

        var state = codec.Read(manifest);
        if (state.Slot != slot)
        {
            throw new InvalidDataException("Party save manifest slot does not match its file name.");
        }

        var members = state.Members.Select((reference, index) =>
            characterReader.Read(
                fullDirectory,
                reference.FileStem,
                new(reference.CharacterId),
                itemIndex => new(checked(reference.CharacterId * 1_000 + itemIndex)))).ToArray();
        var session = new CampSession(new Party(members));
        session.Party.Select(new(state.SelectedCharacterId));
        var firstSidecar = characterReader.ReadModernState(
            fullDirectory,
            state.Members[0].FileStem)
            ?? throw new InvalidDataException("Party character save is missing its modern sidecar.");
        session.RestoreModernState(
            firstSidecar.Clock,
            firstSidecar.NaturalHealingElapsedMinutes,
            firstSidecar.SaveCountSinceChallenge,
            firstSidecar.SpellPreparationElapsedMinutes);
        return Recalculate(session);
    }

    private CampSession Recalculate(CampSession session)
    {
        if (recalculation is not null)
        {
            foreach (var member in session.Party.Members)
            {
                recalculation.Recalculate(member);
            }
        }

        return session;
    }
}
