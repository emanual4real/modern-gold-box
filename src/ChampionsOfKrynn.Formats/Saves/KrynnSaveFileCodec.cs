using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Saves;

/// <summary>
/// The content of a Champions of Krynn slot save file: the world and the
/// party.
/// </summary>
public sealed record KrynnSaveFile(
    KrynnWorldSave World,
    KrynnPartySave Party);

/// <summary>
/// Reads and writes a Champions of Krynn slot save file: the shared header
/// (<see cref="SaveEnvelope"/>) followed by this game's fields.
/// </summary>
public sealed class KrynnSaveFileCodec
{
    public const string GameId = "champions-of-krynn";
    public const int CurrentVersion = 2;
    public const int MaximumLength = 4 * 1024 * 1024;

    public byte[] Write(KrynnSaveFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        // Check the fields the same way a read does, so a bad world is
        // refused when it is saved rather than when it is loaded.
        Validate(file);
        return SaveEnvelope.Write(
            new SaveHeader(SaveEnvelope.SaveFormat, CurrentVersion, GameId),
            file);
    }

    public KrynnSaveFile Read(ReadOnlySpan<byte> data)
    {
        var (_, file) = SaveEnvelope.Read<KrynnSaveFile>(
            data,
            SaveEnvelope.SaveFormat,
            GameId,
            CurrentVersion,
            upgrade: KrynnSaveUpgrades.Upgrade);
        Validate(file);
        return file;
    }

    // Every part is checked as a load would, so a save that could not be
    // loaded again is refused when it is written.
    private static void Validate(KrynnSaveFile file)
    {
        if (file.World is null)
        {
            throw new InvalidDataException("The save file has no world.");
        }

        if (file.Party is null)
        {
            throw new InvalidDataException("The save file has no party.");
        }

        KrynnWorldSaveMapper.ToWorld(file.World);
        KrynnSessionSaveMapper.ToSession(file, recalculation: null);
    }
}
