namespace ModernGoldBox.Presentation;

public sealed class PixelDisplayLayout
{
    public (
        int X,
        int Y,
        int Width,
        int Height) Fit(
            int sourceWidth,
            int sourceHeight,
            int displayWidth,
            int displayHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            sourceWidth,
            0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            sourceHeight,
            0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            displayWidth,
            0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            displayHeight,
            0);

        var scale = Math.Min(
            displayWidth / sourceWidth,
            displayHeight / sourceHeight);
        if (scale < 1)
        {
            scale = 1;
        }
        var width = sourceWidth * scale;
        var height = sourceHeight * scale;
        if (width > displayWidth ||
            height > displayHeight)
        {
            var widthScale =
                (double)displayWidth / sourceWidth;
            var heightScale =
                (double)displayHeight / sourceHeight;
            var fractionalScale =
                Math.Min(widthScale, heightScale);
            width = (int)Math.Floor(
                sourceWidth * fractionalScale);
            height = (int)Math.Floor(
                sourceHeight * fractionalScale);
        }

        return (
            (displayWidth - width) / 2,
            (displayHeight - height) / 2,
            width,
            height);
    }
}
