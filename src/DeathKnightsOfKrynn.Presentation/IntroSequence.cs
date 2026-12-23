using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>Where the introduction is.</summary>
public enum IntroStep
{
    /// <summary>The TITLE pictures 1 to 4 (<see cref="IntroSequence.PictureCount"/>).</summary>
    Pictures,

    /// <summary>The credits screen, held until a key.</summary>
    Credits,

    /// <summary>intro.pas:FinishIntroduction has run.</summary>
    Done,
}

/// <summary>
/// intro.pas:Introduction (63-93): the title sequence FixMain runs at start-up. TITLE pictures 1 and 2 fill the screen, 3 and 4
/// are drawn from row 11, held 5, 5, 5 and 20 seconds; a key during any of them skips to the credits, which wait for a key and
/// end the introduction. The opening music, MUSIC.DAX block 1 (<see cref="MusicBlock"/>), starts with the first picture.
/// </summary>
// Unimplemented: the "play demo" menu that FixMain shows after the introduction (fixmain.pas:60-66, a horizontal menu with a three
// second timeout) and the demo itself; the game goes on to the character start at once.
public sealed class IntroSequence(Func<byte, DaxPicture?> loadTitle, CanvasText text, DkkFrames frames)
{
    public const int PictureCount = 4;

    private const byte Black = 0;
    private const byte Yellow = 14;
    private const byte White = 15;
    private const byte LightGreen = 10;

    // intro.pas:76, 79, 82, 85: the seconds each picture is held (DelayOrKey, 31-37).
    private static readonly double[] HoldSeconds = [5, 5, 5, 20];

    // intro.pas:68-71: the moons are full when the game has just been set up (gameinit.pas:133-135).
    private static readonly int[] FullMoons = [2, 2, 2];

    private int picture;
    private double heldMilliseconds;

    public IntroStep Step { get; private set; } = IntroStep.Pictures;

    /// <summary>The music block the introduction starts when it begins (intro.pas:70, Music.StartMusic(1)).</summary>
    public byte MusicBlock => 1;

    /// <summary>The screen is cleared and the first picture shown (intro.pas:68-72); the caller starts the music.</summary>
    public void Start(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.Clear(Black);
        picture = 0;
        heldMilliseconds = 0;
        Step = IntroStep.Pictures;
        ShowPicture(canvas);
    }

    /// <summary>One frame: time passes, and a key (or mouse button) skips to the credits, or ends them. True once the introduction is over.</summary>
    public bool Advance(IndexedCanvas canvas, double elapsedMilliseconds, bool keyPressed)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        switch (Step)
        {
            case IntroStep.Pictures:
                heldMilliseconds += elapsedMilliseconds;
                if (keyPressed)
                {
                    ShowCredits(canvas);
                }
                else if (heldMilliseconds >= HoldSeconds[picture] * 1000)
                {
                    picture++;
                    heldMilliseconds = 0;
                    if (picture >= PictureCount)
                    {
                        ShowCredits(canvas);
                    }
                    else
                    {
                        ShowPicture(canvas);
                    }
                }
                break;
            case IntroStep.Credits:
                // intro.pas:46: DelayOrKey(10000) waits 10,000 seconds, in effect for a key.
                heldMilliseconds += elapsedMilliseconds;
                if (keyPressed || heldMilliseconds >= 10_000 * 1000.0)
                {
                    canvas.Clear(Black);
                    Step = IntroStep.Done;
                }
                break;
        }

        return Step == IntroStep.Done;
    }

    // intro.pas:73, 76-77, 79-80, 82: the first two pictures clear the screen and fill it; the other two are drawn from row 11
    // over what is there.
    // PORT DEFECT: blit.pas:LoadPic (213-246) leaves the picture empty when the entry is missing; here nothing is drawn for it.
    private void ShowPicture(IndexedCanvas canvas)
    {
        if (picture == 1)
        {
            canvas.Clear(Black);
        }

        if (loadTitle((byte)(picture + 1)) is { } title)
        {
            canvas.Draw(title.Frames[0], title.PixelWidth, title.Height, 0, picture < 2 ? 0 : 11 * 8);
        }
    }

    // intro.pas:41-60 (Credits): the window frame and the credit names, then FinishIntroduction (36-37).
    private void ShowCredits(IndexedCanvas canvas)
    {
        canvas.Clear(Black);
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
        Step = IntroStep.Credits;
        heldMilliseconds = 0;
    }
}
