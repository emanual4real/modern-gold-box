using ModernGoldBox.Presentation;

namespace PoolOfRadiance.Presentation;

/// <summary>The title pictures and credits (OVL01.PAS, ShowTitleScreen and ShowCredits).</summary>
// Unimplemented: the palette animation on the second picture (OVL01.PAS:ShowTitleScreen), which did not fire in the
// decompilation's oracle run, and the second picture being left out when POOL.CFG lacks the F line.
// Unimplemented: the code wheel (OVL02.PAS:CheckCodeWheel), decision D4 in docs/dev/PoR/PLAN.md.
public static class PoolOfRadianceTitle
{
    private const byte LightGreen = 10, LightCyan = 11, Yellow = 14;

    public static TitleSequence Create(PoolOfRadianceGraphics graphics, CanvasText text)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(text);
        TitleScreen Screen(byte block)
        {
            var picture = graphics.Picture("TITLE.DAX", block);
            return new(5, canvas => canvas.Draw(picture.Frames[0], picture.PixelWidth, picture.Height, 0, 0));
        }

        // DECIDED (user, 2026-12-27): DKK's keys for PoR too. OVL01.PAS:89-151, ShowTitleScreen, moves on one picture on
        // a key, and OVL01.PAS:37-87, ShowCredits, holds the credits ten seconds; here a key skips to the credits, which
        // wait for a key.
        // PORT DEFECT: OVL01.PAS:39-40, ShowCredits, draws two framed windows round the credits (rows 1-3 and 5-23);
        // here the text is drawn on black with no frames.
        return new([Screen(1), Screen(2)], canvas => DrawCredits(canvas, text));
    }

    private static void DrawCredits(IndexedCanvas canvas, CanvasText text)
    {
        void At(int column, int row, byte color, string line) => text.DisplayString(canvas, column, row, color, 0, line);
        At(5, 1, LightGreen, "scenario created by:");
        At(26, 1, Yellow, "tsr, inc.");
        At(15, 2, LightGreen, "jim ward");
        At(2, 3, LightGreen, "david cook,steve winter,mike breault");
        At(1, 5, LightGreen, "game created by:");
        At(18, 5, Yellow, "ssi special projects");
        At(14, 6, LightCyan, "version 1.3");
        At(2, 7, Yellow, "programming:");
        At(20, 7, Yellow, "original");
        At(2, 8, LightCyan, "scot bayless");
        At(20, 8, Yellow, "programming:");
        At(2, 9, LightCyan, "brad myers");
        At(20, 9, LightCyan, "keith brors");
        At(2, 10, LightCyan, "russ brown");
        At(20, 10, LightCyan, "brad myers");
        At(2, 11, LightCyan, "ted greer");
        At(2, 13, Yellow, "graphic arts:");
        At(20, 13, Yellow, "encounter coding:");
        At(2, 14, LightCyan, "tom wahl");
        At(20, 14, LightCyan, "paul murray");
        At(2, 15, LightCyan, "fred butts");
        At(20, 15, LightCyan, "russ brown");
        At(2, 16, LightCyan, "darla marasco");
        At(20, 16, LightCyan, "victor penman");
        At(2, 17, LightCyan, "susan halbleib");
        At(20, 17, LightCyan, "dave shelley");
        At(2, 19, Yellow, "project manager");
        At(20, 19, Yellow, "developer:");
        At(2, 20, LightCyan, "victor penman");
        At(20, 20, LightCyan, "george mac donald");
        At(2, 22, Yellow, "testing:");
        At(11, 22, LightCyan, "joel billings,steve salyer");
        At(2, 23, LightCyan, "james kucera,robert daly,rick white");
    }
}
