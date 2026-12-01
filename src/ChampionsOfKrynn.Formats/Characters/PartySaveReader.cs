using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Formats.Characters;

public sealed class PartySaveReader
{
    private const int MaximumManifestLength = 16 * 1024;
    private readonly CharacterSaveReader characterReader = new();
    private readonly ModernPartySaveCodec codec = new();

    public IReadOnlyList<char> Discover(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Directory.Exists(directory))
        {
            return [];
        }

        var manifestSlots = Directory.EnumerateFiles(directory)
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
            .Select(char.ToUpperInvariant);
        var legacySlots = characterReader.Discover(directory)
            .Where(stem => stem.Length == 1)
            .Select(stem => stem[0])
            .Select(char.ToUpperInvariant);
        return manifestSlots
            .Concat(legacySlots)
            .Where(slot => slot is >= 'A' and <= 'J')
            .Distinct()
            .Order()
            .ToArray();
    }

    public CampSession Read(string directory, char slot)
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
        var manifestPath = Directory.Exists(fullDirectory)
            ? Directory.EnumerateFiles(fullDirectory)
                .FirstOrDefault(path =>
                    string.Equals(
                        Path.GetFileName(path),
                        manifestName,
                        StringComparison.OrdinalIgnoreCase))
            : null;
        if (manifestPath is null)
        {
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

            return legacySession;
        }

        var length = new FileInfo(manifestPath).Length;
        if (length > MaximumManifestLength)
        {
            throw new InvalidDataException(
                $"Party save manifest exceeds the {MaximumManifestLength}-byte limit.");
        }

        var state = codec.Read(File.ReadAllBytes(manifestPath));
        if (state.Slot != slot)
        {
            throw new InvalidDataException("Party save manifest slot does not match its file name.");
        }

        var members = state.Members.Select((reference, index) =>
            characterReader.Read(
                fullDirectory,
                reference.FileStem,
                new(reference.CharacterId),
                itemIndex => new(reference.CharacterId * 1_000 + itemIndex))).ToArray();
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
        return session;
    }
}
