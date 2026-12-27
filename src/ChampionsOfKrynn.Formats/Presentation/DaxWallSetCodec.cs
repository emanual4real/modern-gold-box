using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Presentation;

public sealed class DaxWallSetCodec
{
    public const int BlockLength = WallDefCodec.EntryLength;
    public const int MaximumBlockCount = 3;

    private readonly WallDefCodec wallDefs = new();

    public WallSetDefinition Read(
        ReadOnlySpan<byte> archiveData,
        byte id)
    {
        var entries = wallDefs.Read(archiveData, id);
        if (entries.Count > MaximumBlockCount)
        {
            throw new InvalidDataException(
                $"WALLDEF entry {id} holds more than {MaximumBlockCount} blocks.");
        }

        return new(id, id, entries.Select(rows => rows.SelectMany(row => row).ToArray()).ToArray());
    }
}
