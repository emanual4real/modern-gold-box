using System.Buffers.Binary;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.World;

namespace ChampionsOfKrynn.Formats.Saves;

public sealed class LegacyGameSaveReader
{
    private readonly LegacyGameSaveCodec codec = new();
    private readonly CharacterSaveReader characterReader = new();

    public LegacyGameSaveLoadResult Read(
        string directory,
        char slot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (slot is < 'A' or > 'J')
        {
            throw new ArgumentOutOfRangeException(
                nameof(slot),
                "A party save slot must be between A and J.");
        }

        var fullDirectory = Path.GetFullPath(directory);
        LegacyGameSaveTransaction.Recover(fullDirectory);
        var savePath = FindSaveFile(fullDirectory, slot);
        using var stream = new FileStream(
            savePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read);
        if (stream.Length != LegacyGameSaveCodec.PayloadLength)
        {
            throw new InvalidDataException(
                $"{Path.GetFileName(savePath)} must be exactly " +
                $"{LegacyGameSaveCodec.PayloadLength} bytes; " +
                $"found {stream.Length}.");
        }
        var data = new byte[LegacyGameSaveCodec.PayloadLength];
        stream.ReadExactly(data);
        if (stream.Length != data.Length)
        {
            throw new InvalidDataException(
                $"{Path.GetFileName(savePath)} changed while it was read.");
        }

        var save = codec.Read(data);
        var members = new List<Character>();
        for (var index = 0; index < save.CharacterCount; index++)
        {
            var fileStem = save.GetCharacterName(index);
            if (!IsSafeFileStem(fileStem))
            {
                throw new InvalidDataException(
                    $"Saved character name {index + 1} is not a safe file stem.");
            }
            var characterId = new CharacterId(index + 1);
            members.Add(characterReader.ReadLegacySavedGameCharacter(
                fullDirectory,
                fileStem,
                characterId,
                itemIndex => new Core.Items.ItemId(
                    checked(characterId.Value * 1_000 + itemIndex))));
        }
        var session = new CampSession(new Party(members));
        CharacterStandaloneFileCleanup.Delete(
            session.Party,
            fullDirectory);
        // The seven clock words, tick to year (gametime.pas:201-208).
        var clock = Enumerable.Range(
                0,
                KrynnWorldLayout.Zone0.ClockWordCount)
            .Select(index => (long)ReadZone0Word(
                save,
                KrynnWorldLayout.Zone0.Clock + index * sizeof(ushort)))
            .ToArray();
        session.RestoreModernState(
            clock,
            healingElapsedMinutes: 0,
            saveCountSinceChallenge: 0);
        session.RestoreWorldState(
            new KrynnWorldState(
                save.Zone0,
                save.Zone1,
                save.Zone2,
                save.CurrentDisk,
                save.MapState.X,
                save.MapState.Y,
                save.MapState.Facing,
                save.MapState.WallAhead,
                save.MapState.Event,
                // saveload.pas:LoadGame, lines 711-712: after the read,
                // previousLocationType takes the saved interfaceState and
                // interfaceState becomes MAIN_MENU (c_ifc.pas: 0); the
                // saved previousLocationType is not kept.
                save.InterfaceState,
                MainMenuInterfaceState,
                save.WallSlots
                    .Select(slot => slot.Id)
                    .ToArray(),
                save.WallSlots
                    .Select(slot => slot.Slot)
                    .ToArray()));
        return new(save, session);
    }

    // includes/c_ifc.pas: MAIN_MENU.
    private const byte MainMenuInterfaceState = 0;

    private static string FindSaveFile(
        string directory,
        char slot)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException(
                $"Save directory '{directory}' was not found.");
        }

        var expectedName = $"SAVGAM{slot}.DAT";
        var canonical = Path.Combine(directory, expectedName);
        if (File.Exists(canonical))
        {
            if (new FileInfo(canonical).LinkTarget is not null)
            {
                throw new IOException(
                    "Original save files cannot be symbolic links.");
            }
            return canonical;
        }
        var matches = Directory.EnumerateFiles(directory)
            .Where(path =>
                string.Equals(
                    Path.GetFileName(path),
                    expectedName,
                    StringComparison.OrdinalIgnoreCase))
            .Take(2)
            .ToArray();
        if (matches.Length == 0)
        {
            throw new FileNotFoundException(
                $"Original save slot {slot} was not found.",
                Path.Combine(directory, expectedName));
        }
        if (matches.Length > 1)
        {
            throw new InvalidDataException(
                $"Multiple files match {expectedName}.");
        }
        if (new FileInfo(matches[0]).LinkTarget is not null)
        {
            throw new IOException(
                "Original save files cannot be symbolic links.");
        }

        return matches[0];
    }

    private static bool IsSafeFileStem(string stem) =>
        stem.Length is > 0 and <= 8 &&
        string.Equals(Path.GetFileName(stem), stem, StringComparison.Ordinal) &&
        stem.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
        stem.All(character =>
            character is >= 'A' and <= 'Z' or
                >= 'a' and <= 'z' or
                >= '0' and <= '9' or
                '-' or
                '_');

    private static ushort ReadZone0Word(
        LegacyGameSave save,
        int byteOffset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(
            save.Zone0.AsSpan(
                byteOffset,
                sizeof(ushort)));
}
