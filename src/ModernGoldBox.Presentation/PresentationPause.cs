namespace ModernGoldBox.Presentation;

public sealed class PresentationPause
{
    private double remainingSeconds;

    public bool IsWaiting => remainingSeconds > 0;

    public void Start(double durationSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(
            durationSeconds);
        remainingSeconds = durationSeconds;
    }

    public bool Advance(double elapsedSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(
            elapsedSeconds);
        if (remainingSeconds == 0)
        {
            return true;
        }
        remainingSeconds = Math.Max(
            0,
            remainingSeconds - elapsedSeconds);
        return remainingSeconds == 0;
    }

    public void Cancel() =>
        remainingSeconds = 0;
}
