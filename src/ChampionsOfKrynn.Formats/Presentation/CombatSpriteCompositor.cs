namespace ChampionsOfKrynn.Formats.Presentation;

public static class CombatSpriteCompositor
{
    public static byte[] Compose(
        DaxPicture body,
        DaxPicture? head)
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
            return pixels;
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
        return pixels;
    }
}
