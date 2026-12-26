namespace ModernGoldBox.Presentation.Menus;

/// <summary>Which shared widget a <see cref="ScreenMenu"/> is drawn with.</summary>
public enum ScreenMenuKind
{
    /// <summary>A command row on the bottom line (menucore.pas:MenuHorizontal).</summary>
    Row,

    /// <summary>A list in a window with its words on the bottom line (menucore.pas:MenuVertical).</summary>
    List,

    /// <summary>A Yes/No question (menucore.pas:YesNoMenu).</summary>
    YesNo,

    /// <summary>
    /// A line that only waits to be acknowledged, such as "press &lt;enter&gt;/&lt;return&gt; to continue". It has no capital letter,
    /// so it is one word to CoK's menu (menucore.pas:ParseMenu) and shows highlighted as a whole; DKK's word rules would drop it.
    /// </summary>
    Prompt,
}

/// <summary>The menu a screen wants up.</summary>
/// <param name="State">What the screen is doing; the menu is drawn again when it changes.</param>
/// <param name="Selection">The highlighted word of a row or question, or the cursor row of a list.</param>
public sealed record ScreenMenu(ScreenMenuKind Kind, object State, string Query, string Words, int Selection)
{
    public IReadOnlyList<string> Rows { get; init; } = [];

    /// <summary>A list's window in character cells.</summary>
    public (int Left, int Top, int Right, int Bottom) Window { get; init; }

    /// <summary>A list adds Exit to its words.</summary>
    public bool WithExit { get; init; }

    /// <summary>A row reads the digits 1 to 9 as keypad scan codes (menucore.pas:MenuHorizontal's reinterpret).</summary>
    public bool Reinterpret { get; init; } = true;

    public byte LabelColor { get; init; } = 13;

    public byte ItemColor { get; init; } = 10;

    /// <summary>The roster a click can pick a member from, when the menu allows it.</summary>
    public (int Left, int Right, int Top, int Bottom) PartyPanel { get; init; }
}

/// <summary>What a screen's menu answered.</summary>
/// <param name="Word">The ordinal of the word chosen, or -1 for none.</param>
/// <param name="Row">The list row, or -1 for none.</param>
/// <param name="ExtendedKey">The code of an extended key (72 Up, 80 Down, 27 Escape), or 0.</param>
/// <param name="Highlight">The word highlighted when a row was answered, so the screen can keep it.</param>
/// <param name="PartyIndex">The roster member clicked, or -1.</param>
public readonly record struct ScreenMenuAnswer(int Word, int Row = -1, byte ExtendedKey = 0, int Highlight = -1, int PartyIndex = -1)
{
    public const byte Escape = 27;
}

/// <summary>
/// The shared menu widgets for a screen that keeps its own state and rules: the screen says which menu is up, this draws it and turns
/// keys and clicks into answers. A list that is answered and opened again keeps its page.
/// </summary>
public sealed class ScreenMenus(CanvasText text, InterfaceState interfaceState)
{
    private readonly MenuClickContext context = new() { Interface = interfaceState };
    private readonly MenuClickContext listContext = new() { Interface = interfaceState };
    private HorizontalMenuView? row;
    private VerticalMenuView? list;
    private HorizontalMenuView? listBottom;
    private ScreenMenu? shown;
    private string signature = string.Empty;
    private int listTop;
    private object? listState;
    // The message on the bottom line takes the input; the list above it stays.
    private bool waiting;

    /// <summary>True while a list is on screen, also while a message waits under it.</summary>
    public bool ListShown => shown?.Kind == ScreenMenuKind.List;

    /// <summary>The list's window in character cells, when one is on screen.</summary>
    public (int Left, int Top, int Right, int Bottom)? ListWindow => ListShown ? shown!.Window : null;

    /// <summary>True while the menu takes input and has drawn the bottom line.</summary>
    public bool Active => !waiting && shown is not null && signature.Length > 0;

    /// <summary>Forgets the menu, so that the next <see cref="Sync"/> draws it again.</summary>
    public void Reset()
    {
        shown = null;
        signature = string.Empty;
        waiting = false;
    }

    /// <summary>A message takes the bottom line: no input until the next <see cref="Sync"/>, which draws the menu again.</summary>
    public void Wait()
    {
        signature = string.Empty;
        waiting = true;
    }

