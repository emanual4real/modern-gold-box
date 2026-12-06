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
        IReadOnlyList<byte>? iconColors = null)
    {
        ArgumentNullException.ThrowIfNull(body);
        var width = body.PixelWidth;
        var height = body.Height;
        if (body.Frames.Count == 0 ||
            head is not null && head.Frames.Count == 0)
        {
            throw new InvalidDataException(
                "Combat sprite layers require at least one frame.");
        }

        var pixels = body.Frames[0].ToArray();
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
        var headPixels = head.Frames[0];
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
