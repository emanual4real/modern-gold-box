namespace ChampionsOfKrynn.Formats.Presentation;

public static class CombatSpriteCompositor
{
    public static byte[] Compose(
        DaxPicture body,
        DaxPicture? head,
        IReadOnlyList<byte>? iconColors = null)
    {
        return ComposeWithOpacity(
            body,
            head,
            iconColors).Pixels;
    }

    public static (byte[] Pixels, bool[] Opacity) ComposeWithOpacity(
        DaxPicture body,
        DaxPicture? head,
        IReadOnlyList<byte>? iconColors = null) =>
        ComposeWithOpacity(
            body,
            head,
            iconColors,
            0);

    public static (byte[] Pixels, bool[] Opacity) ComposeWithOpacity(
        DaxPicture body,
        DaxPicture? head,
        IReadOnlyList<byte>? iconColors,
        int frame)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        var width = body.PixelWidth;
        var height = body.Height;
        if (frame >= body.Frames.Count ||
            head is not null && frame >= head.Frames.Count)
        {
            throw new InvalidDataException(
                $"Combat sprite frame {frame} is unavailable.");
        }

        var pixels = body.Frames[frame].ToArray();
        if (head is null)
        {
            var sourceOpacity = pixels
                .Select(color => color != 0)
                .ToArray();
            return (
                Remap(pixels, iconColors),
                sourceOpacity);
        }

        var headWidth = Math.Min(width, head.PixelWidth);
        var headHeight = Math.Min(height, head.Height);
        var headPixels = head.Frames[frame];
        for (var y = 0; y < headHeight; y++)
        {
            for (var x = 0; x < headWidth; x++)
            {
                var color =
                    headPixels[y * head.PixelWidth + x];
                if (color != 0)
                {
                    pixels[y * width + x] = color;
                }
            }
        }
        var compositedOpacity = pixels
            .Select(color => color != 0)
            .ToArray();
        return (
            Remap(pixels, iconColors),
            compositedOpacity);
    }

    /// <summary>
    /// A CPIC creature icon as maptiles.pas:LoadIconAnim loads it (lines
    /// 118-125): color 0 is transparent, then gdconsts.pas:cmapPink8
    /// (lines 450-451) turns color 8 into an opaque black. CHEAD, CBODY and
    /// COMSPR pictures are not recolored (lines 107-117).
    /// </summary>
    public static (byte[] Pixels, bool[] Opacity) ComposeCreatureIcon(
        DaxPicture picture)
    {
        var (pixels, opacity) = ComposeWithOpacity(picture, null);
        for (var index = 0; index < pixels.Length; index++)
        {
            if (pixels[index] == 8)
            {
                pixels[index] = 0;
            }
        }
        return (pixels, opacity);
    }

    private static byte[] Remap(
        byte[] pixels,
        IReadOnlyList<byte>? iconColors)
    {
        if (iconColors is null ||
            iconColors.Count < 6)
        {
            return pixels;
        }
        byte[] defaultColors = [1, 2, 3, 4, 6, 7];
        for (var index = 0; index < pixels.Length; index++)
        {
            var color = pixels[index];
            for (var part = 0; part < 6; part++)
            {
                var source = defaultColors[part];
                if (color == source)
                {
                    pixels[index] =
                        (byte)(iconColors[part] & 0x0F);
                    break;
                }
                if (color == source + 8)
                {
                    pixels[index] =
                        (byte)((iconColors[part] & 0xF0) >> 4);
                    break;
                }
            }
        }
        return pixels;
    }
}
