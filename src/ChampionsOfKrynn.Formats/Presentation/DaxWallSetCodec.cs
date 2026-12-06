using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Presentation;

public sealed class DaxWallSetCodec
{
    public const int BlockLength = 5 * 156;
    public const int MaximumBlockCount = 3;

    private readonly DaxArchiveCodec archiveCodec = new();

    public WallSetDefinition Read(
        ReadOnlySpan<byte> archiveData,
        byte id)
    {
        var entry = archiveCodec.ReadEntry(
            archiveData,
            id,
            BlockLength * MaximumBlockCount);
        if (entry.DecodedSize == 0 ||
            entry.DecodedSize % BlockLength != 0)
        {
            throw new InvalidDataException(
                $"WALLDEF entry {id} must contain whole " +
                $"{BlockLength}-byte blocks.");
        }

        var blocks = new byte[
            entry.DecodedSize / BlockLength][];
        for (var index = 0; index < blocks.Length; index++)
        {
            blocks[index] = entry.Data.AsSpan(
                index * BlockLength,
                BlockLength).ToArray();
        }
        return new(id, id, blocks);
    }
}
