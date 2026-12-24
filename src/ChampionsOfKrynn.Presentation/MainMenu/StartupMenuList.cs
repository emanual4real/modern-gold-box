using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>Where one of the party menu's lists sits and what its bottom line says (the arguments of menucore.pas:MenuVertical).</summary>
/// <param name="Query">The label before the words.</param>
/// <param name="Words">The caller's words on the bottom line; each is one choice, and its ordinal is its place.</param>
/// <param name="Left">The window's columns and rows.</param>
/// <param name="AddExit">True to add the word Exit after the caller's words (and Next and Prev when the list needs pages).</param>
public sealed record StartupListLayout(string Query, string Words, int Left, int Top, int Right, int Bottom, bool AddExit);

/// <summary>
/// The lists of the party menu (chargen.pas) on the shared <see cref="VerticalMenuView"/>: the page, the cursor row, Next and Prev, the
/// mouse and the bottom line come from the shared menu. The caller keeps the page and cursor row between calls, as the source's
/// <c>idx</c> and GDVars.menuVerticalTop are kept.
/// </summary>
// DECIDED (user, 2026-12-24): the lists take the shared menus' rules (docs/krynn/dkk/compare/menucore.md MC-1 to MC-8): a click on a row
// highlights it and a click on the highlighted row chooses it, the mouse rules of every shared menu, no Space, and Prev whenever the
// page is past the first (MC-7).
public sealed class StartupMenuList
{
    /// <summary>chargen.pas:180-181: the list of functions.</summary>
    public static readonly StartupListLayout MainMenu = new("Choose a FUNCTION ", "Select ", 9, 12, 38, 22, false);

    /// <summary>chargen.pas:1188-1189: the saved characters, which Add puts in the party.</summary>
    // SOURCE DEFECT (C# requirement): chargen.pas:1168 declares addExit and never assigns it before the call at 1188, so whether the list
    // offers Exit depends on what the stack held; the loop ends on 'E' (1236), which only the Exit word gives, so Exit is offered.
    public static readonly StartupListLayout AddCharacter = new("Add a character: ", "Add ", 1, 2, 38, 22, true);

    private readonly VerticalMenuView view;
    private readonly HorizontalMenuView bottom;
    private readonly MenuClickContext context = new() { Interface = InterfaceState.MainMenu };

    public StartupMenuList(CanvasText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        bottom = new HorizontalMenuView(text, new HorizontalMenu()) { LabelColor = 13, ItemColor = 10, HighlightColor = 15 };
        view = new VerticalMenuView(text, bottom, context);
    }

    public bool IsOpen => view.IsOpen;

    /// <summary>The cursor row.</summary>
    public int Index => view.Index;

    /// <summary>The first row of the page (GDVars.menuVerticalTop).</summary>
    public int Top => view.Top;

    /// <summary>The window and the bottom line, with the cursor on <paramref name="index"/> and the page starting at <paramref name="top"/>.</summary>
    public void Open(IndexedCanvas canvas, StartupListLayout layout, IReadOnlyList<string> labels, int top, int index)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(labels);
        // One choice for each of the caller's words: "Select" and "Add" are one word.
        bottom.Menu.EnableChoices(0);
        view.Open(
            canvas,
            layout.Query,
            layout.Words,
            labels.Select(label => new VerticalMenuRow(label)).ToArray(),
            layout.Left,
            layout.Top,
            layout.Right,
            layout.Bottom,
            layout.AddExit,
            0,
            Math.Max(0, top),
            Math.Clamp(index, 0, Math.Max(0, labels.Count - 1)),
            true);
    }

    /// <summary>One key. The result has the chosen row, or none for Escape or Exit.</summary>
    public VerticalMenuResult? PressKey(IndexedCanvas canvas, char key, bool extended) => view.PressKey(canvas, key, extended);

    /// <summary>A click at a character cell.</summary>
    public VerticalMenuResult? PressClick(IndexedCanvas canvas, int column, int row) =>
        view.PressClick(canvas, column, row, context);
}
