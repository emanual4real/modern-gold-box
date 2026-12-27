using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>
/// The camp's Display screen (camp.pas:CampDisplayMenu, CoK 607-704, DKK 572-667): the effect list in the window frame, which the host draws.
/// Any end of the list (Exit or Escape) leaves it.
/// </summary>
public static class EffectListScreen
{
    /// <summary>Opens the list; the result is not null when it ended at once.</summary>
    public static VerticalMenuResult? Open(
        VerticalMenuView list, HorizontalMenu menu, IndexedCanvas canvas, IReadOnlyList<(string Text, bool Heading)> rows)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(menu);
        ArgumentNullException.ThrowIfNull(rows);
        menu.EnableChoices(0);
        menu.SelectedChoice = 1;
        // The source passes -1 as the highest choice and 1 for redraw; the list has an Exit.
        return list.Open(
            canvas, "", "", [.. rows.Select(row => new VerticalMenuRow(row.Text, row.Heading))], 1, 4, 38, 22, true, -1, 0, 0, true);
    }
}
