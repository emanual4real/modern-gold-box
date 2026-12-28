using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Characters;

/// <summary>CoK's pictures for the shared <see cref="HeadAndBodyIconArt"/>, over COMSPR entry 25 (gameinit.pas:215).</summary>
public static class ChampionsIconArt
{
    private const byte BackingEntry = 25;

    public static HeadAndBodyIconArt Create(
        Func<byte, DaxPicture>? head, Func<byte, DaxPicture>? body, Func<byte, DaxPicture>? generic) =>
        new(head, body, () => generic is null ? null : Unmapped(generic(BackingEntry)));

    /// <summary>A COMSPR picture: color 0 is transparent and, unlike an icon, color 8 stays (maptiles.pas:107-117).</summary>
    public static IconImage Unmapped(DaxPicture picture)
    {
        ArgumentNullException.ThrowIfNull(picture);
        return new(
            picture.PixelWidth, picture.Height,
            [.. picture.Frames[0].Select(color => color == 0 ? IconImage.Transparent : color)]);
    }
}
