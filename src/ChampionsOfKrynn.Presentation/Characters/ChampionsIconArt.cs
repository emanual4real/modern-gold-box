using ChampionsOfKrynn.Formats.Presentation;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Characters;

/// <summary>CoK's pictures for the shared <see cref="IconEditor"/>: CHEAD and CBODY, over COMSPR entry 25 (gameinit.pas:215).</summary>
public sealed class ChampionsIconArt(
    Func<byte, DaxPicture>? head,
    Func<byte, DaxPicture>? body,
    Func<byte, DaxPicture>? generic) : IIconEditorArt
{
    private const byte BackingEntry = 25;

    public byte MaximumHead => 13;

    public byte MaximumBody => 31;

    public IconImage[]? LoadIcon(byte headIndex, byte bodyIndex, byte size, IReadOnlyList<byte> colors)
    {
        if (head is null || body is null)
        {
            return null;
        }
        try
        {
            return [Pose(headIndex, bodyIndex, size, colors, 0), Pose(headIndex, bodyIndex, size, colors, 128)];
        }
        catch (Exception exception) when (IsMissing(exception))
        {
            return null;
        }
    }

    public IconImage? LoadBacking()
    {
        if (generic is null)
        {
            return null;
        }
        try
        {
            var picture = generic(BackingEntry);
            var pixels = picture.Frames[0].Select(color => color == 0 ? IconImage.Transparent : color).ToArray();
            return new IconImage(picture.PixelWidth, picture.Height, pixels);
        }
        catch (Exception exception) when (IsMissing(exception))
        {
            return null;
        }
    }

    // saveload.pas:LoadCharIconAnim: the action pose is 128 entries on, the tall size 64.
    private IconImage Pose(byte headIndex, byte bodyIndex, byte size, IReadOnlyList<byte> colors, int action)
    {
        var offset = action + (size == 2 ? 64 : 0);
        var bodyPicture = body!(checked((byte)(bodyIndex + offset)));
        var composed = CombatSpriteCompositor.ComposeWithOpacity(
            bodyPicture,
            head!(checked((byte)(headIndex + offset))),
            colors,
            0);
        var pixels = composed.Pixels.Select((pixel, index) => composed.Opacity[index] ? pixel : IconImage.Transparent).ToArray();
        return new IconImage(bodyPicture.PixelWidth, bodyPicture.Height, pixels);
    }

    private static bool IsMissing(Exception exception) =>
        exception is KeyNotFoundException or InvalidDataException or EndOfStreamException or FormatException or OverflowException;
}
