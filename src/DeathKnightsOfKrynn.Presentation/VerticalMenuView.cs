using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>What a vertical menu answered: the key, and the row chosen (null for Escape or an empty list).</summary>
public sealed record VerticalMenuResult(byte Key, int? Row);

/// <summary>
/// The vertical list menu (menucore.pas:MenuVertical, DKK, 659-993): rows in a window with a page at a time, the cursor line
/// highlighted, and the horizontal menu on the bottom line offering the caller's words and Next, Prev and Exit. The loop of the source
/// is a key at a time here: <see cref="PressKey"/> and <see cref="PressClick"/> return the result when the menu is done.
/// </summary>
// PORT DEFECT: menuIndex, the page top and the redraw flag are variables of the caller in the source (menucore.pas:659-661); here the caller
// passes them to Open and reads them back from Index and Top.
public sealed class VerticalMenuView(CanvasText text, HorizontalMenuView bottom, MenuClickContext click)
{
    /// <summary>gdconsts.pas:menuNextText, menuPrevText, menuExitText (1286-1290).</summary>
    public const string NextText = " Next";

    public const string PrevText = " Prev";

    public const string ExitText = " Exit";

    private const byte PageUp = 73;
    private const byte PageDown = 81;
    private const byte Escape = 27;

    private VerticalMenuList? list;
    private string query = "";
    private string words = "";
    private int upperLeftColumn;
    private int upperLeftRow;
    private int lowerRightColumn;
    private int lowerRightRow;
    private bool addExit;
    private int choiceCount;
    private int nextChoice = -1;
    private int previousChoice = -1;
    private int exitChoice = -1;

    public bool IsOpen { get; private set; }

    /// <summary>menuIndex: the cursor row.</summary>
    public int Index => list?.Index ?? 0;

    /// <summary>GDVars.menuVerticalTop.</summary>
    public int Top => list?.Top ?? 0;

