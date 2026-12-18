using System.Buffers.Binary;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Presentation;

/// <summary>
/// One frame of a 3D encounter sprite: its size (Width in eight-pixel
/// cells, Height in scanlines), its origin in view character cells, and
/// its masked pixels.
/// </summary>
public sealed record DaxSpriteFrame(
    int Height,
    int Width,
    int OriginX,
    int OriginY,
    PictureFrameMask Image)
{
    public int PixelWidth => checked(Width * 8);
}

/// <summary>A SPRIT animation: frame N is the monster at view distance N.</summary>
public sealed record DaxSpriteAnimation(IReadOnlyList<DaxSpriteFrame> Frames);

/// <summary>
/// Reads a SPRIT&lt;disk&gt;.DAX entry as portrait.pas:LoadAnimation does
/// with transparency 1 (lines 104-186): every frame has its own size and
/// origin, color 0 is transparent (blit.pas:ExpandPicFrames), and
/// afterwards color 13 is drawn black (gdconsts.pas, remapToColors,
/// lines 316-320; portrait.pas, lines 174-175). SPRIT is not a delta
/// archive, so frames are not XORed against the first (line 128).
/// </summary>
public sealed class DaxSpriteAnimationCodec
{
    // Duration (4), height (2), width (2), originX (2), originY read as a
    // word but stepped over as 3 bytes, and the 8-byte color map
    // (portrait.pas, lines 144-159).
    private const int FrameHeaderLength = 21;
    private const int MaximumEntryLength = 65535;
    private const byte TransparentColor = 0;

    private readonly DaxArchiveCodec dax = new();

    public DaxSpriteAnimation Read(
        ReadOnlySpan<byte> archive,
        byte entryId)
    {
        var entry = dax.ReadEntry(
            archive,
            entryId,
            MaximumEntryLength);
        var data = entry.Data.AsSpan();
        if (data.IsEmpty)
        {
            throw new InvalidDataException(
                $"DAX sprite entry {entryId} is empty.");
        }

        var frameCount = data[0];
        if (frameCount is 0 or > 8)
        {
            throw new InvalidDataException(
                $"DAX sprite entry {entryId} has an invalid frame count.");
        }

        var frames = new DaxSpriteFrame[frameCount];
        var offset = 1;
        for (var frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            Require(data, offset, FrameHeaderLength, entryId);
            var height = BinaryPrimitives.ReadUInt16LittleEndian(
                data[(offset + 4)..]);
            var width = BinaryPrimitives.ReadUInt16LittleEndian(
                data[(offset + 6)..]);
            var originX = BinaryPrimitives.ReadInt16LittleEndian(
                data[(offset + 8)..]);
            var originY = BinaryPrimitives.ReadInt16LittleEndian(
                data[(offset + 10)..]);
            if (height is 0 or > 200 || width is 0 or > 40)
            {
                throw new InvalidDataException(
                    $"DAX sprite entry {entryId} has invalid frame dimensions.");
            }

            offset += FrameHeaderLength;
            var packedLength = checked(height * width * 4);
            Require(data, offset, packedLength, entryId);
            frames[frameIndex] = new(
                height,
                width,
                originX,
                originY,
                Expand(data.Slice(offset, packedLength), height, width));
            offset += packedLength;
        }

        if (offset != data.Length)
        {
            throw new InvalidDataException(
                $"DAX sprite entry {entryId} has trailing data.");
        }

        return new(frames);
    }

    private static PictureFrameMask Expand(
        ReadOnlySpan<byte> packed,
        int height,
        int width)
    {
        var pixelWidth = width * 8;
        var pixels = new byte[pixelWidth * height];
        var transparent = new bool[pixels.Length];
        var source = 0;
        for (var y = 0; y < height; y++)
        {
            for (var cellX = 0; cellX < width; cellX++)
            {
                var destination = y * pixelWidth + cellX * 8;
                for (var chunk = 0; chunk < 4; chunk++)
                {
                    var value = packed[source++];
                    Set(destination + chunk * 2, (byte)(value >> 4));
                    Set(destination + chunk * 2 + 1, (byte)(value & 0x0F));
                }
            }
        }
        return new(pixels, transparent);

        void Set(int index, byte color)
        {
            // The mask comes first (ExpandPicFrames), the remap after it
            // (RemapPic), so a remapped 13 is an opaque black.
            transparent[index] = color == TransparentColor;
            pixels[index] = color == 13 ? (byte)0 : color;
        }
    }

    private static void Require(
        ReadOnlySpan<byte> data,
        int offset,
        int length,
        byte entryId)
    {
        if (offset < 0 || length < 0 || offset > data.Length - length)
        {
            throw new InvalidDataException(
                $"DAX sprite entry {entryId} is truncated.");
        }
    }
}
