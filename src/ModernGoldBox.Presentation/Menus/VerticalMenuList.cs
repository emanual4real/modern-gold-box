namespace ModernGoldBox.Presentation.Menus;

/// <summary>One row of a vertical menu (Types.TMenuRow): its text and whether it is a heading that the cursor skips.</summary>
public sealed record VerticalMenuRow(string Name, bool Heading = false);

/// <summary>
/// The list rules of menucore.pas:MenuVertical (DKK, 659-993): the page at the top, the cursor row, the moves by line and by page that
/// skip headings, and the click rows. Drawing and the bottom line's menu belong to the screen.
/// </summary>
// SOURCE DEFECT (C# requirement): menucore.pas:SkipLabels reads MenuRowAt(menuIndex)^.heading, and MenuRowAt returns nil past the end of
// the list (menucore.pas:85-100), which dereferences nil; a row that does not exist is no heading here, so the skip stops.
public sealed class VerticalMenuList(IReadOnlyList<VerticalMenuRow> rows, int visibleRows)
{
    /// <summary>GDVars.menuVerticalTop: the index of the first row on the page.</summary>
    public int Top { get; set; }

    /// <summary>menuIndex: the cursor row.</summary>
    public int Index { get; set; }

    /// <summary>The rows the page shows (lrRow - ulRow + 1).</summary>
    public int PageRows { get; } = visibleRows;

    public int Count => rows.Count;

    public VerticalMenuRow? RowAt(int index) => (uint)index < (uint)rows.Count ? rows[index] : null;

    /// <summary>The headings at the start of the list (headerCount, 783-788).</summary>
    public int HeaderCount => rows.TakeWhile(row => row.Heading).Count();

    /// <summary>True when more rows lie below the page (860-863: count - rows > top).</summary>
    public bool HasNext => Count - PageRows > Top;

    /// <summary>True when any row lies above the page.</summary>
    // DECIDED (user, 2026-12-23): menucore.pas:865-868 offer Prev only when top > headerCount, so a page that starts one row below a
    // single heading (a list one row longer than the page, after Next clamps top to count - rows) has no Prev and its heading, such as
    // the "1st Level" header of the Memorize list, can never be shown again. The port offers Prev whenever top > 0 (a SOURCE DEFECT,
    // fixed on the user's instruction); Prev then pages up to the start of the list.
    public bool HasPrevious => Top > 0;

    /// <summary>
    /// The start of MenuVertical (798-833): the page is kept when the cursor is on it, else it moves to the cursor, then the cursor
    /// goes up one and down again so a heading under it is skipped.
    /// </summary>
    /// <returns>True when the page has to be drawn (redraw).</returns>
    // SOURCE DEFECT: menucore.pas (CoK 668-669, DKK 800-820): with the cursor on row 0 and a level heading there, the step back lands
    // on the heading and wraps upward to the page's last line, so the highlight starts on the last visible row, not the first; kept.
    public bool Begin(bool redraw)
    {
        if (rows.Count <= PageRows)
        {
            Top = 0;
        }
        if (Top > Index)
        {
            Top = Index;
            redraw = true;
        }
        if (Top > rows.Count)
        {
            Top = 0;
            redraw = true;
        }
        Index++;
        MoveLine(false);
        return redraw;
    }

    /// <summary>menucore.pas:MoveLine (RowAt 904-922): a row up or down, wrapping within the page, then past headings.</summary>
    public void MoveLine(bool down)
    {
        if (down)
        {
            Index++;
            if (Top + PageRows - 1 < Index)
            {
                Index = Top;
            }
            if (Count - 1 < Index)
            {
                Index = Top;
            }
        }
        else
        {
            Index--;
            if (Index < Top)
            {
                Index = Top + PageRows - 1;
            }
            if (Count - 1 < Index)
            {
                Index = Count - 1;
            }
        }
        SkipLabels(down);
    }

    /// <summary>menucore.pas:SkipLabels (861-885).</summary>
    public void SkipLabels(bool down)
    {
        var skipped = 0;
        while (skipped < PageRows && RowAt(Index) is { Heading: true })
        {
            skipped++;
            if (down)
            {
                Index++;
                if (Top + PageRows - 1 < Index)
                {
                    Index = Top;
                }
                if (Count - 1 < Index)
                {
                    Index = Top;
                }
            }
            else
            {
                Index--;
                if (Index < Top)
                {
                    Index = Top + PageRows - 1;
                }
                if (Count - 1 < Index)
                {
                    Index = Count - 1;
                }
            }
        }
    }

    /// <summary>menucore.pas:MovePage (887-902): a page up or down; the cursor keeps its place on the page.</summary>
    public void MovePage(bool down)
    {
        var relative = Index - Top;
        if (down)
        {
            Top += PageRows;
            if (Count - PageRows < Top)
            {
                Top = Count - PageRows;
            }
        }
        else
        {
            Top -= PageRows;
            if (Top < 0)
            {
                Top = 0;
            }
        }
        Index = Top + relative;
        SkipLabels(down);
    }

    /// <summary>menucore.pas:LastLabelBefore (688-708): the last heading before row n, or the first row when it is a heading.</summary>
    public VerticalMenuRow? LastLabelBefore(int n)
    {
        VerticalMenuRow? found = null;
        for (var index = 0; index < rows.Count && index < n; index++)
        {
            if (rows[index].Heading)
            {
                found = rows[index];
            }
        }
        return found is null && rows.Count > 0 && rows[0].Heading ? rows[0] : found;
    }

    /// <summary>menucore.pas:FirstNonBlank (741-751): the position from 1 of the first non-blank character; the last one if all are blanks.</summary>
    public static int FirstNonBlank(string value)
    {
        var index = 1;
        while (index < value.Length && value[index - 1] == ' ')
        {
            index++;
        }
        return index;
    }

    /// <summary>menucore.pas:LastNonBlank (753-761): the position from 1 of the last non-blank character, at least 1.</summary>
    public static int LastNonBlank(string value)
    {
        var index = value.Length;
        while (index > 1 && value[index - 1] == ' ')
        {
            index--;
        }
        return index;
    }
}
