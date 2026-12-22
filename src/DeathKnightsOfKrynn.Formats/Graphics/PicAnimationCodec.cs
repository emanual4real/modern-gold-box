using System.Buffers.Binary;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Graphics;

/// <summary>
/// portrait.pas:LoadAnimation (DKK, 59-125) for the 'PIC' archives: a frame count, then per frame a 21-byte header (duration, height,
/// width in cells, origin x and y, a skipped byte, an 8-byte colour map) and height*width*4 packed bytes (two pixels a byte, the first in the
/// high nibble). Every frame after the first is XORed with the first frame's packed bytes.
/// </summary>
public static class PicAnimationCodec
{
    private const int FrameHeaderLength = 21;

    /// <summary>portrait.pas:LoadAnimation (91-97): the PIC archive file number for a picture id; others use the current disk.</summary>
    public static int ArchiveNumber(byte id, int disk) => id switch
    {
        59 or 60 or 78 => 4,
        5 or 24 or 77 or 96 => 5,
        16 or 17 or 19 or 74 or 80 => 6,
        83 => 7,
        _ => disk,
    };

    public static DaxPicture Read(ReadOnlySpan<byte> entry, bool firstFrameOnly = false)
    {
        if (entry.IsEmpty)
        {
            throw new InvalidDataException("A PIC entry is empty.");
        }
        var count = entry[0];
        if (count == 0)
        {
            throw new InvalidDataException("A PIC entry has no frames.");
        }
        var frames = new List<byte[]>();
        var durations = new List<long>();
        byte[]? xorBase = null;
        int height = 0, width = 0, originX = 0, originY = 0;
        var offset = 1;
        for (var frame = 0; frame < count; frame++)
        {
            if (entry.Length - offset < FrameHeaderLength)
            {
                throw new InvalidDataException("A PIC entry is truncated.");
            }
            durations.Add(BinaryPrimitives.ReadInt32LittleEndian(entry[offset..]));
            var h = BinaryPrimitives.ReadUInt16LittleEndian(entry[(offset + 4)..]);
            var w = BinaryPrimitives.ReadUInt16LittleEndian(entry[(offset + 6)..]);
            if (h == 0 || w == 0 || h > 200 || w > 40 || (frame > 0 && (h != height || w != width)))
            {
                throw new InvalidDataException("A PIC entry has invalid frame dimensions.");
            }
            if (frame == 0)
            {
                height = h;
                width = w;
                originX = BinaryPrimitives.ReadUInt16LittleEndian(entry[(offset + 8)..]);
                originY = BinaryPrimitives.ReadUInt16LittleEndian(entry[(offset + 10)..]);
            }
            offset += FrameHeaderLength;
            var length = h * w * 4;
            if (entry.Length - offset < length)
            {
                throw new InvalidDataException("A PIC entry is truncated.");
            }
            var packed = entry.Slice(offset, length).ToArray();
            offset += length;
            if (frame == 0)
            {
                xorBase = packed.ToArray();
            }
            else
            {
                for (var i = 0; i < packed.Length; i++)
                {
                    packed[i] ^= xorBase![i];
                }
            }
            frames.Add(Expand(packed, h, w));
            if (firstFrameOnly)
            {
                break;
            }
        }
        return new DaxPicture(height, width, originX, originY, frames, durations);
    }

    private static byte[] Expand(byte[] packed, int height, int width)
    {
        var pixels = new byte[packed.Length * 2];
        for (var i = 0; i < packed.Length; i++)
        {
            pixels[i * 2] = (byte)(packed[i] >> 4);
            pixels[i * 2 + 1] = (byte)(packed[i] & 15);
        }
        return pixels;
    }
}
