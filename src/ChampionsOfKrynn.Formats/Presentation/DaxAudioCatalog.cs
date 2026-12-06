using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Presentation;

public sealed class DaxAudioCatalog
{
    public const int MaximumEntryLength = 65535;

    private readonly DaxArchiveCodec codec = new();
    private readonly DaxArchive midi;
    private readonly DaxArchive sounds;

    public DaxAudioCatalog(
        ReadOnlyMemory<byte> midiArchive,
        ReadOnlyMemory<byte> soundArchive)
    {
        midi = codec.Read(midiArchive.Span);
        sounds = codec.Read(soundArchive.Span);
    }

    public byte[] ReadDriver(byte mode)
    {
        var entry = checked((byte)(mode + 1));
        return Read(midi, entry)
            .ToArray();
    }

    public byte[] ReadSound(byte chunk) =>
        Read(sounds, chunk)
            .ToArray();

    private byte[] Read(
        DaxArchive archive,
        byte entryId)
    {
        var entry = codec.GetEntry(
            archive,
            entryId);
        if (entry.Data.Length >
            MaximumEntryLength)
        {
            throw new InvalidDataException(
                $"Audio entry {entryId} exceeds the bounded payload limit.");
        }
        return entry.Data;
    }
}
