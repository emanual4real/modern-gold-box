using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>
/// The full-screen spell list of a fight's Cast and of a scroll used in one (CoK and DKK viewchar.pas:SpellMenu and
/// magic.pas:SpellSelection, PoR OVL13.PAS:1318): the caster's name and the title over the spells, with 'Cast Exit' below.
/// </summary>
public sealed class CombatSpellList(CanvasText text, Action<IndexedCanvas> drawFrame)
{
    private const byte LightGreen = 10;

    private VerticalMenuView? menu;
    private int? picked;

    public bool IsOpen => menu is { IsOpen: true };

    /// <summary>
    /// The list for one pick. <paramref name="chosen"/> is told the row taken, headings counted, or null when the list is
    /// left or holds no spell.
    /// </summary>
    public IEnumerable<bool> Pick(
        IndexedCanvas canvas, string name, byte nameColor, string title, IReadOnlyList<VerticalMenuRow> rows, Action<int?> chosen)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(chosen);
        picked = null;
        if (rows.Any(row => !row.Heading))
        {
            Open(canvas, name, nameColor, title, rows);
            while (IsOpen)
            {
                yield return true;
            }
        }

        chosen(picked);
    }

    public void PressKey(IndexedCanvas canvas, char key, bool extended) => Answer(menu?.PressKey(canvas, key, extended));

    public void PressClick(IndexedCanvas canvas, int column, int row) =>
        Answer(menu?.PressClick(canvas, column, row, new MenuClickContext()));

    private void Open(IndexedCanvas canvas, string name, byte nameColor, string title, IReadOnlyList<VerticalMenuRow> rows)
    {
        drawFrame(canvas);
        text.DisplayString(canvas, 1, 1, nameColor, 0, name + "'s");
        text.DisplayString(canvas, name.Length + 4, 1, LightGreen, 0, title);

        var bottom = new HorizontalMenu();
        bottom.EnableChoices(0);
        bottom.SelectedChoice = 1;
        menu = new VerticalMenuView(text, new HorizontalMenuView(text, bottom), new MenuClickContext());
        menu.Open(canvas, "Choose Spell: ", "Cast", rows, 1, 5, 38, 22, true, 0, 0, 0, true);
    }

    private void Answer(VerticalMenuResult? result)
    {
        if (result is null)
        {
            return;
        }

        // Choice 0 is Cast; Exit and Escape give no row.
        picked = result is { Row: { } row, Key: 0 } ? row : null;
        menu = null;
    }
}
