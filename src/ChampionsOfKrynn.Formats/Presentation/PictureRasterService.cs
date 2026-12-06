namespace ChampionsOfKrynn.Formats.Presentation;

public sealed class PictureRasterService
{
    public PictureFrameMask CreateMask(
        DaxPicture picture,
        int frameIndex,
        byte transparentColor)
    {
        ArgumentNullException.ThrowIfNull(picture);
        if ((uint)frameIndex >= picture.Frames.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(frameIndex));
        }

        var source = picture.Frames[frameIndex];
        var pixels = source.ToArray();
        var transparent =
            new bool[pixels.Length];
        for (var index = 0; index < pixels.Length; index++)
        {
            if (pixels[index] != transparentColor)
            {
                continue;
            }
            transparent[index] = true;
            pixels[index] = 0;
        }
        return new(pixels, transparent);
    }

    public byte[] MirrorHorizontally(
        DaxPicture picture,
        int frameIndex)
    {
        ArgumentNullException.ThrowIfNull(picture);
        if ((uint)frameIndex >= picture.Frames.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(frameIndex));
        }

        var source = picture.Frames[frameIndex];
        var result = new byte[source.Length];
        for (var row = 0; row < picture.Height; row++)
        {
            var rowStart =
                row * picture.PixelWidth;
            for (var column = 0;
                 column < picture.PixelWidth;
                 column++)
            {
                result[
                    rowStart + column] =
                    source[
                        rowStart +
                        picture.PixelWidth -
                        column -
                        1];
            }
        }
        return result;
    }

    public void BlitClipped(
        byte[] destination,
        int destinationWidth,
        int destinationHeight,
        PictureFrameMask source,
        int sourceWidth,
        int sourceHeight,
        int destinationX,
        int destinationY,
        bool useMask)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            destinationWidth,
            0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            destinationHeight,
            0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            sourceWidth,
            0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            sourceHeight,
            0);
        var expectedDestination =
            checked(destinationWidth * destinationHeight);
        var expectedSource =
            checked(sourceWidth * sourceHeight);
        if (destination.Length != expectedDestination ||
            source.Pixels.Length != expectedSource ||
            source.Transparent.Length != expectedSource)
        {
            throw new ArgumentException(
                "Raster dimensions do not match their buffers.");
        }

        for (var sourceY = 0;
             sourceY < sourceHeight;
             sourceY++)
        {
            var y = destinationY + sourceY;
            if ((uint)y >= destinationHeight)
            {
                continue;
            }
            for (var sourceX = 0;
                 sourceX < sourceWidth;
                 sourceX++)
            {
                var x = destinationX + sourceX;
                if ((uint)x >= destinationWidth)
                {
                    continue;
                }
                var sourceIndex =
                    sourceY * sourceWidth + sourceX;
                if (useMask &&
                    source.Transparent[sourceIndex])
                {
                    continue;
                }
                destination[
                    y * destinationWidth + x] =
                    source.Pixels[sourceIndex];
            }
        }
    }
}
