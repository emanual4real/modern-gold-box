using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Characters;

/// <summary>
/// viewchar.pas:DropMoneyMenu and TradeTreasureMenu's coin list (CoK 915-1066; DKK 907-1080): "Select type of coin" with the word Select
/// and Exit, the coins in the sheet's money box (columns 20 to 38, rows 9 to 15), on the shared <see cref="VerticalMenuView"/>.
/// </summary>
// DECIDED (user, 2026-12-24): the keys and clicks are the shared menu's (menucore.md MC-1 to MC-8).
public sealed class CoinListMenu
{
    public const string Query = "Select type of coin ";
    public const string Words = "Select";
    public const int Left = 20;
    public const int Top = 9;
    public const int Right = 38;
    public const int Bottom = 15;

    private readonly VerticalMenuView view;
    private readonly HorizontalMenuView bottom;
    private readonly MenuClickContext context = new() { Interface = InterfaceState.MainMenu };

    public CoinListMenu(CanvasText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        bottom = new HorizontalMenuView(text, new HorizontalMenu()) { LabelColor = 13, ItemColor = 10, HighlightColor = 15 };
        view = new VerticalMenuView(text, bottom, context);
    }

    public bool IsOpen => view.IsOpen;

    public void Open(IndexedCanvas canvas, IReadOnlyList<string> rows, int index)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(rows);
        bottom.Menu.EnableChoices(0);
        bottom.Menu.SelectedChoice = 1;
        view.Open(
            canvas,
            Query,
            Words,
            rows.Select(row => new VerticalMenuRow(row)).ToArray(),
            Left,
            Top,
            Right,
            Bottom,
            true,
            0,
            0,
            Math.Clamp(index, 0, Math.Max(0, rows.Count - 1)),
            true);
    }

    /// <summary>One key. The result has the coin row, or no row for Escape or Exit.</summary>
    public VerticalMenuResult? PressKey(IndexedCanvas canvas, char key, bool extended) => view.PressKey(canvas, key, extended);

    public VerticalMenuResult? PressClick(IndexedCanvas canvas, int column, int row) => view.PressClick(canvas, column, row, context);
}
