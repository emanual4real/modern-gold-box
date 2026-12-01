namespace ChampionsOfKrynn.Formats.Maps;

public sealed class GeoMapCodec
{
    public const int PlaneLength = 16 * 16;
    public const int SerializedLength = PlaneLength * 4;

    public GeoMap Read(ReadOnlySpan<byte> data)
    {
        if (data.Length != SerializedLength)
        {
            throw new InvalidDataException(
                $"GEO map data must be exactly {SerializedLength} bytes; found {data.Length}.");
        }

        var copy = data.ToArray();
        return new(
            copy.AsMemory(0, PlaneLength),
            copy.AsMemory(PlaneLength, PlaneLength),
            copy.AsMemory(PlaneLength * 2, PlaneLength),
            copy.AsMemory(PlaneLength * 3, PlaneLength));
    }

    public byte[] Write(GeoMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (map.NorthEastWalls.Length != PlaneLength ||
            map.SouthWestWalls.Length != PlaneLength ||
            map.Events.Length != PlaneLength ||
            map.Barriers.Length != PlaneLength)
        {
            throw new ArgumentException(
                $"Each GEO map plane must be exactly {PlaneLength} bytes.",
                nameof(map));
        }

        var result = new byte[SerializedLength];
        map.NorthEastWalls.CopyTo(result.AsMemory(0, PlaneLength));
        map.SouthWestWalls.CopyTo(result.AsMemory(PlaneLength, PlaneLength));
        map.Events.CopyTo(result.AsMemory(PlaneLength * 2, PlaneLength));
        map.Barriers.CopyTo(result.AsMemory(PlaneLength * 3, PlaneLength));
        return result;
    }
}