    /// <summary>
    /// The start of MenuVertical. <paramref name="top"/> and <paramref name="index"/> are the page and the cursor row the caller kept.
    /// Returns a result at once for an empty list.
    /// </summary>
    public VerticalMenuResult? Open(
        IndexedCanvas canvas,
        string label,
        string menuWords,
        IReadOnlyList<VerticalMenuRow> rows,
        int ulCol,
        int ulRow,
        int lrCol,
        int lrRow,
        bool withExit,
        int highestChoice,
        int top,
        int index,
        bool redraw)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0)
        {
            click.VerticalMenuLeft = 127;
            click.VerticalMenuRight = -128;
            return new VerticalMenuResult(0, null);
        }
        click.VerticalMenuLeft = ulCol;
        click.VerticalMenuRight = lrCol;
        query = label;
        words = menuWords;
        upperLeftColumn = ulCol;
        upperLeftRow = ulRow;
        lowerRightColumn = lrCol;
        lowerRightRow = lrRow;
        addExit = withExit;
        choiceCount = highestChoice;
        list = new VerticalMenuList(rows, lrRow - ulRow + 1) { Top = top, Index = index };
        if (list.Begin(redraw))
        {
            DrawPage(canvas);
        }
        IsOpen = true;
        BeginRound(canvas);
        return null;
    }

    // The top of the source's loop (835-875): the cursor line highlighted, the words with Next, Prev and Exit.
    private void BeginRound(IndexedCanvas canvas)
    {
        var current = list!;
        click.HotRows.AsSpan().Fill(255);
        Highlight(canvas, current.Index);
        var line = words;
        var count = (byte)(choiceCount + 1);
        nextChoice = previousChoice = exitChoice = -1;
        if (current.HasNext)
        {
            line += NextText;
            nextChoice = count;
            bottom.Menu.AppendChoice(count, ref count);
        }
        if (current.HasPrevious)
        {
            line += PrevText;
            previousChoice = count;
            bottom.Menu.AppendChoice(count, ref count);
        }
        if (addExit)
        {
            line += ExitText;
            exitChoice = count;
            bottom.Menu.AppendChoice(count, ref count);
        }
        RecordHotRows();
        bottom.Open(canvas, query, line, allowExitKeys: true);
    }

    // menuHotRows: the screen row of each line on the page (DrawPage, 711-728).
    private void RecordHotRows()
    {
        var current = list!;
        click.HotRows.AsSpan().Fill(255);
        var row = upperLeftRow;
        for (var line = 0; line < 25 && current.Top + line < current.Count && row <= lowerRightRow; line++, row++)
        {
            click.HotRows[line] = (byte)row;
        }
    }

    /// <summary>One key at the menu. Returns the result when the key ends it.</summary>
    public VerticalMenuResult? PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (!IsOpen)
        {
            return null;
        }
        var answer = bottom.PressKey(canvas, key, extended);
        return answer is { } value ? Process(canvas, value, bottom.Menu.ExtendedKey, null) : null;
    }

    /// <summary>A click at a character cell (the mouse button down with the pointer there).</summary>
    public VerticalMenuResult? PressClick(IndexedCanvas canvas, int column, int row, MenuClickContext context)
    {
        if (!IsOpen)
        {
            return null;
        }
        // The list's own area (GDVars.verticalMenuLeft/Right and the hot rows, menucore.pas:376-395) is this view's; the caller's context
        // carries the rest (interface, party panel). The source keeps both in one set of globals.
        context.VerticalMenuLeft = click.VerticalMenuLeft;
        context.VerticalMenuRight = click.VerticalMenuRight;
        click.HotRows.AsSpan().CopyTo(context.HotRows);
        if (bottom.PressClick(canvas, column, row, context) is not { } answer)
        {
            return null;
        }
        return Process(canvas, answer.Value, answer.Extended, bottom.LastClickWasHotspot ? row : null);
    }

    // The code after MenuHorizontal returns (876-993). clickRow is the pointer row of a click on the list, else null.
    private VerticalMenuResult? Process(IndexedCanvas canvas, byte ch, bool extended, int? clickRow)
    {
        var current = list!;
        var key = (int)ch;
        if (!extended && ch > choiceCount)
        {
            extended = true;
            if (ch == nextChoice && current.HasNext)
            {
                key = PageDown;
            }
            else if (ch == previousChoice && current.HasPrevious)
            {
                key = PageUp;
            }
            else if (ch == exitChoice)
            {
                key = Escape;
            }
            else
            {
                extended = false;
            }
        }
        Unhighlight(canvas, current.Index);
        if (extended)
        {
            // SOURCE DEFECT: menucore.pas:933 lists 'P' (80) after C_Keys.DOWN (80), a duplicate that never matches; the first label wins.
            switch (key)
            {
                case 72:
                    current.MoveLine(false);
                    break;
                case 80:
                    current.MoveLine(true);
                    break;
                case PageUp:
                    if (current.HasPrevious)
                    {
                        current.MovePage(false);
                        DrawPage(canvas);
                    }
                    break;
                case PageDown:
                    if (current.HasNext)
                    {
                        current.MovePage(true);
                        DrawPage(canvas);
                    }
                    break;
                case 'N':
                    current.MovePage(true);
                    DrawPage(canvas);
                    break;
                case Escape or 'E' or 0:
                    return Done(null, Escape, current);
            }
        }
        else if (clickRow is { } row)
        {
            // The mouse branch (968-989): a click on a line moves the cursor there, or chooses it when it is already there.
            for (var line = 0; line < 25 && click.HotRows[line] != 255; line++)
            {
                if (click.HotRows[line] == row)
                {
                    var clicked = line + current.Top;
                    if (clicked == current.Index)
                    {
                        return Done(clicked, ch, current);
                    }
                    Unhighlight(canvas, current.Index);
                    current.Index = clicked;
                    Highlight(canvas, current.Index);
                }
            }
        }
        else
        {
            return Done(current.Index, ch, current);
        }
        BeginRound(canvas);
        return null;
    }

    private VerticalMenuResult Done(int? row, byte key, VerticalMenuList current)
    {
        IsOpen = false;
        click.VerticalMenuLeft = 127;
        click.VerticalMenuRight = -128;
        _ = current;
        return new VerticalMenuResult(key, row);
    }

    /// <summary>menucore.pas:DrawPage (711-739): the rows of the page in the item color, headings in the label color.</summary>
    private void DrawPage(IndexedCanvas canvas)
    {
        var current = list!;
        CanvasText.ClearRect(canvas, upperLeftColumn, upperLeftRow, lowerRightColumn, lowerRightRow);
        var width = lowerRightColumn - upperLeftColumn + 1;
        var row = upperLeftRow;
        for (var index = current.Top; index < current.Count && row <= lowerRightRow; index++, row++)
        {
            var item = current.RowAt(index)!;
            text.DisplayString(canvas, upperLeftColumn, row, item.Heading ? bottom.LabelColor : bottom.ItemColor, 0, item.Name);
            if (item.Name.Length < width)
            {
                text.RenderChar(canvas, upperLeftColumn + item.Name.Length, row, 0, 0, width - item.Name.Length, ' ', true);
            }
        }
    }

    // menucore.pas:HighlightLine and UnhighlightLine (763-796): the row's text without its blanks, reversed or in the item color.
    private void Highlight(IndexedCanvas canvas, int index) => DrawLine(canvas, index, 0, bottom.HighlightColor);

    private void Unhighlight(IndexedCanvas canvas, int index) => DrawLine(canvas, index, bottom.ItemColor, 0);

    private void DrawLine(IndexedCanvas canvas, int index, byte foreground, byte background)
    {
        var current = list!;
        if (current.RowAt(index) is not { } item || item.Name.Length == 0)
        {
            return;
        }
        var first = VerticalMenuList.FirstNonBlank(item.Name);
        var length = VerticalMenuList.LastNonBlank(item.Name) - first + 1;
        text.DisplayString(
            canvas,
            upperLeftColumn + first - 1,
            upperLeftRow + (index - current.Top),
            foreground,
            background,
            item.Name.Substring(first - 1, Math.Max(0, length)));
    }
}
