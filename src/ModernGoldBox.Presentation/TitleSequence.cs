namespace ModernGoldBox.Presentation;

/// <summary>Where the introduction is.</summary>
public enum TitleStep
{
    /// <summary>The title screens.</summary>
    Screens,

    /// <summary>The credits screen, held until a key.</summary>
    Credits,

    /// <summary>The introduction is over.</summary>
    Done,
}

/// <summary>One title screen: what it draws over what is there, and the seconds it is held.</summary>
public sealed record TitleScreen(double Seconds, Action<IndexedCanvas> Draw);

/// <summary>
/// intro.pas:Introduction, the title sequence shared by the games: each screen is held for its time, then the credits are held until a
/// key. A key (or mouse button) during a screen skips to the credits. The game supplies the screens, the credits and the music.
/// </summary>
// DECIDED (user, 2026-12-27): DKK's keys for both games (intro.pas:41-60, 63-93 DKK). CoK intro.pas:110-134 ends the whole introduction on
// a key during a picture, and holds its credits for 10 seconds.
public sealed class TitleSequence(IReadOnlyList<TitleScreen> screens, Action<IndexedCanvas> drawCredits)
{
    // intro.pas:46 (DKK): DelayOrKey(10000), in effect a wait for a key.
    private const double CreditsSeconds = 10_000;

    private const byte Black = 0;

    private int screen;
    private double heldMilliseconds;

    public TitleStep Step { get; private set; } = TitleStep.Screens;

    /// <summary>The canvas is cleared and the first screen shown; the caller starts the music.</summary>
    public void Start(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.Clear(Black);
        screen = 0;
        heldMilliseconds = 0;
        if (screens.Count == 0)
        {
            ShowCredits(canvas);
            return;
        }

        Step = TitleStep.Screens;
        screens[0].Draw(canvas);
    }

    /// <summary>One frame: time passes, and a key skips to the credits, or ends them. True once the introduction is over.</summary>
    public bool Advance(IndexedCanvas canvas, double elapsedMilliseconds, bool keyPressed)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        heldMilliseconds += elapsedMilliseconds;
        switch (Step)
        {
            case TitleStep.Screens:
                if (keyPressed)
                {
                    ShowCredits(canvas);
                }
                else if (heldMilliseconds >= screens[screen].Seconds * 1000)
                {
                    screen++;
                    heldMilliseconds = 0;
                    if (screen >= screens.Count)
                    {
                        ShowCredits(canvas);
                    }
                    else
                    {
                        screens[screen].Draw(canvas);
                    }
                }
                break;
            case TitleStep.Credits:
                if (keyPressed || heldMilliseconds >= CreditsSeconds * 1000)
                {
                    canvas.Clear(Black);
                    Step = TitleStep.Done;
                }
                break;
        }

        return Step == TitleStep.Done;
    }

    private void ShowCredits(IndexedCanvas canvas)
    {
        canvas.Clear(Black);
        drawCredits(canvas);
        Step = TitleStep.Credits;
        heldMilliseconds = 0;
    }
}
