namespace ChampionsOfKrynn.Presentation.MainMenu;

public sealed class HorizontalMenuSession
{
    private readonly HorizontalMenuOption[] options;

    public HorizontalMenuSession(string menu)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(menu);
        var parsed = new List<HorizontalMenuOption>();
        var start = -1;
        for (var index = 0; index < menu.Length; index++)
        {
            if (menu[index] is >= '0' and <= '9' or
                >= 'A' and <= 'Z')
            {
                if (start >= 0)
                {
                    parsed.Add(
                        new(
                            start,
                            index - start - 1,
                            menu[start],
                            menu[start..(index - 1)]));
                }
                start = index;
            }
        }
        if (start >= 0)
        {
            parsed.Add(
                new(
                    start,
                    menu.Length - start,
                    menu[start],
                    menu[start..]));
        }
        if (parsed.Count == 0)
        {
            throw new ArgumentException(
                "A horizontal menu requires at least one capital-letter or digit hotkey.",
                nameof(menu));
        }

        options = parsed.ToArray();
    }

    public int Selection { get; private set; }

    public char SelectedHotkey =>
        options[Selection].Hotkey;

    public IReadOnlyList<HorizontalMenuOption> Options => options;

    public void Move(int amount)
    {
        Selection =
            (Selection + amount % options.Length +
             options.Length) %
            options.Length;
    }

    public void Select(int index)
    {
        if ((uint)index >= options.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index));
        }
        Selection = index;
    }

    public bool TrySelect(char hotkey)
    {
        var normalized = char.ToUpperInvariant(hotkey);
        for (var index = 0; index < options.Length; index++)
        {
            if (options[index].Hotkey != normalized)
            {
                continue;
            }
            Selection = index;
            return true;
        }
        return false;
    }
}
