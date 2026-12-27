using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// intro.pas:Introduction (63-93): what DKK gives the shared <see cref="TitleSequence"/>. TITLE pictures 1 and 2 fill the screen, 3 and 4
/// are drawn from row 11, held 5, 5, 5 and 20 seconds. The opening music, MUSIC.DAX block 1 (<see cref="MusicBlock"/>), starts with the
/// first picture and goes on into the title menu.
/// </summary>
public static class DkkIntro
{
    /// <summary>The music block the introduction starts when it begins (intro.pas:70, Music.StartMusic(1)).</summary>
    public const byte MusicBlock = 1;

    private const byte Black = 0;
    private const byte Yellow = 14;
    private const byte White = 15;
    private const byte LightGreen = 10;

    // intro.pas:68-71: the moons are full when the game has just been set up (gameinit.pas:133-135).
    private static readonly int[] FullMoons = [2, 2, 2];

    public static TitleSequence Create(Func<byte, DaxPicture?> loadTitle, CanvasText text, DkkFrames frames)
    {
        ArgumentNullException.ThrowIfNull(loadTitle);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(frames);
        // intro.pas:73-85: the second picture clears the screen first; the third and fourth are drawn over what is there.
        return new(
            [
                new(5, canvas => Show(canvas, loadTitle, 1, 0)),
                new(5, canvas =>
                {
                    canvas.Clear(Black);
                    Show(canvas, loadTitle, 2, 0);
                }),
                new(5, canvas => Show(canvas, loadTitle, 3, 11)),
                new(20, canvas => Show(canvas, loadTitle, 4, 11)),
            ],
            canvas => Credits(canvas, text, frames));
    }

    // PORT DEFECT: blit.pas:LoadPic (213-246) leaves the picture empty when the entry is missing; here nothing is drawn for it.
    private static void Show(IndexedCanvas canvas, Func<byte, DaxPicture?> loadTitle, byte id, int row)
    {
        if (loadTitle(id) is { } title)
        {
            canvas.Draw(title.Frames[0], title.PixelWidth, title.Height, 0, row * CanvasText.CellSize);
        }
    }

    // intro.pas:41-60 (Credits): the window frame and the credit names.
    private static void Credits(IndexedCanvas canvas, CanvasText text, DkkFrames frames)
    {
        frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, FullMoons);
        text.DisplayString(canvas, 2, 1, Yellow, Black, "CREATED BY:SSI SPECIAL PROJECTS TEAM");
        text.DisplayString(canvas, 11, 3, White, Black, "GAME DEVELOPMENT:");
        text.DisplayString(canvas, 4, 4, LightGreen, Black, "KEN HUMPHRIES     DAVE SHELLEY");
        text.DisplayString(canvas, 13, 5, White, Black, "PROGRAMMING:");
        text.DisplayString(canvas, 14, 6, LightGreen, Black, "RUSS BROWN");
        text.DisplayString(canvas, 1, 8, White, Black, "ENCOUNTER CODE:");
        text.DisplayString(canvas, 4, 9, LightGreen, Black, "RHONDA GILBERT    KEN EKLUND");
        text.DisplayString(canvas, 4, 10, LightGreen, Black, "CAROLYN BICKFORD  GARY SHOCKLEY");
        text.DisplayString(canvas, 4, 11, LightGreen, Black, "CYRUS HARRIS      ALAN MARENCO");
        text.DisplayString(canvas, 4, 12, LightGreen, Black, "TERREA THOMPSON");
        text.DisplayString(canvas, 1, 13, White, Black, "GRAPHIC ARTS:");
        text.DisplayString(canvas, 4, 14, LightGreen, Black, "MAURINE STARKEY   MIKE PROVENZA");
        text.DisplayString(canvas, 4, 15, LightGreen, Black, "LAURA BOWEN       CYRUS LUM");
        text.DisplayString(canvas, 4, 16, LightGreen, Black, "FRED BUTTS        DANIEL COLON,JR.");
        text.DisplayString(canvas, 1, 17, White, Black, "PLAYTEST:");
        text.DisplayString(canvas, 4, 18, LightGreen, Black, "JOHN KIRK         JEFF SHOTWELL");
        text.DisplayString(canvas, 4, 19, LightGreen, Black, "MIKE GILMARTIN    GLEN CURETON");
        text.DisplayString(canvas, 4, 20, LightGreen, Black, "PHIL ALNE         ERIK FLOM");
        text.DisplayString(canvas, 1, 21, White, Black, "MUSIC:");
        text.DisplayString(canvas, 4, 22, LightGreen, Black, "\"THE FAT MAN\"     DAVE GOVETT");
    }
}
