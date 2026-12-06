namespace ChampionsOfKrynn.Presentation.MainMenu;

public sealed class PlayDemoPromptSession
{
    private double remainingSeconds;

    public PlayDemoPromptSession(double timeoutSeconds)
    {
        Reset(timeoutSeconds);
    }

    public int Selection { get; private set; }

    public void Reset(double timeoutSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(
            timeoutSeconds);
        Selection = 0;
        remainingSeconds = timeoutSeconds;
    }

    public void Select(int selection)
    {
        if (selection is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(selection));
        }
        Selection = selection;
    }

    public void Move()
    {
        Selection = 1 - Selection;
    }

    public bool Advance(double elapsedSeconds)
    {
        if (elapsedSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(elapsedSeconds));
        }
        if (remainingSeconds == 0)
        {
            return true;
        }

        remainingSeconds = Math.Max(
            0,
            remainingSeconds - elapsedSeconds);
        if (remainingSeconds > 0)
        {
            return false;
        }

        Selection = 1;
        return true;
    }
}
