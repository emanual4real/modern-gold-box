using DeathKnightsOfKrynn.Formats.Graphics;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

public sealed class PicAnimationCodecTests
{
    // portrait.pas:LoadAnimation (91-97).
    [Theory]
    [InlineData(59, 4)]
    [InlineData(60, 4)]
    [InlineData(78, 4)]
    [InlineData(5, 5)]
    [InlineData(96, 5)]
    [InlineData(74, 6)]
    [InlineData(83, 7)]
    [InlineData(10, 2)]
    public void TheArchiveFollowsThePictureId(byte id, int expected) =>
        Assert.Equal(expected, PicAnimationCodec.ArchiveNumber(id, 2));

    private static byte[] Frame(int duration, ushort height, ushort width, params byte[] packed)
    {
        var bytes = new List<byte>();
        bytes.AddRange(BitConverter.GetBytes(duration));
        bytes.AddRange(BitConverter.GetBytes(height));
        bytes.AddRange(BitConverter.GetBytes(width));
        bytes.AddRange(BitConverter.GetBytes((ushort)1));
        bytes.AddRange(BitConverter.GetBytes((ushort)2));
        bytes.AddRange(new byte[9]);
        bytes.AddRange(packed);
        return [.. bytes];
    }

    [Fact]
    public void ALaterFrameIsXoredWithTheFirstAndPixelsAreNibbles()
    {
        byte[] first = [0x12, 0x34, 0x56, 0x78];
        byte[] second = [0x12, 0x35, 0x56, 0x70];
        var xored = first.Zip(second, (a, b) => (byte)(a ^ b)).ToArray();
        var entry = new byte[] { 2 }.Concat(Frame(7, 1, 1, first)).Concat(Frame(9, 1, 1, xored)).ToArray();

        var picture = PicAnimationCodec.Read(entry);

        Assert.Equal(1, picture.Height);
        Assert.Equal(8, picture.PixelWidth);
        Assert.Equal(1, picture.OriginX);
        Assert.Equal(2, picture.OriginY);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, picture.Frames[0]);
        Assert.Equal(new byte[] { 1, 2, 3, 5, 5, 6, 7, 0 }, picture.Frames[1]);
        Assert.Equal(new long[] { 7, 9 }, picture.FrameDurations);
    }

    [Fact]
    public void ATruncatedEntryIsRejected() =>
        Assert.Throws<InvalidDataException>(() => PicAnimationCodec.Read([1, 0, 0]));
}
