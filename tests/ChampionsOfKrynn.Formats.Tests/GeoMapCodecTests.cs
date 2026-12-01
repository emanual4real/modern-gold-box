using ChampionsOfKrynn.Formats.Maps;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class GeoMapCodecTests
{
    [Fact]
    public void RoundTripsFourPlaneMap()
    {
        var data = Enumerable.Range(0, GeoMapCodec.SerializedLength)
            .Select(value => (byte)value)
            .ToArray();
        var codec = new GeoMapCodec();

        var map = codec.Read(data);
        var output = codec.Write(map);

        Assert.Equal(data, output);
        Assert.Equal(GeoMapCodec.PlaneLength, map.NorthEastWalls.Length);
        Assert.Equal(GeoMapCodec.PlaneLength, map.Barriers.Length);
    }

    [Fact]
    public void RejectsTruncatedMap()
    {
        var error = Assert.Throws<InvalidDataException>(
            () => new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength - 1]));

        Assert.Contains("exactly", error.Message);
    }

    [Fact]
    public void ReadsGeoMapFromDaxPayloadAfterTwoByteHeader()
    {
        var mapData = Enumerable.Range(0, GeoMapCodec.SerializedLength)
            .Select(value => (byte)value)
            .ToArray();
        var payload = new byte[DaxGeoMapCodec.DaxPayloadLength];
        mapData.CopyTo(payload, 2);
        var archive = CreateDaxArchive(12, payload);

        var map = new DaxGeoMapCodec().Read(archive, 12);

        Assert.Equal(mapData, new GeoMapCodec().Write(map));
    }

    [Fact]
    public void RejectsWrongSizedGeoDaxEntry()
    {
        var archive = CreateDaxArchive(
            12,
            new byte[DaxGeoMapCodec.DaxPayloadLength - 1]);

        var error = Assert.Throws<InvalidDataException>(
            () => new DaxGeoMapCodec().Read(archive, 12));

        Assert.Contains("1026", error.Message);
    }

    private static byte[] CreateDaxArchive(byte id, byte[] payload)
    {
        var stored = new List<byte>();
        for (var offset = 0; offset < payload.Length;)
        {
            var count = Math.Min(127, payload.Length - offset);
            stored.Add((byte)(count - 1));
            stored.AddRange(payload.AsSpan(offset, count).ToArray());
            offset += count;
        }

        var data = new byte[11 + stored.Count];
        var writer = new LittleEndianWriter(data);
        writer.WriteUInt16(DaxArchiveCodec.EntrySize);
        writer.WriteByte(id);
        writer.WriteUInt32(0);
        writer.WriteUInt16(checked((ushort)payload.Length));
        writer.WriteUInt16(checked((ushort)stored.Count));
        stored.CopyTo(data, 11);
        return data;
    }
}
