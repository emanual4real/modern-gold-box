using ModernGoldBox.Formats;

namespace ModernGoldBox.Presentation;

/// <summary>
/// GDVars.portraitAnimation: the picture of the picture box and its current frame (DKK portrait.pas:LoadAnimation 97, which starts at
/// frame 1). A menu that animates plays it while it waits (menucore.pas:526-545), and a script steps it with CALL $E804
/// (eclvm.pas:1376-1384).
/// </summary>
public sealed class PictureAnimation
{
    // menucore.pas:534-535: a frame lasts duration x 10 ticks of a hundredth of a second.
    private const double MillisecondsPerUnit = 100;

    // menucore.pas:542-543: the menu stops on a frame of this duration.
    private const long LastFrameDuration = 99;

    private DaxPicture? picture;
    private int frame;
    private double waited;
    private bool playing;
    private bool stopped;

    /// <summary>portrait.pas:FreeAnimation: the next showing starts from the first frame.</summary>
    public void Free()
    {
        picture = null;
        frame = 0;
        playing = false;
    }

    /// <summary>
    /// One update of the host. <paramref name="shown"/> is the picture of a waiting menu that animates it, at pixel
    /// (<paramref name="x"/>, <paramref name="y"/>), or null when no such menu waits. A menu that starts to wait draws the current
    /// frame (menucore.pas:526-531); then each frame follows when the one before it has lasted its duration.
    /// </summary>
    // PORT DEFECT: menucore.pas:MenuHorizontal starts its wait again on every call (520), so a picture stopped on a frame of duration 99
    // goes on in the next menu; here it stays stopped while one menu follows another without a redraw between.
    public void Advance(IndexedCanvas canvas, DaxPicture? shown, int x, int y, double elapsedMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (shown is null)
        {
            playing = false;
            return;
        }
        Hold(shown);
        if (!playing)
        {
            playing = true;
            // menucore.pas:529-530: a single frame does not play.
            stopped = shown.Frames.Count < 2;
            waited = 0;
            Draw(canvas, x, y);
            return;
        }
        if (stopped)
        {
            return;
        }
        waited += elapsedMilliseconds;
        if (waited < shown.FrameDurations[frame] * MillisecondsPerUnit)
        {
            return;
        }
        waited = 0;
        frame = (frame + 1) % shown.Frames.Count;
        stopped = shown.FrameDurations[frame] == LastFrameDuration;
        Draw(canvas, x, y);
    }

    /// <summary>eclvm.pas:1376-1384, CALL $E804: draws the current frame, then moves to the next one.</summary>
    public void Step(IndexedCanvas canvas, DaxPicture shown, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(shown);
        Hold(shown);
        Draw(canvas, x, y);
        frame = (frame + 1) % shown.Frames.Count;
    }

    private void Hold(DaxPicture shown)
    {
        if (ReferenceEquals(shown, picture))
        {
            return;
        }
        picture = shown;
        frame = 0;
        playing = false;
    }

    private void Draw(IndexedCanvas canvas, int x, int y) => canvas.Draw(picture!.Frames[frame], picture.PixelWidth, picture.Height, x, y);
}
