using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Presentation;

public sealed class DaxPictureCodec
{
    public const int HeaderLength = 17;
    public const int MaximumEntryLength = 65535;

    private readonly DaxArchiveCodec dax = new();

    public DaxPicture Read(
        ReadOnlySpan<byte> archive,
        byte entryId)
    {
        var entry = dax.ReadEntry(
            archive,
            entryId,
            MaximumEntryLength);
        var data = entry.Data;
        if (data.Length < HeaderLength)
        {
            throw new InvalidDataException(
                $"DAX picture entry {entryId} is shorter than its header.");
        }

        var header = new LittleEndianReader(
            data.AsSpan(0, HeaderLength));
        var height = header.ReadUInt16();
        var width = header.ReadUInt16();
        var originX = header.ReadUInt16();
        var originY = header.ReadUInt16();
        var count = header.ReadByte();
        var pixelWidth = checked(width * 8);
        var frameBytes = checked(height * width * 4);
        var expected = checked(HeaderLength + frameBytes * count);
        if (height == 0 ||
            width == 0 ||
            count == 0 ||
            pixelWidth > MonoGameScreenWidth ||
            height > MonoGameScreenHeight ||
            expected != data.Length)
        {
            throw new InvalidDataException(
                $"DAX picture entry {entryId} has invalid dimensions or length.");
        }

        var frames = new byte[count][];
        var sourceOffset = HeaderLength;
        for (var frame = 0; frame < count; frame++)
        {
            var pixels = new byte[
                checked(pixelWidth * height)];
            for (var y = 0; y < height; y++)
            {
                for (var cellX = 0; cellX < width; cellX++)
                {
                    var destination = checked(
                        y * pixelWidth + cellX * 8);
                    for (var chunk = 0; chunk < 4; chunk++)
                    {
                        var packed = data[sourceOffset++];
                        pixels[destination + chunk * 2] =
                            checked((byte)(packed >> 4));
                        pixels[destination + chunk * 2 + 1] =
                            checked((byte)(packed & 0x0f));
                    }
                }
            }
            frames[frame] = pixels;
        }

        return new(
            height,
            width,
            originX,
            originY,
            frames);
    }

    private const int MonoGameScreenWidth = 320;
    private const int MonoGameScreenHeight = 200;
}
