using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Characters;

/// <summary>
/// View Character's Spells (viewchar.pas:SpellMenu, 1122-1150, over magic.pas:SpellSelection's MenuVertical 1,5,38,22): the memorized
/// spells under their level headings, with Next, Prev and Exit on the shared <see cref="VerticalMenuView"/>, below the character's name.
/// </summary>
// DECIDED (user, 2026-12-24): the keys and clicks are the shared menu's (menucore.md MC-1 to MC-8).
public sealed class SpellListMenu(CanvasText text)
{
    public const int Left = 1;
    public const int Top = 5;
    public const int Right = 38;
    public const int Bottom = 22;

    private const byte TitleColor = 10;

    private readonly MenuClickContext context = new() { Interface = InterfaceState.MainMenu };
    private VerticalMenuView? view;

    public bool IsOpen => view?.IsOpen == true;

    public void Open(
        IndexedCanvas canvas,
        string name,
        byte nameColor,
        string title,
        IReadOnlyList<VerticalMenuRow> rows)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(rows);
        CanvasText.ClearRect(canvas, 1, 1, 38, 22);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        var possessive = name + "'s";
        text.DisplayString(canvas, 1, 1, nameColor, 0, possessive);
        text.DisplayString(canvas, possessive.Length + 2, 1, TitleColor, 0, title);
        var bottom = new HorizontalMenuView(text, new HorizontalMenu()) { LabelColor = 13, ItemColor = 10, HighlightColor = 15 };
        bottom.Menu.EnableChoices(0);
        bottom.Menu.SelectedChoice = 1;
        view = new VerticalMenuView(text, bottom, context);
        view.Open(canvas, string.Empty, string.Empty, rows, Left, Top, Right, Bottom, true, -1, 0, 0, true);
    }

    /// <summary>One key; true when the list is left.</summary>
    public bool PressKey(IndexedCanvas canvas, char key, bool extended) => view?.PressKey(canvas, key, extended) is not null;

    /// <summary>A click; true when the list is left.</summary>
    public bool PressClick(IndexedCanvas canvas, int column, int row) => view?.PressClick(canvas, column, row, context) is not null;
}
