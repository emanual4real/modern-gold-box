namespace ChampionsOfKrynn.Presentation.Camp;

/// <summary>
/// The camp picture's frame timing: <c>GDVars.bigAnim.currentFrame</c> and
/// the frame timer of an animating <c>MenuCore.MenuHorizontal</c>
/// (menucore.pas:215, 222-237). Times are in
/// <c>TextRend.GetTicks</c> units, hundredths of a second
/// (textrend.pas:475-484).
/// </summary>
public sealed class CampPictureAnimation
{
    private readonly long[] durations;
    private long frameTick;

    /// <param name="frameDurations">
    /// Each frame's duration from the picture's frame header
    /// (portrait.pas:144-146), in tenths of a second: MenuHorizontal
    /// waits <c>duration * 10</c> hundredths (menucore.pas:230-231).
    /// </param>
    public CampPictureAnimation(IReadOnlyList<long> frameDurations)
    {
        ArgumentNullException.ThrowIfNull(frameDurations);
        if (frameDurations.Count == 0)
        {
            throw new ArgumentException(
                "A picture has at least one frame.",
                nameof(frameDurations));
        }
        durations = frameDurations.ToArray();
    }

    /// <summary>
    /// The frame shown, counting from 0. LoadAnimation starts at the first
    /// frame (portrait.pas:140), and the frame is kept between menus.
    /// </summary>
    public int Frame { get; private set; }

    /// <summary>
    /// The start of an animating MenuHorizontal call: the frame timer
    /// restarts (menucore.pas:215) and the current frame is drawn
    /// (lines 222-223), which the host does every frame.
    /// </summary>
    public void BeginMenu(long ticks) => frameTick = ticks;

    /// <summary>
    /// One pass of the menu's wait loop (menucore.pas:229-237): once the
    /// frame's duration has passed, the next frame is shown, wrapping to
    /// the first, and the timer restarts from now. A frame advances at most
    /// once a pass, and time past its duration is not carried over. A
    /// single-frame picture never advances (lines 224-225).
    /// </summary>
    public void Poll(long ticks)
    {
        if (durations.Length < 2)
        {
            return;
        }
        // PORT DEFECT: menucore.pas:230 subtracts TextRend.GetTicks, the
        // time since midnight, so in the source a menu left open across
        // midnight stops animating until it is called again (SOURCE
        // DEFECT, menucore.pas:215 and 230). The host passes a clock that
        // does not wrap.
        // PORT DEFECT: a frame of duration 0 advances on every pass of the
        // source loop (menucore.pas:227-237), as fast as the machine runs
        // it; here a pass is one host update.
        if (ticks - frameTick < durations[Frame] * 10)
        {
            return;
        }
        Frame = (Frame + 1) % durations.Length;
        frameTick = ticks;
    }
}
