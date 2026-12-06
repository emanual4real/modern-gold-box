using System.Buffers.Binary;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Presentation;

public sealed class DaxPictureAnimationCodec
{
    private const int FrameHeaderLength = 21;
    private const int MaximumEntryLength = 65535;

    private readonly DaxArchiveCodec dax = new();

    public DaxPicture Read(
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
                $"DAX picture animation entry {entryId} is empty.");
        }

        var frameCount = data[0];
        if (frameCount is 0 or > 8)
        {
            throw new InvalidDataException(
                $"DAX picture animation entry {entryId} has an invalid frame count.");
        }

        var frames = new byte[frameCount][];
        var durations = new long[frameCount];
        var offset = 1;
        ushort firstHeight = 0;
        ushort firstWidth = 0;
        ushort originX = 0;
        ushort originY = 0;
        byte[]? xorBase = null;
        for (var frameIndex = 0;
             frameIndex < frameCount;
             frameIndex++)
        {
            Require(
                data,
                offset,
                FrameHeaderLength,
                entryId);
            durations[frameIndex] =
                BinaryPrimitives.ReadInt32LittleEndian(
                    data[offset..]);
            var height = BinaryPrimitives.ReadUInt16LittleEndian(
                data[(offset + 4)..]);
            var width = BinaryPrimitives.ReadUInt16LittleEndian(
                data[(offset + 6)..]);
            var x = BinaryPrimitives.ReadUInt16LittleEndian(
                data[(offset + 8)..]);
            var y = BinaryPrimitives.ReadUInt16LittleEndian(
                data[(offset + 10)..]);
            if (height == 0 ||
                width == 0 ||
                width > 40 ||
                height > 200)
            {
                throw new InvalidDataException(
                    $"DAX picture animation entry {entryId} has invalid frame dimensions.");
            }
            if (frameIndex == 0)
            {
                firstHeight = height;
                firstWidth = width;
                originX = x;
                originY = y;
            }
            else if (height != firstHeight ||
                     width != firstWidth)
            {
                throw new InvalidDataException(
                    $"DAX picture animation entry {entryId} changes frame dimensions.");
            }

            offset += FrameHeaderLength;
            var packedLength = checked(height * width * 4);
            Require(data, offset, packedLength, entryId);
            var packed = data.Slice(offset, packedLength).ToArray();
            if (frameIndex == 0)
            {
                xorBase = packed;
            }
            else
            {
                for (var index = 0;
                     index < packed.Length;
                     index++)
                {
                    packed[index] ^= xorBase![index];
                }
            }

            frames[frameIndex] = Expand(
                packed,
                height,
                width);
            offset += packedLength;
        }

        if (offset != data.Length)
        {
            throw new InvalidDataException(
                $"DAX picture animation entry {entryId} has trailing data.");
        }

        return new(
            firstHeight,
            firstWidth,
            originX,
            originY,
            frames,
            durations);
    }

    private static byte[] Expand(
        byte[] packed,
        int height,
        int width)
    {
        var pixelWidth = checked(width * 8);
        var pixels = new byte[checked(pixelWidth * height)];
        var sourceOffset = 0;
        for (var y = 0; y < height; y++)
        {
            for (var cellX = 0; cellX < width; cellX++)
            {
                var destination =
                    y * pixelWidth + cellX * 8;
                for (var chunk = 0; chunk < 4; chunk++)
                {
                    var value = packed[sourceOffset++];
                    pixels[destination + chunk * 2] =
                        checked((byte)(value >> 4));
                    pixels[destination + chunk * 2 + 1] =
                        checked((byte)(value & 0x0f));
                }
            }
        }
        return pixels;
    }

    private static void Require(
        ReadOnlySpan<byte> data,
        int offset,
        int length,
        byte entryId)
    {
        if (offset < 0 ||
            length < 0 ||
            offset > data.Length - length)
        {
            throw new InvalidDataException(
                $"DAX picture animation entry {entryId} is truncated.");
        }
    }
}
