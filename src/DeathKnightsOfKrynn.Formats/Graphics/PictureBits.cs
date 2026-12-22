namespace DeathKnightsOfKrynn.Formats.Graphics;

/// <summary>blit.pas (DKK): the pixel-chunk helpers: the transparency mask of a chunk, the colour map lookup and the mirroring of bits, pixel pairs and nibbles.</summary>
public static class PictureBits
{
    /// <summary>
    /// blit.pas:ComputeMask (169): a bit set for each of the eight pixels of a chunk (two to a byte, the first in the high nibble) that
    /// has the transparent colour; bit 7 is the first pixel.
    /// </summary>
    // SOURCE DEFECT: blit.pas:176 keeps `transpColor shl 4` in a Byte, so a colour above 15 can match a high nibble (the top bits are lost)
    // but never a low one; kept as it is.
    public static byte ComputeMask(byte transparentColor, ReadOnlySpan<byte> chunk)
    {
        var mask = 0;
        var high = unchecked((byte)(transparentColor << 4));
        var bit = 0x80;
        for (var i = 0; i < 4; i++)
        {
            if ((chunk[i] & 0xF0) == high)
            {
                mask += bit;
            }
            bit >>= 1;
            if ((chunk[i] & 0x0F) == transparentColor)
            {
                mask += bit;
            }
            bit >>= 1;
        }
        return (byte)mask;
    }

    /// <summary>blit.pas:SrcNibble (188): a colour through a picture's colour map (two colours a byte, the even one in the high nibble).</summary>
    public static byte SrcNibble(byte color, ReadOnlySpan<byte> map) =>
        (color & 1) != 0 ? (byte)(map[color >> 1] & 0x0F) : (byte)((map[color >> 1] & 0xF0) >> 4);

    /// <summary>blit.pas:MirrorBits (530): the eight bits of a byte in reverse order.</summary>
    public static byte MirrorBits(byte value)
    {
        var mirrored = 0;
        for (var i = 0; i < 8; i++)
        {
            mirrored |= ((value >> i) & 1) << (7 - i);
        }
        return (byte)mirrored;
    }

    /// <summary>blit.pas:MirrorPairs (545): the eight two-bit CGA pixels of a word in reverse order.</summary>
    public static ushort MirrorPairs(ushort value)
    {
        var mirrored = 0;
        for (var i = 0; i < 8; i++)
        {
            mirrored |= ((value >> (i * 2)) & 3) << ((7 - i) * 2);
        }
        return (ushort)mirrored;
    }

    /// <summary>blit.pas:MirrorNibbles (560): the two nibbles of a byte swapped.</summary>
    public static byte MirrorNibbles(byte value) => (byte)((value << 4) | (value >> 4));
}
