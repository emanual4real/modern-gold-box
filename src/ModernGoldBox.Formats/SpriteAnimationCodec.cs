using System.Buffers.Binary;
namespace ModernGoldBox.Formats;

/// <summary>
/// portrait.pas:LoadAnimation (DKK, 59-125) for the 'SPRIT' archives: the same frame layout as <see cref="PicAnimationCodec"/> (a count, then per
/// frame a 21-byte header and height*width*4 packed bytes), but the frames are not XORed with the first, and each keeps its own size and origin.
/// A 3D monster sprite has three frames, for the distances 1 to 3 (portrait.pas:Show3DSprite).
/// </summary>
public static class SpriteAnimationCodec
{
    private const int FrameHeaderLength = 21;

    /// <param name="requireExactLength">Rejects an entry with bytes after its last frame.</param>
    public static IReadOnlyList<DaxPicture> Read(ReadOnlySpan<byte> entry, bool requireExactLength = false)
    {
        if (entry.IsEmpty || entry[0] == 0)
        {
            throw new InvalidDataException("A SPRIT entry has no frames.");
        }
        var count = entry[0];
        var frames = new List<DaxPicture>();
        var offset = 1;
        for (var frame = 0; frame < count; frame++)
        {
            if (entry.Length - offset < FrameHeaderLength)
            {
                throw new InvalidDataException("A SPRIT entry is truncated.");
            }
            var duration = BinaryPrimitives.ReadInt32LittleEndian(entry[offset..]);
            var height = BinaryPrimitives.ReadUInt16LittleEndian(entry[(offset + 4)..]);
            var width = BinaryPrimitives.ReadUInt16LittleEndian(entry[(offset + 6)..]);
            var originX = BinaryPrimitives.ReadInt16LittleEndian(entry[(offset + 8)..]);
            var originY = BinaryPrimitives.ReadInt16LittleEndian(entry[(offset + 10)..]);
            if (height == 0 || width == 0 || height > 200 || width > 40)
            {
                throw new InvalidDataException("A SPRIT entry has invalid frame dimensions.");
            }
            offset += FrameHeaderLength;
            var length = height * width * 4;
            if (entry.Length - offset < length)
            {
                throw new InvalidDataException("A SPRIT entry is truncated.");
            }
            var pixels = new byte[length * 2];
            for (var i = 0; i < length; i++)
            {
                pixels[i * 2] = (byte)(entry[offset + i] >> 4);
                pixels[i * 2 + 1] = (byte)(entry[offset + i] & 15);
            }
            offset += length;
            frames.Add(new DaxPicture(height, width, originX, originY, [pixels], [duration]));
        }
        if (requireExactLength && offset != entry.Length)
        {
            throw new InvalidDataException("A SPRIT entry has trailing data.");
        }
        return frames;
    }
}
