using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace PoolOfRadiance.Presentation;

/// <summary>The ending narrative (OVL18.PAS:ShowEndingNarrative, 57-107): the FINAL pictures and the last speeches.</summary>
public static class PoolEnding
{
    private const byte LightGreen = 10;

    /// <summary>
    /// Plays the ending on the canvas. Each value is how long, in milliseconds, what has been drawn stays before the next
    /// step is asked for. Keys do not shorten it, as in the original.
    /// </summary>
    public static IEnumerable<double> Play(
        IndexedCanvas canvas, PoolOfRadianceGraphics graphics, CanvasText text, int tileSet, int partySize, byte gameSpeed)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(text);
        var archive = $"FINAL{tileSet}.DAX";
        // OVL18.PAS:70: the dragon's animations run more often at a faster speed.
        var cycles = (10 - gameSpeed) * 5 / 2;

        Speech("Mortally wounded, the dragon roars!", "The spirit of Tyranthraxus flares up", "from the dragon's body.");
        Still(1, 1, 1);
        foreach (var wait in Animate(2, 3, 5, cycles))
        {
            yield return wait;
        }
        Still(3, 1, 1);
        // OVL18.PAS:73-87: the party's members, shown by how many they are.
        if (partySize > 1)
        {
            Still(4, 1, 12);
        }
        if (partySize > 2)
        {
            Still(5, 14, 10);
        }
        if (partySize > 3)
        {
            Still(6, 1, 10);
        }
        Speech("\"Fools, you have but slain the body", "I possessed.  I cannot be defeated!\"",
            "With the power of the pool of radiance", "which I moved here, to my lair,",
            "I will still rule, by possessing one", "of you!\"");
        foreach (var wait in Animate(7, 3, 1, cycles))
        {
            yield return wait;
        }
        Speech("\"No Lord Bane!  I can still rule here!", "I have not failed.  Do not call me back",
            "through the pool!\"", "Noooo...");
        foreach (var wait in Animate(8, 3, 1, 1))
        {
            yield return wait;
        }
        // DECIDED (user, 2026-12-29): paced as in DKK; OVL18.PAS:102-104 waits three times DelayByGameSpeed's 225
        // milliseconds a step (RES06.PAS:550).
        yield return 3 * gameSpeed * 100;

        // OVL18.PAS:63 and 88: the text window, rows 17 to 22.
        void Speech(params string[] lines)
        {
            CanvasText.ClearRect(canvas, 1, 17, 38, 22);
            for (var line = 0; line < lines.Length; line++)
            {
                text.DisplayString(canvas, 1, 17 + line, LightGreen, 0, lines[line]);
            }
        }

        void Still(byte block, int column, int row) => Frame(graphics.Picture(archive, block), 0, column, row);

        void Frame(DaxPicture picture, int frame, int column, int row) =>
            canvas.Draw(picture.Frames[frame], picture.PixelWidth, picture.Height, column * 8, row * 8);

        // OVL18.PAS:22-49, AnimateFinalPicture: each frame stays for its duration times the speed plus 3, in hundredths
        // of a second.
        IEnumerable<double> Animate(byte block, int column, int row, int passes)
        {
            var picture = graphics.Animation(archive, block);
            for (var pass = 0; pass < passes; pass++)
            {
                for (var frame = 0; frame < picture.Frames.Count; frame++)
                {
                    Frame(picture, frame, column, row);
                    yield return (picture.FrameDurations?[frame] ?? 0) * (gameSpeed + 3) * 10.0;
                }
            }
        }
    }
}