    /// <summary>Opens <paramref name="menu"/>, or leaves it as it is when it is already up.</summary>
    public void Sync(IndexedCanvas canvas, ScreenMenu menu, int partyCount = 0, int currentIndex = -1)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(menu);
        context.PartyCount = partyCount;
        context.CurrentIndex = currentIndex;
        context.PartyPanel = menu.PartyPanel;
        var next = string.Join('\u0001', menu.Kind, menu.State, menu.Query, menu.Words, string.Join('|', menu.Rows));
        waiting = false;
        if (next == signature)
        {
            return;
        }
        signature = next;
        shown = menu;
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        if (menu.Kind == ScreenMenuKind.Prompt)
        {
            // menucore.pas:DisplayOption (CoK): black on the highlight color.
            text.DisplayString(canvas, 0, 24, 0, 15, menu.Words);
            return;
        }
        var words = menu.Words.Split(' ').Length;
        if (menu.Kind == ScreenMenuKind.List)
        {
            var (left, top, right, bottom) = menu.Window;
            CanvasText.ClearRect(canvas, left, top, right, bottom);
            listBottom = View(menu);
            listBottom.Menu.EnableChoices((byte)(words - 1));
            listBottom.Menu.SelectedChoice = 1;
            list = new VerticalMenuView(text, listBottom, listContext);
            list.Open(
                canvas,
                menu.Query,
                menu.Words,
                menu.Rows.Select(name => new VerticalMenuRow(name)).ToArray(),
                left,
                top,
                right,
                bottom,
                menu.WithExit,
                words - 1,
                Equals(menu.State, listState) ? listTop : 0,
                menu.Selection,
                true);
            return;
        }
        // Back at a command row or a question: the next list starts on its first page.
        listState = null;
        row = View(menu);
        if (menu.Kind == ScreenMenuKind.YesNo)
        {
            row.OpenYesNo(canvas, menu.Query, menu.Selection);
            return;
        }
        row.Menu.SelectedChoice = menu.Selection + 1;
        row.Menu.EnableChoices((byte)(words - 1));
        row.Open(canvas, menu.Query, menu.Words, allowExitKeys: menu.Reinterpret);
    }

    /// <summary>One key; null while the menu goes on.</summary>
    public ScreenMenuAnswer? PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (!Active)
        {
            return null;
        }
        if (shown!.Kind == ScreenMenuKind.Prompt)
        {
            return !extended && key is '\r' or (char)ScreenMenuAnswer.Escape ? Acknowledged() : null;
        }
        if (shown.Kind == ScreenMenuKind.List)
        {
            return list!.PressKey(canvas, key, extended) is { } result ? Answered(result) : null;
        }
        return row!.PressKey(canvas, key, extended) is { } value ? Answered(value, row.Menu.ExtendedKey, -1) : null;
    }

    /// <summary>A click at a character cell; null when it does nothing that ends the menu.</summary>
    public ScreenMenuAnswer? PressClick(IndexedCanvas canvas, int column, int cellRow)
    {
        if (!Active)
        {
            return null;
        }
        if (shown!.Kind == ScreenMenuKind.Prompt)
        {
            return Acknowledged();
        }
        if (shown.Kind == ScreenMenuKind.List)
        {
            return list!.PressClick(canvas, column, cellRow, context) is { } result ? Answered(result) : null;
        }
        if (row!.PressClick(canvas, column, cellRow, context) is not { } click)
        {
            return null;
        }
        if (shown.Kind == ScreenMenuKind.YesNo && click.Extended)
        {
            // A question takes Yes or No only and is asked again.
            signature = string.Empty;
            return null;
        }
        return Answered(click.Value, click.Extended, click.PartyIndex ?? -1);
    }

    private ScreenMenuAnswer Acknowledged()
    {
        signature = string.Empty;
        return new ScreenMenuAnswer(0);
    }

    private ScreenMenuAnswer Answered(byte value, bool extended, int partyIndex)
    {
        // The source's loop draws the menu again after any answer.
        signature = string.Empty;
        var highlight = row!.Menu.SelectedChoice - 1;
        return extended
            ? new ScreenMenuAnswer(-1, ExtendedKey: value, Highlight: highlight, PartyIndex: partyIndex)
            : new ScreenMenuAnswer(value, Highlight: highlight);
    }

    private ScreenMenuAnswer Answered(VerticalMenuResult result)
    {
        signature = string.Empty;
        listTop = list!.Top;
        listState = shown!.State;
        return result.Row is { } picked
            ? new ScreenMenuAnswer(result.Key, picked)
            : new ScreenMenuAnswer(-1, ExtendedKey: ScreenMenuAnswer.Escape);
    }

    private HorizontalMenuView View(ScreenMenu menu) =>
        new(text, new HorizontalMenu()) { LabelColor = menu.LabelColor, ItemColor = menu.ItemColor, HighlightColor = 15 };
}
