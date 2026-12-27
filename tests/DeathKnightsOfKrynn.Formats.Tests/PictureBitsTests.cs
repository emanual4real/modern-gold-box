using DeathKnightsOfKrynn.Formats.Graphics;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from blit.pas (DKK) ComputeMask 169, SrcNibble 188, MirrorBits 530, MirrorPairs 545 and MirrorNibbles 560.
public sealed class PictureBitsTests
{
    [Fact]
    public void MaskMarksTransparentPixelsFirstPixelHighest()
    {
        // pixels 3,5 | 3,7 | 0,3 | 9,3 with colour 3 give 1 0 1 0 0 1 0 1
        byte[] chunk = [0x35, 0x37, 0x03, 0x93];
        Assert.Equal(0b1010_0101, PictureBits.ComputeMask(3, chunk));
    }

    [Fact]
    public void MaskIsEmptyWhenNothingMatches() => Assert.Equal(0, PictureBits.ComputeMask(1, [0x23, 0x45, 0x67, 0x89]));

    [Fact]
    public void ColourAboveFifteenCanMatchOnlyAHighNibble()
    {
        // 0x13 << 4 wraps to 0x30: a high nibble 3 matches, a low nibble never equals 0x13.
        Assert.Equal(0b1000_0000, PictureBits.ComputeMask(0x13, [0x31, 0x13, 0x45, 0x67]));
    }

    [Fact]
    public void SrcNibbleReadsEvenColoursFromTheHighNibble()
    {
        byte[] map = [0x01, 0x23, 0x45, 0x67, 0x89, 0xAB, 0xCD, 0xEF];
        Assert.Equal(0, PictureBits.SrcNibble(0, map));
        Assert.Equal(1, PictureBits.SrcNibble(1, map));
        Assert.Equal(0xE, PictureBits.SrcNibble(14, map));
        Assert.Equal(0xF, PictureBits.SrcNibble(15, map));
    }

    [Theory]
    [InlineData(0x01, 0x80)]
    [InlineData(0x80, 0x01)]
    [InlineData(0xB4, 0x2D)]
    [InlineData(0xFF, 0xFF)]
    public void MirrorBitsReversesTheByte(int value, int expected) => Assert.Equal(expected, PictureBits.MirrorBits((byte)value));

    [Theory]
    [InlineData(0xC000, 0x0003)]
    [InlineData(0x1B00, 0x00E4)]
    [InlineData(0xFFFF, 0xFFFF)]
    public void MirrorPairsReversesTheCgaPixels(int value, int expected) => Assert.Equal(expected, PictureBits.MirrorPairs((ushort)value));

    [Fact]
    public void MirrorNibblesSwapsThem() => Assert.Equal(0x4A, PictureBits.MirrorNibbles(0xA4));
}
