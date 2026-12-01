using ChampionsOfKrynn.Formats.Maps;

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
}
