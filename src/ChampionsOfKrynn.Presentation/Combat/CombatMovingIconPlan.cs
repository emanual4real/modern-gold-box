namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// A planned CombatAnimateMovingIcon flight: its blits in order and the
/// view origin it leaves behind.
/// </summary>
public sealed record CombatMovingIconPlan(
    IReadOnlyList<CombatMovingIconFrame> Frames,
    int FinalOriginX,
    int FinalOriginY)
{
    /// <summary>The flight's length: the sum of its Delay calls.</summary>
    public double Seconds =>
        Frames.Sum(frame => frame.DelayMilliseconds) / 1000.0;
}
