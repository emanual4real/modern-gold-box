namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// cbtmap.pas:516-574 CreatureDowned (lines 544-554 and 564): the skull flash over a
/// downed creature. Frames 0 to 8 each blit iconAnims[24, frame mod 2] and
/// Delay(10); then PauseOnly (gameDelay * 100 ms) holds the last frame
/// before the icon is cleared.
/// </summary>
public static class CombatDownedAnimation
{
    public const int FrameCount = 9;

    public const double FrameSeconds = 0.01;

    /// <summary>
    /// The flash plus the PauseOnly hold that follows it.
    /// </summary>
    public static double Seconds(byte gameDelay) =>
        FrameCount * FrameSeconds +
        CombatActionMessageBuilder.PauseSeconds(gameDelay);

    /// <summary>
    /// The skull frame (0 or 1) shown <paramref name="elapsed"/> seconds in:
    /// frame f shows until the next blit, and the last (frame 8, picture 0)
    /// stays through the pause.
    /// </summary>
    public static byte Frame(double elapsed)
    {
        var frame = elapsed <= 0
            ? 0
            : Math.Min(FrameCount - 1, (int)(elapsed / FrameSeconds));
        return (byte)(frame % 2);
    }
}
