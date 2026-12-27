namespace ModernGoldBox.Desktop;

/// <summary>The selection on the startup screen. Only playable games can be selected.</summary>
public sealed class GameMenu
{
    public GameMenu(IReadOnlyList<GameEntry> games)
    {
        ArgumentNullException.ThrowIfNull(games);
        Games = games;
        SelectedIndex = Enumerable.Range(0, games.Count)
            .FirstOrDefault(index => games[index].Playable, -1);
    }

    public IReadOnlyList<GameEntry> Games { get; }

    /// <summary>The highlighted row, or -1 when no game is playable.</summary>
    public int SelectedIndex { get; private set; }

    public GameEntry? Selected => SelectedIndex < 0 ? null : Games[SelectedIndex];

    /// <summary>Moves to the next playable game in the direction of <paramref name="step"/>, wrapping.</summary>
    public void Move(int step)
    {
        if (SelectedIndex < 0 || step == 0)
        {
            return;
        }
        var direction = Math.Sign(step);
        var index = SelectedIndex;
        do
        {
            index = (index + direction + Games.Count) % Games.Count;
        }
        while (!Games[index].Playable);
        SelectedIndex = index;
    }

    /// <summary>Selects the row if its game is playable.</summary>
    public bool Select(int index)
    {
        if (index < 0 || index >= Games.Count || !Games[index].Playable)
        {
            return false;
        }
        SelectedIndex = index;
        return true;
    }
}
