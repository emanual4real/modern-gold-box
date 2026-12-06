namespace ChampionsOfKrynn.Formats.Presentation;

public sealed class IconSpriteBlitter
{
    public const int CharacterCellPixels = 8;
    public const int MapCellCharacters = 3;

    private readonly PictureRasterService raster = new();

    public void Draw(
        DaxPicture firstFrame,
        DaxPicture secondFrame,
        byte[] destination,
        int destinationWidth,
        int destinationHeight,
        int mapColumn,
        int mapRow,
        byte facing,
        byte frame,
        byte transparentColor = 0)
    {
        ArgumentNullException.ThrowIfNull(firstFrame);
        ArgumentNullException.ThrowIfNull(secondFrame);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            frame,
            1);
        var source = frame == 0
            ? firstFrame
            : secondFrame;
        if (source.Frames.Count == 0 ||
            source.Height != firstFrame.Height ||
            source.PixelWidth != firstFrame.PixelWidth ||
            firstFrame.Frames.Count == 0 ||
            secondFrame.Frames.Count == 0)
        {
            throw new ArgumentException(
                "Icon animation frames must have matching dimensions.");
        }
        var mask = raster.CreateMask(
            source,
            0,
            transparentColor);
        if (facing > 3)
        {
            mask = Mirror(
                mask,
                source.PixelWidth,
                source.Height);
        }
        raster.BlitClipped(
            destination,
            destinationWidth,
            destinationHeight,
            mask,
            source.PixelWidth,
            source.Height,
            checked(mapColumn *
                MapCellCharacters *
                CharacterCellPixels),
            checked(mapRow *
                MapCellCharacters *
                CharacterCellPixels),
            useMask: true);
    }

    private static PictureFrameMask Mirror(
        PictureFrameMask source,
        int width,
        int height)
    {
        var pixels = new byte[source.Pixels.Length];
        var transparent =
            new bool[source.Transparent.Length];
        for (var row = 0; row < height; row++)
        {
            var rowStart = row * width;
            for (var column = 0;
                 column < width;
                 column++)
            {
                var sourceIndex =
                    rowStart + width - column - 1;
                var destinationIndex =
                    rowStart + column;
                pixels[destinationIndex] =
                    source.Pixels[sourceIndex];
                transparent[destinationIndex] =
                    source.Transparent[sourceIndex];
            }
        }
        return new(pixels, transparent);
    }
}
