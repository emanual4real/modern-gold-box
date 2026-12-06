namespace ChampionsOfKrynn.Presentation.MainMenu;

public sealed class VerticalMenuSession
{
    private readonly IReadOnlyList<string> options;
    private readonly int pageSize;

    public VerticalMenuSession(
        IReadOnlyList<string> options,
        int pageSize)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Count == 0)
        {
            throw new ArgumentException(
                "A vertical menu requires at least one option.",
                nameof(options));
        }
        ArgumentOutOfRangeException.ThrowIfLessThan(
            pageSize,
            1);
        this.options = options;
        this.pageSize = pageSize;
    }

    public int Selection { get; private set; }

    public int FirstVisible { get; private set; }

    public IReadOnlyList<string> VisibleOptions =>
        options
            .Skip(FirstVisible)
            .Take(pageSize)
            .ToArray();

    public void Move(int amount)
    {
        Selection =
            (Selection + amount % options.Count +
             options.Count) %
            options.Count;
        KeepSelectionVisible();
    }

    public void Page(int direction)
    {
        var target =
            FirstVisible + direction * pageSize;
        if (target < 0)
        {
            target = 0;
        }
        else if (target > options.Count - 1)
        {
            target = Math.Max(
                0,
                options.Count - pageSize);
        }
        FirstVisible = target;
        Selection = Math.Clamp(
            Selection,
            FirstVisible,
            Math.Min(
                options.Count - 1,
                FirstVisible + pageSize - 1));
    }

    public bool TryHotkey(char key)
    {
        var normalized = char.ToUpperInvariant(key);
        if (normalized == 'P' &&
            FirstVisible > 0)
        {
            Page(-1);
            return true;
        }
        if (normalized == 'N' &&
            FirstVisible + pageSize < options.Count)
        {
            Page(1);
            return true;
        }
        return false;
    }

    private void KeepSelectionVisible()
    {
        if (Selection < FirstVisible)
        {
            FirstVisible = Selection;
        }
        else if (Selection >= FirstVisible + pageSize)
        {
            FirstVisible =
                Selection - pageSize + 1;
        }
    }
}
