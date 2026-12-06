namespace ModernGoldBox.Presentation;

public sealed class AnimationPlayback
{
    private readonly IReadOnlyList<long> frameDurations;
    private long elapsedTicks;

    public AnimationPlayback(
        IReadOnlyList<long> frameDurations)
    {
        ArgumentNullException.ThrowIfNull(frameDurations);
        if (frameDurations.Count == 0 ||
            frameDurations.Any(
                duration => duration < 0))
        {
            throw new ArgumentException(
                "Animation durations must contain at least one nonnegative value.",
                nameof(frameDurations));
        }
        this.frameDurations =
            frameDurations.ToArray();
    }

    public int Frame { get; private set; }

    public void Advance(long elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(
            elapsed);
        elapsedTicks += elapsed;
        while (elapsedTicks >=
               frameDurations[Frame])
        {
            if (frameDurations[Frame] == 0)
            {
                break;
            }
            elapsedTicks -=
                frameDurations[Frame];
            Frame = (Frame + 1) %
                frameDurations.Count;
        }
    }

    public void Reset()
    {
        Frame = 0;
        elapsedTicks = 0;
    }
}
