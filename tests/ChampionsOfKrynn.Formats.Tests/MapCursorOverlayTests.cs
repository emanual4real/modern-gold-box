using ChampionsOfKrynn.Formats.Presentation;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class MapCursorOverlayTests
{
    [Fact]
    public void DrawCompositesThroughBlackMaskAndRestoresCopy()
    {
        var cursor = new byte[MapCursorOverlay.PixelCount];
        cursor[1] = 15;
        cursor[2] = 0;
        var background =
            Enumerable.Range(0, MapCursorOverlay.PixelCount)
                .Select(index => checked((byte)(index % 16)))
                .ToArray();
        var overlay = new MapCursorOverlay(cursor);

        var composite = overlay.Draw(4, 7, background);

        Assert.True(overlay.Visible);
        Assert.Equal(4, overlay.X);
        Assert.Equal(7, overlay.Y);
        Assert.Equal(15, composite[1]);
        Assert.Equal(background[2], composite[2]);

        composite[0] = 255;
        Assert.Equal(
            background,
            overlay.Restore());
        Assert.False(overlay.Visible);
    }

    [Fact]
    public void RejectsNonTileSizedCursor()
    {
        Assert.Throws<ArgumentException>(
            () => new MapCursorOverlay(
                new byte[23 * 24]));
    }
}
