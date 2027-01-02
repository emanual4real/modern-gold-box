using System.Buffers.Binary;

namespace PoolsOfDarkness.Formats.Graphics;

/// <summary>
/// Reads the pictures of Pools of Darkness from a decompressed DAX entry. There is no Pascal source: the addresses
/// below are in the Ghidra output under "origin source/pools-of-darkness/decomp/GAME". docs/dev/PoD/pictures.md describes
/// the layouts.
/// </summary>
public static class PoolsPictureReader
{
    private const int MaximumHeight = 200;
    private const int MaximumWidthCells = 40;

    // ovl29 entry 2 clamps the last frame number to 8, so a longer frame table would be misread.
    private const int MaximumLastFrame = 8;

    /// <summary>A still picture (res_01C3, 11c3:00b9 and 11c3:03ff).</summary>
    /// <exception cref="InvalidDataException">The entry is not exactly one still picture.</exception>
    public static PoolsPicture ReadStill(ReadOnlySpan<byte> entry)
    {
        var at = 0;
        var height = Take(entry, ref at, 1)[0];
        var widthCells = Take(entry, ref at, 1)[0];
        var originX = Word(entry, ref at);
        var originY = Word(entry, ref at);
        var frameCount = Word(entry, ref at);
        var firstColor = Take(entry, ref at, 1)[0];
        var colorCount = Take(entry, ref at, 1)[0] + 1;
        CheckShape(height, widthCells, firstColor, colorCount);
        var palette = Take(entry, ref at, colorCount * 3).ToArray();
        var colorTable = Take(entry, ref at, colorCount / 2).ToArray();
        Take(entry, ref at, firstColor == 32 && colorCount == 112 ? 32 : 4);

        var frameLength = height * widthCells * 8;
        if (frameCount == 0 || entry.Length - at != (long)frameCount * frameLength)
        {
            throw new InvalidDataException(
                $"A still picture of {frameCount} frames of {frameLength} bytes does not fill the remaining {entry.Length - at}.");
        }

        var frames = new byte[frameCount][];
        for (var frame = 0; frame < frameCount; frame++)
        {
            frames[frame] = Take(entry, ref at, frameLength).ToArray();
        }

        return new(height, widthCells, originX, originY, firstColor, palette, colorTable, frames);
    }

    /// <summary>An animated picture (ovl29 entry 2).</summary>
    /// <remarks>
    /// Pixels are returned as stored. For SPRIT archives the game then swaps values 0 and 13 and uses 13 as the
    /// transparent color, so a stored 0 is the transparent pixel of a sprite.
    /// </remarks>
    /// <exception cref="InvalidDataException">The entry is not exactly one animation.</exception>
    public static PoolsAnimation ReadAnimation(ReadOnlySpan<byte> entry)
    {
        var at = 0;
        var height = Word(entry, ref at);
        var widthCells = Word(entry, ref at);
        var originX = Word(entry, ref at);
        var originY = Word(entry, ref at);
        var lastFrame = Take(entry, ref at, 1)[0];
        var firstColor = Take(entry, ref at, 1)[0];
        // Unlike a still picture, this byte is the count itself.
        var colorCount = Take(entry, ref at, 1)[0];
        CheckShape(height, widthCells, firstColor, colorCount);
        var palette = Take(entry, ref at, colorCount * 3).ToArray();
        var colorTable = Take(entry, ref at, colorCount / 2).ToArray();
        Take(entry, ref at, 4);
        var keyFrame = Take(entry, ref at, 1)[0];
        var repeatFrom = Take(entry, ref at, 1)[0];
        if (lastFrame > MaximumLastFrame || keyFrame > lastFrame || repeatFrom > lastFrame)
        {
            throw new InvalidDataException(
                $"Invalid frame numbers: last {lastFrame}, key {keyFrame}, repeat from {repeatFrom}.");
        }

        var sizes = new int[lastFrame + 1];
        var delays = new byte[lastFrame + 1];
        for (var frame = 0; frame <= lastFrame; frame++)
        {
            sizes[frame] = Word(entry, ref at);
            delays[frame] = Take(entry, ref at, 1)[0];
        }

        var frames = new byte[lastFrame + 1][];
        for (var frame = 0; frame <= lastFrame; frame++)
        {
            frames[frame] = Unpack(Take(entry, ref at, sizes[frame]), height * widthCells * 8);
        }

        if (at != entry.Length)
        {
            throw new InvalidDataException($"An animation has {entry.Length - at} bytes after its last frame.");
        }

        // 1111:0127: every other frame is XORed with the key frame.
        for (var frame = 0; frame <= lastFrame; frame++)
        {
            if (frame == keyFrame)
            {
                continue;
            }

            for (var i = 0; i < frames[frame].Length; i++)
            {
                frames[frame][i] ^= frames[keyFrame][i];
            }
        }

        return new(
            new(height, widthCells, originX, originY, firstColor, palette, colorTable, frames),
            keyFrame,
            repeatFrom,
            delays);
    }

    // 1111:014f. Like DAX run-length coding, except that a repeat is 257 - n bytes, not 256 - n.
    private static byte[] Unpack(ReadOnlySpan<byte> packed, int length)
    {
        var output = new byte[length];
        int at = 0, written = 0;
        while (at < packed.Length)
        {
            var control = Take(packed, ref at, 1)[0];
            var count = control <= 0x7F ? control + 1 : 257 - control;
            if (count > length - written)
            {
                throw new InvalidDataException($"A packed frame is longer than its {length} pixels.");
            }

            if (control <= 0x7F)
            {
                Take(packed, ref at, count).CopyTo(output.AsSpan(written));
            }
            else
            {
                output.AsSpan(written, count).Fill(Take(packed, ref at, 1)[0]);
            }

            written += count;
        }

        return written == length
            ? output
            : throw new InvalidDataException($"A packed frame holds {written} of its {length} pixels.");
    }

    private static void CheckShape(int height, int widthCells, int firstColor, int colorCount)
    {
        if (height is 0 or > MaximumHeight || widthCells is 0 or > MaximumWidthCells || firstColor + colorCount > 256)
        {
            throw new InvalidDataException(
                $"Invalid picture: height {height}, width {widthCells} cells, colors {firstColor}+{colorCount}.");
        }
    }

    private static int Word(ReadOnlySpan<byte> data, ref int at) =>
        BinaryPrimitives.ReadUInt16LittleEndian(Take(data, ref at, 2));

    private static ReadOnlySpan<byte> Take(ReadOnlySpan<byte> data, ref int at, int count)
    {
        if (count > data.Length - at)
        {
            throw new InvalidDataException("The picture data is truncated.");
        }

        var taken = data.Slice(at, count);
        at += count;
        return taken;
    }
}
