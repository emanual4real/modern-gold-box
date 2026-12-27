using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Presentation;

/// <summary>The shared PIC reader with Champions of Krynn's limits: at most eight frames and no bytes after them.</summary>
public sealed class DaxPictureAnimationCodec
{
    private const int MaximumEntryLength = 65535;

    private readonly DaxArchiveCodec dax = new();

    public DaxPicture Read(
        ReadOnlySpan<byte> archive,
        byte entryId)
    {
        var data = dax.ReadEntry(archive, entryId, MaximumEntryLength).Data;
        if (data.Length == 0 || data[0] is 0 or > 8)
        {
            throw new InvalidDataException(
                $"DAX picture animation entry {entryId} has an invalid frame count.");
        }

        return PicAnimationCodec.Read(data, requireExactLength: true);
    }
}
