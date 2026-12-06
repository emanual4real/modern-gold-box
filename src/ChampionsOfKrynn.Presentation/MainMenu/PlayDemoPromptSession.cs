namespace ChampionsOfKrynn.Presentation.MainMenu;

public sealed class PlayDemoPromptSession
{
    private readonly HorizontalMenuSession menu =
        new("Play Demo");
    private double remainingSeconds;

    public PlayDemoPromptSession(double timeoutSeconds)
    {
        Reset(timeoutSeconds);
    }

    public int Selection => menu.Selection;

    public void Reset(double timeoutSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(
            timeoutSeconds);
        menu.Select(0);
        remainingSeconds = timeoutSeconds;
    }

    public void Select(int selection)
    {
        menu.Select(selection);
    }

    public void Move()
    {
        menu.Move(1);
    }

    public bool TrySelect(char hotkey) =>
        menu.TrySelect(hotkey);

    public bool TrySelectAt(int column)
    {
        for (var index = 0;
             index < menu.Options.Count;
             index++)
        {
            var option = menu.Options[index];
            if (column < option.Start ||
                column >= option.Start + option.Length)
            {
                continue;
            }
            menu.Select(index);
            return true;
        }
        return false;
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

        menu.Select(1);
        return true;
    }
}
