using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Maps;

public sealed class DaxGeoMapCodec
{
    public const int DaxPayloadLength = GeoMapCodec.SerializedLength + 2;

    private readonly DaxArchiveCodec archiveCodec = new();
    private readonly GeoMapCodec mapCodec = new();

    public GeoMap Read(ReadOnlySpan<byte> archiveData, byte mapId)
    {
        var entry = archiveCodec.ReadEntry(
            archiveData,
            mapId,
            DaxPayloadLength);
        if (entry.DecodedSize != DaxPayloadLength)
        {
            throw new InvalidDataException(
                $"GEO DAX entry {mapId} must be exactly {DaxPayloadLength} bytes; found {entry.DecodedSize}.");
        }

        return mapCodec.Read(entry.Data.AsSpan(2));
    }
}
