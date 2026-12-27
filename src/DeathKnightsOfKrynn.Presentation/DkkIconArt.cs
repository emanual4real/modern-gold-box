using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>DKK's pictures for the shared <see cref="IconEditor"/>: CHEAD and CBODY, over animation slot 28.</summary>
// PORT DEFECT: chargen.pas:1371-1373 draw the old and new icons over a tile of the combat map (slot 28) in the colors of the combat
// palette; this draws slot 28 (COMSPR entry 15, gameinit.pas:225-226) but in the port's own palette, not the combat palette's.
public sealed class DkkIconArt(DkkGraphics graphics) : IIconEditorArt
{
    private const byte BackingEntry = 15;

    public byte MaximumHead => 13;

    public byte MaximumBody => 31;

    public IconImage[]? LoadIcon(byte head, byte body, byte size, IReadOnlyList<byte> colors)
    {
        try
        {
            return graphics.LoadCharIcon(head, body, size, colors);
        }
        catch (Exception exception) when (IsMissing(exception))
        {
            return null;
        }
    }

    public IconImage? LoadBacking()
    {
        try
        {
            return graphics.LoadCombatOverlay(BackingEntry);
        }
        catch (Exception exception) when (IsMissing(exception))
        {
            return null;
        }
    }

    private static bool IsMissing(Exception exception) =>
        exception is KeyNotFoundException or InvalidDataException or IndexOutOfRangeException;
}
