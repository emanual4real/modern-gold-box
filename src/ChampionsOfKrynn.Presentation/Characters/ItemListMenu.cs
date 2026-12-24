using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Characters;

/// <summary>
/// viewchar.pas:UseItemMenu's MenuVertical (CoK 454-570; DKK 417-563) on the shared <see cref="VerticalMenuView"/>: the items in the window
/// (columns 1 to 38, rows 5 to 22) and the action words on the bottom line. The words open on the one used last (DKK's <c>savedChoice</c>).
/// </summary>
// DECIDED (user, 2026-12-24): the keys and clicks are the shared menu's (menucore.md MC-1 to MC-8) and the cursor remembers the last word
// (compare/viewchar.md VC-3, DKK). Unimplemented: CoK's "View Ready" word (debug) and the V key, ViewItemDetail (CoK viewchar.pas:414-452,
// 460-470): neither is in the port; the user keeps them as CoK's own (VC-7).
public sealed class ItemListMenu
{
    public const int Left = 1;
    public const int Top = 5;
    public const int Right = 38;
    public const int Bottom = 22;

    private readonly VerticalMenuView view;
    private readonly HorizontalMenuView bottom;
    private readonly MenuClickContext context = new() { Interface = InterfaceState.MainMenu };
    private int lastWord;

    public ItemListMenu(CanvasText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        bottom = new HorizontalMenuView(text, new HorizontalMenu()) { LabelColor = 13, ItemColor = 10, HighlightColor = 15 };
        view = new VerticalMenuView(text, bottom, context);
    }

    public bool IsOpen => view.IsOpen;

    /// <summary>The cursor row.</summary>
    public int Index => view.Index;

    /// <summary>The first row of the page.</summary>
    public int PageTop => view.Top;

    /// <summary>The window and the bottom line. <paramref name="words"/> are the actions without Exit (Exit is the menu's own).</summary>
    public void Open(IndexedCanvas canvas, IReadOnlyList<string> rows, IReadOnlyList<string> words, int top, int index)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(words);
        var highest = Math.Max(0, words.Count - 1);
        bottom.Menu.EnableChoices((byte)highest);
        bottom.Menu.SelectedChoice = Math.Clamp(lastWord, 0, highest) + 1;
        view.Open(
            canvas,
            string.Empty,
            string.Join(' ', words),
            rows.Select(row => new VerticalMenuRow(row)).ToArray(),
            Left,
            Top,
            Right,
            Bottom,
            true,
            highest,
            Math.Max(0, top),
            Math.Clamp(index, 0, Math.Max(0, rows.Count - 1)),
            true);
    }

    /// <summary>One key. The result has the word's ordinal (the key) and the item row, or no row for Escape or Exit.</summary>
    public VerticalMenuResult? PressKey(IndexedCanvas canvas, char key, bool extended) => Remember(view.PressKey(canvas, key, extended));

    public VerticalMenuResult? PressClick(IndexedCanvas canvas, int column, int row) => Remember(view.PressClick(canvas, column, row, context));

    private VerticalMenuResult? Remember(VerticalMenuResult? result)
    {
        if (result is { Row: not null })
        {
            lastWord = Math.Max(0, bottom.Menu.SelectedChoice - 1);
        }
        return result;
    }
}
